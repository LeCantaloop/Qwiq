# Qwiq software bill of materials

The [main workflow](../.github/workflows/main.yml) runs the Microsoft SBOM Tool after the build and tests. It scans the checkout for dependencies and records file hashes for the output directory. The tool writes an SPDX 2.2 JSON document.

| Workflow artifact | Files in the inventory |
| --- | --- |
| `sbom-windows-latest` | Release NuGet packages |
| `sbom-ubuntu-latest` | Linux build output |

Download the artifact from a successful [workflow run](https://github.com/LeCantaloop/Qwiq/actions/workflows/main.yml). Extract `_manifest/spdx_2.2/manifest.spdx.json`. The [release workflow](../.github/workflows/release.yml) attaches the Windows inventory as `manifest.spdx.json` alongside the packages and provenance bundle.

## Check a package

[Verify the signed provenance](SLSA-VERIFICATION.md) for the inventory and package. To compare a release archive with its entry in the inventory on Linux, run this command in the download directory. Set `package` to the filename from that release.

```bash
package=Qwiq.Core.11.0.0.nupkg
jq -er --arg file "./$package" '
  .files[] | select(.fileName == $file) |
  .checksums[] | select(.algorithm == "SHA256") | .checksumValue
' manifest.spdx.json | awk -v name="$package" '{print $1 "  " name}' | sha256sum --check
```

## Inspect dependencies

List the components that the tool detected in the checkout. This list can include test and build dependencies.

```bash
jq -r '.packages[] | [.name, .versionInfo, .licenseDeclared] | @tsv' manifest.spdx.json
```
