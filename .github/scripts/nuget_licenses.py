"""Limit dependency-review-action's name-only NuGet exclusions to reviewed artifacts."""

import csv
import hashlib
import json
import os
import re
import sys
from collections import defaultdict
from pathlib import Path

from nuget_restore import MOCKS, is_test_project, read_expression, restored_archives, solution_projects

ROOT = Path(__file__).resolve().parents[2]
POLICY = ROOT / ".github/nuget-licenses.csv"
STANDARD = {"MIT", "Apache-2.0", "BSD-3-Clause", "0BSD"}
# GitHub may report the package baseline instead of the project that produced it.
# Qwiq's shipping package IDs match the project filenames, including both clients.
SNAPSHOT_PROJECTS = {
    f"test/Qwiq.Package.Tests/PackageTests.Baseline_{Path(project).stem}#manifest.verified.nuspec": project
    for project in solution_projects(ROOT)
    if project.startswith("src/") or project == MOCKS
}


def read_policy(path):
    policy = {}
    with path.open(encoding="utf-8") as stream:
        for row in csv.DictReader(stream):
            name, version = row["package"], row["version"]
            key = (name.lower(), version)
            if (
                not re.fullmatch(r"[A-Za-z0-9_.-]+", name)
                or not re.fullmatch(r"[0-9]+(?:\.[0-9]+){2,3}", version)
                or not re.fullmatch(r"[a-f0-9]{64}", row["sha256"])
                or row["scope"] not in {"standard", "test", "library"}
                or (row["scope"] == "standard") != (row["terms"] in STANDARD)
                or key in policy
            ):
                raise ValueError(f"Invalid or duplicate policy entry for {name} {version}")
            policy[key] = row
    return policy


def check_archive(path, name, version, policy):
    entry = policy.get((name, version))
    if entry:
        with path.open("rb") as archive:
            if hashlib.file_digest(archive, "sha256").hexdigest() != entry["sha256"]:
                raise ValueError(f"Archive changed for {name} {version}")
        return True

    # Different versions can coexist, e.g. TestPlatform.ObjectModel 18.0.1 is MIT.
    if read_expression(path) not in STANDARD:
        raise ValueError(f"License review required for {name} {version}")
    return False


def verify_restore(root, policy, directory):
    names = {name for name, _ in policy}
    checked = {}
    projects = defaultdict(set)
    standard = defaultdict(set)
    for project, name, version, archive in restored_archives(root, names, directory):
        key = (name, version)
        if key not in checked:
            checked[key] = check_archive(archive, name, version, policy)
        if not checked[key]:
            standard[key].add(project)
            continue
        if policy[key]["scope"] == "test" and not is_test_project(root, project):
            raise ValueError(f"Test-only dependency {name} {version} in {project}")
        projects[key].add(project)
    if not checked:
        raise ValueError("No reviewed packages found in the restored solution")
    return projects, standard


def matches_project(evidence, name, version, manifest):
    # Centrally managed references can appear as >= 0. Resolve them only against
    # the specific restored project that GitHub identified.
    return any(
        name == n and version in (v, ">= 0") and manifest in paths for (n, v), paths in evidence.items()
    )


def has_evidence(change, policy, projects, standard):
    name, version, manifest = change["name"].lower(), change["version"], change["manifest"]
    if version != ">= 0":
        manifest = SNAPSHOT_PROJECTS.get(manifest, manifest)
    if matches_project(projects, name, version, manifest):
        return True
    if (name, version) in policy:
        return False
    if change["license"] in STANDARD:
        return True
    unknown = change["license"] in (None, "NOASSERTION", "LicenseRef-github-NOASSERTION")
    return unknown and matches_project(standard, name, version, manifest)


def verify_changes(changes, policy, projects, standard):
    if not isinstance(changes, list):
        raise ValueError("Expected dependency-review-action's dependency-changes array")
    active = {name for name, _ in policy}
    for change in changes:
        if change["change_type"] == "removed" or change["ecosystem"].lower() != "nuget":
            continue
        if change["name"].lower() in active and not has_evidence(change, policy, projects, standard):
            raise ValueError(
                f"Unreviewed dependency {change['name']} {change['version']} in {change['manifest']}"
            )


if __name__ == "__main__":
    policy = read_policy(POLICY)
    projects, standard = verify_restore(ROOT, policy, Path(os.environ["NUGET_EVIDENCE"]))
    changes = json.loads(Path(sys.argv[1]).read_text(encoding="utf-8-sig"))
    verify_changes(changes, policy, projects, standard)
    print(f"Verified {len(projects)} exact package versions against the restored solution.")
