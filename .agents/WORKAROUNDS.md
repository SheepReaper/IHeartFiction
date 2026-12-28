# Temporary Workarounds

This file records intentional temporary workarounds and unusual build plumbing. Check it before removing code that looks like a local band aid.

## C# Dev Kit cache restores excluded framework generators

- **Symptom:** Full-solution editor analysis reports `CS0121`/`CS0757` on source-generated logging methods and `CS9137` in generated route/configuration interceptors, while the normal build succeeds.
- **Confirmed cause:** C# Dev Kit's version-2 `.lscache` expands framework packs into all their analyzers, including generators removed by MSBuild. `Microsoft.Extensions.Telemetry.Abstractions` replaces the framework logging generator with `Microsoft.Gen.Logging`; the cache restores the framework generator alongside it. It can also restore SDK generators that were not enabled for that project. The design-time `Compile` analyzer list is correct before this cache round-trip.
- **Upstream tracking:** [vscode-dotnettools#3658](https://github.com/microsoft/vscode-dotnettools/issues/3658), with the proposed cache-format fix in [roslyn#86244](https://github.com/dotnet/roslyn/pull/86244).
- **Handling:** Retain the extension declarations, source-generated logging, and SDK generator configuration. Application warning suppressions or edits to generated files do not repair the editor's analyzer selection. The upstream dummy-analyzer workaround is not installed in this repository.
- **Workspace workaround:** `.vscode/settings.json` opts into `dotnet.preferCSharpExtension` to use the standalone C# project loader, with compiler and analyzer scopes still set to `fullSolution`. Move existing untracked `*.csproj.lscache` files out of the workspace so that the standalone loader does not reuse the faulty Dev Kit caches, then run `.NET: Restart Language Server`. Applying the mode preference initially requires a window reload; the user performs that reload to avoid interrupting the active agent session. Standalone mode temporarily omits C# Dev Kit's Solution Explorer/test UI. Revert this preference when the corrected Dev Kit cache implementation is available.
- **Resolution criteria:** Use a C# Dev Kit/C# extension combination containing the corrected cache writer and reader, regenerate the old cache, and verify full-solution editor diagnostics against a normal build. Avoid reloading the active VS Code window during an agent session.
- **Verification:** `dotnet build`; compare design-time compiler inputs using `dotnet msbuild src/IHFiction.FictionApi/IHFiction.FictionApi.csproj -t:Compile -p:DesignTimeBuild=true -p:SkipCompilerExecution=true -p:ProvideCommandLineArgs=true -getItem:CscCommandLineArgs`. A normal API compilation should select the replacement logging generator only.

## Bounded temporary dashboard telemetry storage

- **Location:** `infra/docker-compose.deploy.yaml`, `internal-dashboard`.
- **Symptom:** the Aspire 13.6 dashboard's temporary SQLite telemetry database produced sustained multi-MiB/s persistent writes and storage contention.
- **Mitigation:** put `/tmp` on a 512 MiB tmpfs and retain at most 10,000 logs, 10,000 traces, and 1,000 metric points per dimension. Keep authentication and data-protection key storage unchanged. Dashboard telemetry remains temporary across restarts. Retention counts do not guarantee a byte limit; monitor tmpfs occupancy and available memory.
- **Removal criteria:** a dashboard release or measured configuration keeps persistent write volume and storage latency acceptable under representative telemetry ingestion without exhausting memory or disk. Do not merely remove the tmpfs while retaining an unmeasured SQLite workload.
- **Verification:** validate merged Compose with `docker stack config -c infra/docker-compose.yaml -c infra/docker-compose.deploy.yaml`; verify the running container's `/tmp` filesystem, telemetry ingestion, memory/space headroom, process write-byte deltas, and storage latency after rollout.
- **References:** [dashboard persistence](https://aspire.dev/dashboard/data-persistence/) and [telemetry configuration](https://aspire.dev/dashboard/configuration/).

## Temporary Ubuntu 22.04 build runner for MongoDB integration tests

- **Location:** `.github/workflows/build.yml`, build job OS matrix.
- **Symptom:** [Build run 39732344027](https://github.com/SheepReaper/IHeartFiction/actions/runs/39732344027) passed its unit tests but failed all 104 integration tests during shared-fixture initialization because `library/mongo:8.0` exited with fatal message ID `12257600`.
- **Cause:** Ubuntu 24.04 runner image `20261018.339.1` moved to kernel `7.0.0-1017-azure`. Its upstream kernel is 7.0.14, but affected MongoDB releases inspect the Ubuntu release string and incorrectly reject it as incompatible. GitHub reproduced this on Ubuntu 24.04 and 26.04 and verified Ubuntu 22.04 as a temporary workaround. See [actions/runner-images#15005](https://github.com/actions/runner-images/issues/15005) and [SERVER-131779](https://jira.mongodb.org/browse/SERVER-131779).
- **Workaround:** pin the build job to `ubuntu-22.04`, retaining the existing MongoDB image and complete test suite.
- **Removal criteria:** once a published MongoDB 8.0 image includes the Ubuntu kernel-detection fix (targeted for 8.0.35), update the test image and restore `ubuntu-latest` together. Confirm the actual MongoDB version and runner kernel, then require the complete Build workflow to pass on the newer runner, including integration-fixture startup. Do not assume an Ubuntu label pins a kernel indefinitely.
- **Verification:** run `actionlint -shellcheck= -pyflakes= .github/workflows/build.yml` and `git diff --check` locally. After the change is pushed, require the Build workflow to pass with `dotnet test -c Release --no-restore`. A local Windows/WSL2 test pass does not verify this runner workaround.

## Temporary Xml security override

- **Location:** `Directory.Packages.props` and the SharedWeb, MigrationService, and IntegrationTests project files, under `Temporary security overrides`.
- **Symptom:** NuGet vulnerability auditing blocks restore for transitive `System.Security.Cryptography.Pkcs` and `System.Security.Cryptography.Xml` packages.
- **Cause:** both `Microsoft.Build.Tasks.Core` 18.9.6 and `Microsoft.AspNetCore.DataProtection.EntityFrameworkCore` 10.0.12 (through `Microsoft.AspNetCore.DataProtection` and Xml) bring these packages into the graph. The resolved versions can differ by consuming project: Pkcs 10.0.10/10.0.12 and Xml 10.0.12 are vulnerable.
- **Advisories:** [Pkcs GHSA-2fmv-rv2c-59x7](https://github.com/advisories/GHSA-2fmv-rv2c-59x7) and [Xml GHSA-7hqp-7c5m-4vq6](https://github.com/advisories/GHSA-7hqp-7c5m-4vq6). Both have patched .NET 10 packages at 10.0.13.
- **Workaround:** centrally manage Xml at 10.0.15, with versionless references in SharedWeb, MigrationService, and IntegrationTests. Data's `Microsoft.AspNetCore.App` framework reference provides Xml and, on .NET 11, Pkcs, so direct references there fail with NU1510. The .NET 11 upgrade removed Data's Pkcs reference and its unused central version; the consumers still resolve patched Pkcs 10.0.15 through Xml. SharedWeb also carries the Xml override to UnitTests. Do not suppress vulnerability diagnostics or disable pruning.
- **Removal criteria:** once upstream MSBuild and DataProtection dependencies resolve patched versions throughout the solution without the Xml override, remove the corresponding project references and central version together. The MSBuild package remains on its existing 18.9 patch line because the framework upgrade does not require changing it. Verify restore, dependency graphs, vulnerability audit, and Data build with the commands below before deleting this entry.

```powershell
dotnet restore
dotnet nuget why src/lib/IHFiction.SharedWeb/IHFiction.SharedWeb.csproj System.Security.Cryptography.Pkcs
dotnet nuget why src/lib/IHFiction.SharedWeb/IHFiction.SharedWeb.csproj System.Security.Cryptography.Xml
dotnet list package --vulnerable --include-transitive
dotnet build src/lib/IHFiction.Data/IHFiction.Data.csproj
```

## Persistent database credential drift on reused volumes

- **Location:** runtime operations for `src/aspire/IHFiction.AppHost/AppHost.cs`, and `tools/database-migrations.ps1` (`Preflight`, credential probe, and in-place PostgreSQL repair helpers).
- **Symptom:** services start with existing data volumes, but authentication fails (for example PostgreSQL `28P01` or MongoDB SCRAM storedKey mismatch) despite seemingly correct env/secret values.
- **Why it is needed:** when a container reuses existing data, credential hashes stored inside the database remain authoritative; updated Aspire secrets or container env vars do not automatically rewrite those hashes. This can surface as unhealthy dependencies unrelated to the feature being implemented.
- **Current handling:** validate mount identity and logs first, probe auth explicitly, then prefer in-place credential realignment over volume resets. `tools/database-migrations.ps1 -Action Preflight` is the non-mutating first check for PostgreSQL alignment.
- **Removal criteria:** remove this guidance only if the resource provisioning flow guarantees deterministic credential synchronization between persisted state and configured secrets across restarts and upgrades.

Quick verification commands:

```powershell
aspire describe
aspire logs postgres --tail 120
aspire logs mongo --tail 120
./tools/database-migrations.ps1 -Action Preflight
```

## WebClient publish filters FictionApi appsettings

- **Location:** `src/IHFiction.WebClient/IHFiction.WebClient.csproj`, target `RemoveFictionApiConfigurationFromPublishOutput`
- **Symptom:** `aspire do build-web -o infra -v` or `aspire do push -o infra -v` fails in the `build-web` step with `NETSDK1152`, listing duplicate `appsettings*.json` files from `IHFiction.FictionApi` and `IHFiction.WebClient`.
- **Why it is needed:** `src/lib/IHFiction.SharedWeb/IHFiction.SharedWeb.csproj` has a `ProjectReference` to `IHFiction.FictionApi` with `ReferenceOutputAssembly="false"`. That reference is intentional: it keeps `FictionApi` in the MSBuild graph so `openapi.json` is generated before the SharedWeb source generator consumes it. Because `FictionApi` is an ASP.NET Core Web SDK project, the .NET SDK publish pipeline still sees its `appsettings*.json` files through the referenced project graph. When Aspire builds the `web` container image, it invokes `dotnet publish` for `IHFiction.WebClient`; the SDK then detects that both projects would publish files with the same relative paths and raises `NETSDK1152`.
- **Is this an Aspire bug?** Not currently. Aspire is the caller that exposes the problem during container-image publishing, but the duplicate-file error is a .NET SDK publish behavior. Microsoft documents this as SDK behavior introduced in .NET 6: duplicate publish-relative files from project references now fail instead of allowing arbitrary overwrite. See `NETSDK1152` and "Generate error for duplicate files in publish output" in the .NET compatibility docs: https://learn.microsoft.com/dotnet/core/compatibility/sdk/6.0/duplicate-files-in-output
- **Why it was not needed before:** The repo previously generated the API client through a separate generator project/target. Commit `6b8f404` moved generation to `IHFiction.SourceGenerators` and added the `SharedWeb` -> `FictionApi` build-order project reference. That made `FictionApi` visible in WebClient's publish graph.
- **Why the workaround is narrow:** The target removes only `ResolvedFileToPublish` items whose source identity is from `IHFiction.FictionApi`, whose filename starts with `appsettings`, and whose extension is `.json`. It does not remove the project reference, does not disable `NETSDK1152`, and does not suppress WebClient's own configuration files.
- **Removal criteria:** Remove this target only after one of these is true:
  - `SharedWeb` no longer needs a `ProjectReference` to the Web SDK `FictionApi` project for OpenAPI/source-generator build ordering.
  - The OpenAPI input is produced by a non-Web project or explicit build artifact that does not enter WebClient's publish graph.
  - A future .NET SDK or Aspire release provides project-reference publish metadata that excludes referenced web-project content while preserving MSBuild graph ordering, and `aspire do build-web -o infra -v --non-interactive` passes without the target.

When testing removal, verify both ordinary builds and the Aspire container build step:

```powershell
./tools/agent-bootstrap.ps1
dotnet build .\src\IHFiction.WebClient\ --no-restore
dotnet build .\src\aspire\IHFiction.AppHost\IHFiction.AppHost.csproj --no-restore
aspire do build-web -o infra -v --non-interactive
```

## Local source-generator package feed and deterministic repack guard

- **Location:** `tools/agent-bootstrap.ps1`, `tools/agent-bootstrap.sh`, `src/lib/IHFiction.SourceGenerators/IHFiction.SourceGenerators.csproj`, `.artifacts/packages/IHFiction.SourceGenerators.0.1.0-local.nupkg`
- **Symptom:** Consumers of `IHFiction.SourceGenerators` need the latest local analyzer/source-generator code before normal repo restore/build. A plain project reference is not enough because analyzers are consumed through NuGet analyzer assets.
- **Why it is needed:** The repo packages `IHFiction.SourceGenerators` as version `0.1.0-local` into a local feed under `.artifacts/packages`, then restores projects that reference that package. Bootstrap publishes only when no `IHFiction.SourceGenerators*.nupkg` artifact exists, regardless of its version/suffix. Pass `-ForceSourceGeneratorPackage` to `agent-bootstrap.ps1` or `--force-source-generator-package` to `agent-bootstrap.sh` to repack after source-generator changes; publication also clears the global NuGet cache for the configured local version so restore does not reuse a stale analyzer package.
- **Unusual plumbing:** NuGet `.nupkg` output is not byte-for-byte deterministic because generated package metadata entries such as `_rels/.rels` and `package/services/metadata/core-properties/*.psmdcp` change between packs. The bootstrap scripts therefore pack into a temp feed, compare normalized package payload entries while ignoring those metadata entries, and only replace the tracked local package when real content changed. The Bash implementation requires `python3` for equivalent ZIP-aware comparison and uses a subshell `EXIT` trap so its temporary feed is removed on both success and failure.
- **Why the workaround is narrow:** The normalized comparison ignores only NuGet-generated package metadata. Analyzer DLLs and packaged dependency payloads still participate in the content hash comparison.
- **Removal criteria:** Remove this local package/feed flow only after source generators are consumed in a way that does not require a local NuGet package, or after `IHFiction.SourceGenerators` is published to a real package feed with a versioning workflow that replaces `0.1.0-local`.

When testing removal or changes:

```powershell
./tools/agent-bootstrap.ps1
git status --short
dotnet build .\src\IHFiction.WebClient\ --no-restore
```

Running bootstrap twice without source-generator changes should not dirty `.artifacts/packages/IHFiction.SourceGenerators.0.1.0-local.nupkg`.

To explicitly refresh the package after source-generator changes:

```powershell
./tools/agent-bootstrap.ps1 -ForceSourceGeneratorPackage
```

```bash
./tools/agent-bootstrap.sh --force-source-generator-package
```

## SharedWeb OpenAPI source-generator build edge

- **Location:** `src/lib/IHFiction.SharedWeb/IHFiction.SharedWeb.csproj`
- **Symptom:** `IHFiction.SharedWeb` needs `src/IHFiction.FictionApi/openapi.json` available before its source generator runs.
- **Why it is needed:** `SharedWeb` includes `openapi.json` as an `AdditionalFiles` input for `IHFiction.SourceGenerators`. The `ProjectReference` to `IHFiction.FictionApi` uses `ReferenceOutputAssembly="false"` so SharedWeb does not compile against the API assembly, but the project remains in the MSBuild graph so normal graph scheduling builds the API and regenerates OpenAPI before SharedWeb compilation.
- **Important constraint:** Do not replace this with a manual `MSBuild` target that builds `FictionApi`; that can create parallel builds of the same project and cause Windows file-lock failures in `obj/bin`. If this reference is changed, verify both ordinary builds and the WebClient publish workaround above.
- **Removal criteria:** Remove only when OpenAPI input generation no longer requires building the Web SDK API project as part of SharedWeb's graph, for example if OpenAPI is generated by a separate non-Web contract project or checked-in artifact with a separate freshness check.

## Aspire 17 .NET project watch support

- **Location:** `aspire.config.json`
- **Symptom:** Enabling `defaultWatchEnabled` makes migrated .NET resources fail to start with `Project ... not found in the project graph`.
- **Cause:** Aspire 17's `DotnetProjectResource` does not yet support the AppHost/service watch integration. The obsolete AppHost SDK and `ProjectResource` have been replaced with the supported explicit hosting packages and `AddDotnetProject` APIs.
- **Workaround:** Leave automatic watch at its default (off); use the dashboard Rebuild command after code changes. See [Aspire's migration guidance](https://aspire.dev/integrations/dotnet/migrate-dotnet-project-resource/).
- **Removal criteria:** Restore the watch opt-in only when the pinned Aspire version supports it for `DotnetProjectResource` and `aspire start` starts web/API resources successfully with watch enabled.
- **Verification:** `aspire start --apphost src/aspire/IHFiction.AppHost/IHFiction.AppHost.csproj --non-interactive`, then `aspire wait web --apphost src/aspire/IHFiction.AppHost/IHFiction.AppHost.csproj --non-interactive`.

## Aspire Docker/Swarm publish customization uses preview APIs

- **Location:** `src/aspire/IHFiction.AppHost/AppHost.cs`, `src/aspire/IHFiction.AppHost/Extensions/ProductionConfigExtensions.cs`, `src/aspire/IHFiction.AppHost/Extensions/DockerComposeExtensions.cs`, `src/aspire/IHFiction.AppHost/Extensions/WellKnownTests.cs`, `src/aspire/IHFiction.AppHost/IHFiction.AppHost.csproj`
- **Symptom:** Production deployment needs Docker Compose/Swarm output that Aspire's stable abstractions do not fully model yet, including OCI multi-platform image output, Docker health checks, Swarm deployment shape, Traefik labels, Docker secrets, and Cloudflare tunnel service customization.
- **Why it is needed:** The AppHost relies on Aspire APIs that are marked evaluation/preview, so warnings such as `ASPIREPIPELINES003`, `ASPIRECOMPUTE003`, `ASPIREDOCKERFILEBUILDER001`, `ASPIREPROBES001`, and `ASPIRE004` are explicitly suppressed. The production extensions then post-process generated Docker Compose resources for Swarm-specific behavior.
- **Related deployment constraints:** `LIMITATIONS.md` describes the production environment and the Swarm-specific output still required by this repository.
- **Removal criteria:** Revisit on every Aspire major/minor upgrade. Remove suppressions and custom publish mutations when Aspire exposes stable APIs that produce the required Docker Compose/Swarm output directly.

Verification should include:

```powershell
./tools/agent-bootstrap.ps1
dotnet build .\src\aspire\IHFiction.AppHost\IHFiction.AppHost.csproj --no-restore
aspire do build-web -o infra -v --non-interactive
```

Use `aspire do push -o infra -v` only when intentionally pushing images.

## Docker Swarm Compose schema cleanup and manual deploy fields

- **Location:** `src/aspire/IHFiction.AppHost/Extensions/ProductionConfigExtensions.cs`, `src/aspire/IHFiction.AppHost/Extensions/DockerSwarmExtensions.cs`, `LIMITATIONS.md`
- **Symptom:** Aspire's Docker Compose output is close to what Swarm needs but includes fields Swarm ignores or parses differently, and some deployment fields are not generated from Aspire annotations.
- **Why it is needed:** The production Compose customization clears `depends_on`, `expose`, and container `restart` values that are not useful for Swarm. It also manually sets `deploy.replicas` from Aspire replica annotations because those annotations are not emitted as Swarm replicas in the generated Compose output. `DockerSwarmExtensions.AddGracefulUpdate` avoids fields whose generated schema typing has had upstream issues.
- **Removal criteria:** Remove the cleanup/manual assignment only after generated Aspire Docker Compose output from the repo's pinned Aspire version can be deployed to Swarm without those edits; update `LIMITATIONS.md` at the same time.

## FictionApi OpenAPI generation disabled for cross-runtime and CI builds

- **Location:** `src/IHFiction.FictionApi/IHFiction.FictionApi.csproj`
- **Symptom:** OpenAPI document generation runs the built API assembly via `Microsoft.Extensions.ApiDescription.Server`. This is useful for local/default builds but fragile or wasteful during container cross-runtime builds and CI builds.
- **Why it is needed:** The project disables `OpenApiGenerateDocuments` when `RuntimeIdentifier` or `ContainerRuntimeIdentifier` differs from `HostRuntimeIdentifier`, and when `ContinuousIntegrationBuild=true`. This avoids trying to execute an assembly for a runtime that may not match the current host and keeps CI deterministic.
- **Tradeoff:** Builds where OpenAPI generation is disabled rely on the existing `src/IHFiction.FictionApi/openapi.json` artifact. If API contract changes are made, run a normal host-runtime build locally to refresh it before relying on SharedWeb source generation.
- **Removal criteria:** Remove only if OpenAPI generation becomes host-independent for cross-runtime publish/container builds, or if the API client generation no longer depends on a generated OpenAPI file.

## Blazor Server editor SignalR payload size increase

- **Location:** `src/IHFiction.WebClient/Program.cs`
- **Symptom:** Large paste operations in the Markdown/content editor can exceed the default Blazor Server SignalR message size.
- **Why it is needed:** The app raises `MaximumReceiveMessageSize` to 10 MB so large editor payloads do not immediately fail.
- **Tradeoff:** This increases the maximum server-side message size globally for interactive server components.
- **Removal criteria:** Replace with client-side chunking or another upload/edit protocol that does not send very large editor payloads as single SignalR messages. After removal, manually test large paste/edit flows in the story/chapter editor.

## Universal HATEOAS instead of content negotiation

- **Location:** API response design; see `LIMITATIONS.md` under ".NET 10 Minimal API Content Negotiation"
- **Symptom:** Minimal APIs do not provide the content negotiation behavior needed to automatically switch between plain JSON and HATEOAS-enhanced JSON based on `Accept` headers.
- **Why it is needed:** Endpoint `.Produces<T>()` metadata is documentation-oriented and does not provide runtime response selection. Rather than hand-rolling negotiation on every endpoint, the project currently returns hypermedia links universally.
- **Tradeoff:** Clients always receive link metadata, even when they would otherwise prefer a smaller plain representation.
- **WebClient exception:** `MarkdownResponseMiddleware` performs centralized `text/markdown` negotiation only for successful Razor component page responses. It extracts the shared layout's marked main-content region and converts rendered HTML to Markdown; it does not negotiate FictionApi response shapes.
- **Removal criteria:** Revisit if ASP.NET Core Minimal APIs gain first-class response content negotiation and OpenAPI support for multiple response schemas/content types per endpoint, or if the project adopts a separate endpoint/versioning strategy for hypermedia.

## MongoDB EF Core package retained mostly for ObjectId serialization

- **Location:** data access code and `Directory.Packages.props`; see `LIMITATIONS.md` under "MongoDB.EntityFrameworkCore Package Compatibility Issues"
- **Symptom:** `MongoDB.EntityFrameworkCore` has EF Core 10 compatibility gaps, including incomplete discriminator behavior and missing EF-style async query methods.
- **Why it is needed:** The project bypasses the EF abstraction for MongoDB operations and uses the MongoDB driver directly where needed. The `MongoDB.EntityFrameworkCore` package remains installed primarily for `ObjectIdJsonConverter`, which keeps `ObjectId` serialization consistent when MongoDB identifiers flow through PostgreSQL-backed entities and JSON APIs.
- **Tradeoff:** Data access patterns differ between PostgreSQL and MongoDB, and the dependency remains even though most MongoDB data access avoids EF Core.
- **Removal criteria:** Remove when either MongoDB.EntityFrameworkCore fully supports the repo's EF Core version and desired async/query behavior, or the project replaces the needed converter with an internal `ObjectIdJsonConverter` and can drop the package.

## Temporary Bcl.Cryptography and YamlDotNet security overrides

- **Location:** `Directory.Packages.props` (`Microsoft.Bcl.Cryptography`, `YamlDotNet`), with direct references in SharedWeb, FictionApi, and AppHost.
- **Symptom:** restore fails with NU1903 for `Microsoft.Bcl.Cryptography` 10.0.14 ([GHSA-jhxf-6qff-p2jg](https://github.com/advisories/GHSA-jhxf-6qff-p2jg)) and `YamlDotNet` 18.1.0 ([GHSA-r5w3-c3gf-w53h](https://github.com/advisories/GHSA-r5w3-c3gf-w53h)).
- **Cause:** `Microsoft.IdentityModel.Tokens` (via Aspire.Keycloak.Authentication/JwtBearer) and `Aspire.Hosting` (via KubernetesClient) resolve the vulnerable versions transitively.
- **Removal criteria:** upstream parents resolve patched versions (Bcl.Cryptography >= 10.0.16/11.0.1, YamlDotNet >= 18.1.2) without the overrides. Verify with `dotnet restore` and `dotnet list package --vulnerable --include-transitive`.
