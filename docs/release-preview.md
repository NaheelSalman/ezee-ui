# Ezee UI preview release checklist

The first candidate is `0.1.0-preview.1`. This is a functioning development preview, not a promise of a complete UI suite or a stable public API.

| Artifact | Supported build targets |
| --- | --- |
| EzeeUI.Core (NuGet) | .NET Framework 4.5 and 4.8; .NET 10 |
| EzeeUI.Wpf (NuGet) | .NET Framework 4.8 and .NET 10 Windows |
| EzeeUI.Blazor (NuGet) | .NET 10 |
| EzeeUI.Export (NuGet) | .NET 10; ASP.NET Core |
| ezee-ui-angular (npm) | Angular 21 and 22 |

## Build, inspect and test candidates (no publish)

Run the **Build release candidate packages** workflow from the reviewed commit. It can be run manually and also runs after changes to the packaging workflow or verification fixtures on main. It builds the Windows-targeted libraries on a hosted Windows runner, runs tests, packs the four NuGet libraries and portable symbol packages plus the Angular tarball, verifies archive metadata and local dependency links, and produces `SHA256SUMS.txt`. It restores and builds a clean .NET consumer from the actual local archive sources, and verifies Angular runtime imports and TypeScript declarations from the actual installed tarball. It uploads the candidates as a short-lived Actions artifact only. No registry credentials, public release, Git tag, or publish command is in this workflow.

The Angular development manifest remains private; a release staging script makes an isolated built package copy with `private:false` so that the reviewed tarball can eventually be published. Never publish the web source directory. The package contains MIT license and readme, compiled entry points and declarations, not the demo or dependency tree.

For a local build using .NET 10 SDK, Node 24, npm and Python 3:

1. Create `artifacts/packages`. Run `dotnet pack src/EzeeUI.Core -c Release -o artifacts/packages` and repeat for Wpf, Blazor and Export.
2. In `web`, run `npm ci --ignore-scripts --no-audit --no-fund`, `npm test` and `npm run build`.
3. From repository root, run `node scripts/stage-angular-release.mjs`, then `npm pack ./artifacts/angular-stage --pack-destination ./artifacts/packages --ignore-scripts`.
4. Run `python scripts/verify-release-artifacts.py artifacts/packages`, then `dotnet restore tests/ReleaseConsumer --configfile tests/ReleaseConsumer/NuGet.Config --packages artifacts/consumer-cache` and `dotnet build tests/ReleaseConsumer -c Release --no-restore`. Run the net10.0 consumer, and the net10.0-windows consumer on Windows. See the workflow for the clean npm-consumer commands.

Use a clean candidate directory each time. When bumping the preview version, update all package manifests, the verifier, consumer fixtures and workflow archive filename together. Require the normal Core, WPF gallery, Blazor and real export-browser CI checks before approving a public release; the packaging job complements rather than replaces that validation. Verify all standard and symbol archives plus the npm tarball; compare checksums after downloading. Do not reuse a version already published to a registry. Current CI is building/cross-compiling legacy targets, not certifying all old unsupported .NET Framework runtimes. WPF needs native Windows gallery/runtime certification separately. Export preview limitation: single-instance, bounded, in-memory jobs; see its integration guide. PDF font/shaping support depends on host setup.

## Registry ownership and first publish (not yet configured)

The five package IDs are proposed. A registry returning HTTP 404 does not mean ownership or guaranteed availability. Recheck the exact IDs just before the first approved publish. Decide which verified account owns them (individual or organization). Only that account's maintainer can configure the following; no credentials should be committed or pasted into chat.

### NuGet.org

1. Sign in or create the authorized NuGet.org account and complete its onboarding/security steps.
2. Use [Microsoft's trusted publishing instructions](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing) to create a policy under the selected owner for repository owner `NaheelSalman`, repository `ezee-ui`, and the exact filename of a future, separate, approved publishing workflow. Choose package scope(s) only for the four intended IDs and permit creating new packages only while onboarding. If using a protected `release` environment, use the same name in GitHub and NuGet settings.
3. In that future publishing workflow (not this candidate workflow), enable OIDC token issuance for the specific job, use the official `NuGet/login` action with the approved NuGet profile username, and request the short-lived API key just before pushing the reviewed .nupkg files from the verified candidate. Follow the official [package publishing guide](https://learn.microsoft.com/en-us/nuget/nuget-org/publish-a-package) for first upload/validation. Confirm whether symbol uploads are enabled, and verify version/owner/license/dependencies on the registry. Keep real credentials outside source.
4. After ownership is established, narrow the policy to publishing new versions of the owned package IDs. Do not reserve names or claim a prefix before owner approval.

### npm

1. Sign in to the authorized npm account with account security/2FA configured. An unpublished package has no existing package settings to configure trusted publishing. The [first-public-package guide](https://docs.npmjs.com/creating-and-publishing-unscoped-public-packages/) describes owner-authenticated publishing; even staging a previously nonexistent package may make a public placeholder, so do not start until the maintainer approves publication. Publish the reviewed tarball with a prerelease dist-tag (for example `next`) instead of moving `latest`.
2. Once the package exists, use [npm trusted publishing](https://docs.npmjs.com/trusted-publishers/) in the package settings. Specify GitHub user `NaheelSalman`, repository `ezee-ui`, the exact separate publishing workflow filename, and optional protected release environment. Prefer staged publishing with maintainer approval. The publishing job will need OIDC token issuance, a compatible GitHub-hosted runner, npm 11.5.1+ and Node 22.14+; the candidate job already uses Node 24. No long-lived npm publishing token is needed for the OIDC flow.
3. The future publish workflow should verify the downloaded approved candidate checksums and only publish the intended version/tag. Preserve npm's automatic provenance for builds from the public repository, and protect the environment from unapproved releases. Confirm the version, ownership, license and dist-tag on the live registry.

The candidate CI intentionally has only `contents:read`, not `id-token:write` or package-write permissions. Creating a release publishing workflow is a separate, owner-approved next step after the first validation. Recheck the official guides at that time.
