# Private NuGet releases

Publishing a GitHub Release for a tag such as `v1.1.0` or `v1.2.0-rc.1` starts the
[package workflow](../.github/workflows/packages.yml). The tag supplies the NuGet
version for all runtime projects listed under `src/` in `HypnoTech.slnx`, including
dependencies between engine packages. The source release procedure verifies CI on the
tagged commit before publishing the release.

The workflow checks out the tag, packs the runtime libraries, checks the package
metadata and notices, and pushes them to the account's NuGet feed using the workflow
token. GitHub creates new NuGet packages as private. The workflow checks the public
package list before and after upload and restores every exact version into an empty
cache to verify its source commit. Package archives stay on the runner until upload
to the private registry.

## Backfill or retry a published tag

Run the workflow from `main` with the existing release tag as input. For example:

```sh
gh workflow run packages.yml --repo camelofcode/HypnoTech --ref main -f tag=v1.1.0
```

The workflow requires a published GitHub Release for the tag. A retry skips versions
already uploaded and checks their recorded commit during the final restore. A source
correction ships under a new release tag.

## Restore packages

Add the following sources and mapping to the consuming repository's `NuGet.Config`.
Reference the engine modules and database adapter the application uses.

```xml
<configuration>
  <packageSources>
    <clear />
    <add key="github" value="https://nuget.pkg.github.com/camelofcode/index.json" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="github"><package pattern="HypnoTech.*" /></packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
```

Local restores use a GitHub personal access token (classic) with `read:packages` and
access to the packages. Supply credentials through a user-level credential store or
the `NuGetPackageSourceCredentials_github` environment variable. For GitHub Actions,
grant the consuming repository read access in the packages' Actions access settings
and give the consuming job `packages: read`. The same environment variable accepts
`Username=${{ github.actor }};Password=${{ github.token }}` in the job.

See [GitHub's NuGet registry guide](https://docs.github.com/en/packages/working-with-a-github-packages-registry/working-with-the-nuget-registry).
