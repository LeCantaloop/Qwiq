import hashlib
import json
import tempfile
import unittest
from pathlib import Path
from zipfile import ZipFile

from nuget_licenses import (
    MOCKS,
    POLICY,
    ROOT,
    check_archive,
    read_policy,
    verify_changes,
    verify_restore,
)


MOCKS_SNAPSHOT = "test/Qwiq.Package.Tests/PackageTests.Baseline_Qwiq.Mocks#manifest.verified.nuspec"


class LicensePolicyTests(unittest.TestCase):
    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self._archive = Path(directory.name) / "sample.nupkg"
        self._archive.write_bytes(b"reviewed")
        self._policy = {
            ("sample", "1.0.0"): {"sha256": hashlib.sha256(b"reviewed").hexdigest(), "scope": "test"}
        }
        self._projects = {("sample", "1.0.0"): {"src/Example.csproj"}}
        self._change = dict(
            change_type="added",
            ecosystem="nuget",
            name="Sample",
            version="1.0.0",
            license="NOASSERTION",
            manifest="src/Example.csproj",
        )

    def test_approved_scope(self):
        policy = read_policy(POLICY)
        exceptions = [row for row in policy.values() if row["terms"] not in {"MIT", "Apache-2.0"}]
        self.assertEqual(len(exceptions), 33)
        self.assertEqual(len(policy), 46)
        self.assertEqual(sum(row["scope"] == "test" for row in exceptions), 21)
        self.assertEqual(sum(row["scope"] == "library" for row in exceptions), 12)
        self.assertEqual(policy["shouldly", "4.2.1"]["scope"], "test")
        self.assertNotIn(("microsoft.extensions.dependencyinjection.abstractions", "1.1.0"), policy)

    def test_test_only_archive_cannot_ship(self):
        root = self._archive.parent
        folder = root / "packages/sample/1.0.0"
        folder.mkdir(parents=True)
        self._archive.rename(folder / "sample.1.0.0.nupkg")
        output = root / "artifacts/obj/Example"
        output.mkdir(parents=True)
        for project, packable in (("test", "false"), ("src", "false"), ("test", "true")):
            with self.subTest(project=project, packable=packable):
                manifest = f"{project}/Example.csproj"
                (root / project).mkdir(exist_ok=True)
                (root / manifest).write_text(
                    f"<Project><PropertyGroup><IsPackable>{packable}</IsPackable></PropertyGroup></Project>"
                )
                (root / "Qwiq.sln").write_text(f'Project("type") = "Example", "{manifest}", "id"')
                assets = {
                    "project": {"restore": {"projectPath": "/src/" + manifest}},
                    "libraries": {"Sample/1.0.0": {"type": "package"}},
                }
                (output / "project.assets.json").write_text(json.dumps(assets))
                if project == "test" and packable == "false":
                    projects, _ = verify_restore(root, self._policy, root)
                    self.assertEqual(projects["sample", "1.0.0"], {manifest})
                else:
                    with self.assertRaisesRegex(ValueError, "Test-only"):
                        verify_restore(root, self._policy, root)

    def test_exact_and_central_exceptions_need_the_right_manifest(self):
        tests = {("sample", "1.0.0"): {"test/Example.csproj"}}
        for version in ("1.0.0", ">= 0"):
            change = dict(self._change, version=version)
            verify_changes([dict(change, manifest="test/Example.csproj")], self._policy, tests, {})
            for manifest in ("src/Example.csproj", MOCKS, MOCKS_SNAPSHOT):
                with (
                    self.subTest(version=version, manifest=manifest),
                    self.assertRaisesRegex(ValueError, "Unreviewed"),
                ):
                    verify_changes([dict(change, manifest=manifest)], self._policy, tests, {})

    def test_package_snapshots_require_their_own_shipping_project_and_exact_version(self):
        self._policy["sample", "1.0.0"]["scope"] = "library"
        for package, project in (
            ("Qwiq.Identity", "src/Qwiq.Identity/Qwiq.Identity.csproj"),
            ("Qwiq.Mapper.Identity", "src/Qwiq.Mapper.Identity/Qwiq.Mapper.Identity.csproj"),
            ("Qwiq.Client.Rest", "src/Qwiq.Core.Rest/Qwiq.Client.Rest.csproj"),
            ("Qwiq.Mocks", MOCKS),
        ):
            with self.subTest(package=package):
                manifest = f"test/Qwiq.Package.Tests/PackageTests.Baseline_{package}#manifest.verified.nuspec"
                snapshot = dict(self._change, manifest=manifest)
                shipping = {("sample", "1.0.0"): {project}}
                verify_changes([snapshot], self._policy, shipping, {})
                for invalid in (
                    dict(snapshot, version=">= 0"),
                    dict(snapshot, version="1.0.1"),
                    dict(snapshot, manifest=manifest.replace(package + "#", "Qwiq.Core#")),
                    dict(snapshot, manifest=manifest.replace("test/", "elsewhere/")),
                ):
                    with self.assertRaisesRegex(ValueError, "Unreviewed"):
                        verify_changes([invalid], self._policy, shipping, {})

    def test_rejects_links_outside_restore(self):
        root = self._archive.parent
        target = root / "artifacts/obj/Qwiq.Core.UnitTests"
        target.mkdir(parents=True)
        (target / "project.assets.json").symlink_to(self._archive)
        with self.assertRaisesRegex(ValueError, "unsafe"):
            verify_restore(ROOT, self._policy, root)

    def test_exact_version_and_hash(self):
        self.assertTrue(check_archive(self._archive, "sample", "1.0.0", self._policy))
        self._archive.write_bytes(b"modified")
        with self.assertRaisesRegex(ValueError, "Archive changed"):
            check_archive(self._archive, "sample", "1.0.0", self._policy)

    def test_other_version_needs_its_own_allowed_license(self):
        for expression in ("MIT", "GPL-3.0", "MIT AND GPL-3.0"):
            with self.subTest(license=expression):
                with ZipFile(self._archive, "w") as package:
                    package.writestr(
                        "sample.nuspec",
                        f'<package xmlns="urn:nuget"><metadata><license type="expression">{expression}</license></metadata></package>',
                    )
                if expression == "MIT":
                    self.assertFalse(check_archive(self._archive, "sample", "2.0.0", self._policy))
                else:
                    with self.assertRaisesRegex(ValueError, "License review required"):
                        check_archive(self._archive, "sample", "2.0.0", self._policy)

    def test_rejects_unsafe_or_ambiguous_metadata(self):
        license_element = '<license type="expression">MIT</license>'
        valid = f"<package><metadata>{license_element}</metadata></package>"
        for case, data in {
            "document type": "<!DOCTYPE package>" + valid,
            "external DTD": '<!DOCTYPE package SYSTEM "https://example.invalid/package.dtd">' + valid,
            "entity": '<!DOCTYPE package [<!ENTITY terms "MIT">]>' + valid.replace("MIT", "&terms;"),
            "two licenses": valid.replace(license_element, license_element * 2),
            "malformed": valid[:-1],
            "oversized": valid + " " * (1024 * 1024),
        }.items():
            with self.subTest(case=case):
                with ZipFile(self._archive, "w") as package:
                    package.writestr("sample.nuspec", data)
                with self.assertRaises(ValueError):
                    check_archive(self._archive, "sample", "2.0.0", self._policy)

    def test_mixed_versions_and_removals(self):
        update = dict(self._change, version="1.0.1")
        verify_changes(
            [self._change, dict(update, license="MIT"), dict(update, change_type="removed")],
            self._policy,
            self._projects,
            {},
        )
        with self.assertRaisesRegex(ValueError, "Unreviewed"):
            verify_changes([self._change, update], self._policy, self._projects, {})

    def test_central_versions_are_project_specific(self):
        central = dict(self._change, version=">= 0")
        verify_changes([central], self._policy, self._projects, {})
        for invalid in (dict(central, manifest="other.csproj"), dict(central, version=">= 1.0.0")):
            with self.assertRaisesRegex(ValueError, "Unreviewed"):
                verify_changes([invalid], self._policy, self._projects, {})

    def test_standard_version_needs_matching_evidence_when_github_has_no_license(self):
        standard = {("sample", "2.0.0"): {"test/Example.csproj"}}
        for license_id in (None, "NOASSERTION", "LicenseRef-github-NOASSERTION"):
            with self.subTest(license_id=license_id):
                change = dict(
                    self._change, version="2.0.0", license=license_id, manifest="test/Example.csproj"
                )
                verify_changes([change, dict(change, version=">= 0")], self._policy, self._projects, standard)
                for invalid in (
                    dict(change, manifest="other.csproj"),
                    dict(change, version="2.0.1"),
                    dict(change, license="GPL-3.0"),
                    dict(change, license="GPL-3.0 AND LicenseRef-github-NOASSERTION"),
                ):
                    with self.assertRaisesRegex(ValueError, "Unreviewed"):
                        verify_changes([invalid], self._policy, self._projects, standard)

    def test_missing_inputs_fail_closed(self):
        with self.assertRaises(ValueError):
            verify_restore(ROOT, self._policy, self._archive.parent)
        with self.assertRaises(ValueError):
            verify_changes(None, self._policy, self._projects, {})
