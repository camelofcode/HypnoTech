# NuGet releases on GitHub Packages

Publishing a GitHub Release for a tag such as `v1.2.0-rc.1` or `v1.2.0` starts the
[package workflow](../.github/workflows/packages.yml). The tag supplies the NuGet
version for all runtime projects listed under `src/` in `HypnoTech.slnx`, including
dependencies between engine packages.

## Release candidates from the 1.2 branch

1. Prepare the [release notes](releases/v1.2.0-rc.1.md) and shared version on
   `codex/v1.2-label-store`. For RC1, set `VersionPrefix` to `1.2.0` and
   `VersionSuffix` to `rc.1`. Confirm `Version` and `PackageVersion` both
   resolve to `1.2.0-rc.1`.
2. Push the branch. Dispatch [CI](../.github/workflows/ci.yml) and
   [CodeQL](../.github/workflows/codeql.yml) on it. Verify the required checks
   passed on the exact commit to release. If the branch moves, check the new
   commit before tagging.
3. Confirm the tag and release do not already exist. Create an annotated
   `v1.2.0-rc.1` tag on the verified commit and push only that tag. Publish
   **HypnoTech 1.2.0-rc.1** as a GitHub **prerelease** using the tracked notes
   verbatim. Keep the current stable release marked latest.
4. Verify the package workflow and consumer access as described below.
   Pin the exact RC in the consuming application for sandbox testing.
   Publish corrections as `rc.2` or later from newly verified commits.
   Never move a published tag.

## Stable releases from main

After [consumer acceptance](v1.2-label-store-plan.md#5-release-candidates-consumer-acceptance-and-launch),
merge the branch into `main`. Remove `VersionSuffix` for the stable version
and prepare the stable notes using the [release procedure](../.agents/skills/release-engine/SKILL.md).
Verify CI and CodeQL on the final `main` commit before tagging it and publishing
the stable GitHub Release.

## Verify publication

The workflow checks the package metadata and notices, publishes to the repository
owner's NuGet feed, then restores every exact version into an empty cache and
checks the source commit. For RC1, confirm all 28 packages match the tagged SHA.

The existing 1.1 packages remain under `camelofcode`. The first publication
under `camelofdoom` creates new packages. Check their repository links and
[visibility and access](https://docs.github.com/en/packages/learn-github-packages/configuring-a-packages-access-control-and-visibility).
New personal packages default to private. Verify a restore with the consuming
application's credentials as well as the publishing workflow's token.

## Backfill or retry a published tag

To retry RC1 after publishing the prerelease, run the workflow from `main`
with the existing tag as input.

```sh
gh workflow run packages.yml --repo camelofdoom/HypnoTech --ref main -f tag=v1.2.0-rc.1
```

The workflow requires a published GitHub Release for the tag. A retry skips versions
already uploaded and checks their recorded commit during the final restore. A source
correction ships under a new release tag.

## Restore packages

For 1.2, add the following sources and mapping to the consuming repository's
`NuGet.Config`. Reference the engine modules and database adapter the application
uses. To stay on 1.1, keep the existing `camelofcode` feed.

```xml
<configuration>
  <packageSources>
    <clear />
    <add key="github" value="https://nuget.pkg.github.com/camelofdoom/index.json" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="github"><package pattern="HypnoTech.*" /></packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
```

GitHub requires authentication to restore public NuGet packages. For local restores,
use a GitHub personal access token (classic) with `read:packages`. Supply credentials
through a user-level credential store or the `NuGetPackageSourceCredentials_github`
environment variable. For GitHub Actions, give the consuming job `packages: read`.
The same environment variable accepts
`Username=${{ github.actor }};Password=${{ github.token }}` in the job.

See [GitHub's NuGet registry guide](https://docs.github.com/en/packages/working-with-a-github-packages-registry/working-with-the-nuget-registry).
