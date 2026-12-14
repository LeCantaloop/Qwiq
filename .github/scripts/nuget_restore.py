"""Read project and package data from Qwiq's isolated NuGet restore."""

import json
from pathlib import PureWindowsPath
from zipfile import ZipFile

from lxml import etree

MOCKS = "test/Qwiq.Mocks/Qwiq.Mocks.csproj"


def parse_xml(data):
    if len(data) > 1024 * 1024:
        raise ValueError("Oversized XML document")
    parser = etree.XMLParser(resolve_entities=False, load_dtd=False, no_network=True)
    try:
        parser.feed(data)
        root = parser.close()
    except etree.XMLSyntaxError as exc:
        raise ValueError("Invalid XML") from exc
    if root.getroottree().docinfo.doctype:
        raise ValueError("Document types are not permitted")
    return root


def read_manifest(path):
    with ZipFile(path) as archive:
        (manifest,) = [p for p in archive.infolist() if p.filename.lower().endswith(".nuspec")]
        if manifest.file_size > 1024 * 1024:
            raise ValueError("Oversized NuGet manifest")
        return parse_xml(archive.read(manifest))


def read_expression(path):
    package = read_manifest(path)
    namespace, _, tag = package.tag.rpartition("}")
    prefix = namespace + "}" if namespace else ""
    if tag != "package":
        raise ValueError("Invalid NuGet manifest")
    (metadata,) = package.findall(prefix + "metadata")
    (license_node,) = metadata.findall(prefix + "license")
    if len(license_node) or license_node.get("type") != "expression":
        raise ValueError("Expected a license expression")
    return (license_node.text or "").strip()


def is_test_project(root, project):
    if not project.startswith("test/") or project == MOCKS:
        return False
    document = parse_xml((root / project).read_bytes())
    properties = document.findall(".//IsPackable")
    if len(properties) != 1 or properties[0].attrib or properties[0].text != "false":
        return False
    return any(properties[0] in group for group in document.findall("PropertyGroup") if not group.attrib)


def evidence_file(directory, relative):
    path = directory / relative
    if not path.is_relative_to(directory) or path.resolve() != path or not path.is_file():
        raise ValueError(f"Missing or unsafe restore output: {relative}")
    return path


def solution_projects(root):
    for line in (root / "Qwiq.sln").read_text(encoding="utf-8-sig").splitlines():
        if not line.lstrip().startswith("Project("):
            continue
        path = PureWindowsPath(line.split('"')[5])
        if path.suffix.lower() == ".csproj":
            yield path.as_posix()


def restored_archives(root, names, directory):
    # Only read expected files under the isolated restore directory. Ignore
    # arbitrary package folders and archive paths supplied by MSBuild.
    for relative in solution_projects(root):
        project = evidence_file(root, relative)
        path = evidence_file(directory, f"artifacts/obj/{project.stem}/project.assets.json")
        assets = json.loads(path.read_text(encoding="utf-8-sig"))
        if assets["project"]["restore"]["projectPath"] != "/src/" + relative:
            raise ValueError(f"Wrong restore project for {relative}")
        for package, metadata in assets["libraries"].items():
            name, version = package.lower().split("/")
            if metadata["type"] != "package" or name not in names:
                continue
            archive = f"packages/{name}/{version}/{name}.{version}.nupkg"
            yield relative, name, version, evidence_file(directory, archive)
