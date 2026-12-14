# Verify Qwiq build provenance

The [release workflow](../.github/workflows/release.yml) uses GitHub artifact attestations to sign SLSA build provenance for the NuGet archives and the [Windows build SBOM](SBOM.md). A manual run builds and tests the code. Only version tags and published releases can run the publication job.

## Verify a release asset

Install the [GitHub CLI](https://cli.github.com/) and sign in. Download the original package and `qwiq-provenance.json` from the same [release](https://github.com/LeCantaloop/Qwiq/releases). Use the exact tag and filename of that release.

```bash
tag=v11.0.0
package=Qwiq.Core.11.0.0.nupkg
gh attestation verify "$package" \
  --repo LeCantaloop/Qwiq \
  --signer-workflow LeCantaloop/Qwiq/.github/workflows/release.yml \
  --source-ref "refs/tags/$tag" \
  --bundle qwiq-provenance.json
```

To verify the software bill of materials, run the same command with `manifest.spdx.json` in place of the package. To retrieve the attestation from GitHub, omit the `--bundle` option.

A successful check ties the exact file bytes to the named workflow, repository and tag. The NuGet registry can add a repository signature that changes the archive digest. Use the release asset for this check. For a package from the registry, check its NuGet signature with `dotnet nuget verify`.

If verification fails, check the tag and file names. Stop using the asset if its digest or signing identity does not match.
