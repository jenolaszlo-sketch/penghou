# D-PB020: Consolidated NuGet publication through `publish.yml`

**Date:** 2026-12-14
**Decision:** owner-selected — reuse the existing canonical publication workflow
rather than add further trusted-publishing policies.
**Canonical NuGet publication entry point:** `.github/workflows/publish.yml`

---

## What changed

| Change | Detail |
|---|---|
| `publish.yml` family selection | `options: [Transport, Workflow, IOProtocols]` → `[..., MutationHarness]` — **the only existing line modified** |
| `publish.yml` new jobs | `mutation-qualify`, `mutation-publish`, `mutation-public`, each gated on `inputs.family == 'MutationHarness'` |
| `mutation-harness-publish.yml` | **removed** — superseded; publication is now consolidated |

`git diff` against the previous state: **1 line changed, 398 added, 0 removed
from existing behaviour**. The Transport, Workflow and IOProtocols job graphs,
their `if:` conditions, their environment protections and their OIDC login steps
are untouched. Selecting any existing family executes exactly the same jobs as
before.

## Why the separate workflow existed and why that ended

The harness initially had its own publication workflow because it has a different
package, version line, qualification pipeline and gate. That separation is
preserved **inside** the consolidated workflow: the MutationHarness family has
its own qualify → publish → public jobs, and selecting it publishes only the
harness without republishing any existing Penghou package.

The separate *file* ended because nuget.org trusted-publisher policies bind to
the exact workflow **filename**, and that field cannot be edited on an existing
policy. Three authorized dispatches failed identically at the OIDC exchange for
that reason (D-PB019, D-PB019b). Consolidating onto `publish.yml` reuses the
existing trusted publisher, introduces no new policy and no long-lived
credential.

## What each new job does

**`mutation-qualify`** (windows-latest, `contents: read`)

Requires dispatch from `refs/heads/main` with the exact dispatch commit checked
out — the same guard the existing families use. Then:

1. resolves `PackageVersion` from `MutationHarness.Cli.csproj` by MSBuild;
2. runs the **full harness test suite on .NET 8 and .NET 10** (252 tests each);
3. re-derives the control headline through the packaged CLI (`mh controls`);
4. packs with the **net8.0 pin** (an unpinned pack produces a multi-TFM package
   whose bytes do not match the qualified candidate);
5. requires exactly one `.nupkg` and one `.snupkg` for the exact version;
6. records SHA-256 for both artifacts;
7. **rejects an already-published version** — NuGet packages are immutable, so a
   collision must fail rather than be pushed past;
8. proves **isolated package-only consumption** from the release artifacts:
   installs the tool into a clean `RUNNER_TEMP` directory from that feed only,
   then runs `mh version` and `mh controls`;
9. uploads the qualified artifacts with their hashes and the control headline.

**`mutation-publish`** (ubuntu-latest, `environment: nuget`, `id-token: write`)

Re-verifies the downloaded bytes against the hashes recorded during
qualification, requires `NUGET_USER`, performs the same `NuGet/login@v1` OIDC
exchange the product families use, records the owner authorization in the run
summary, pushes the package then the symbol package, and finally **reconciles
actual registry state** by querying nuget.org's flat-container index — a push
exit code is not publication evidence.

**`mutation-public`** (windows-latest and ubuntu-latest, `contents: read`)

Waits for public indexing, installs from the **public registry** with no local or
repository source, identifies the published package, then proves the full
mutation-assurance lifecycle from a genuine preserved native report: normalize →
reconcile against the independent witness → policy → seal → verify. Includes a
**negative control**: a tampered population must be rejected with exit 2.

## Qualification of the workflow change before publication

The exact commands in `mutation-qualify` were executed on the workstation before
dispatch:

| Command | Result |
|---|---|
| `msbuild -getProperty:PackageVersion` | `0.1.0-preview.6` |
| pack with `-p:TargetFrameworks=net8.0` | success, 1 nupkg + 1 snupkg |
| artifact-set assertions | pass |
| SHA-256 recording | pass |

Provenance note, recorded rather than glossed: the locally packed artifacts have
different hashes from the release-candidate build recorded in D-PB009 because
`EmbedUntrackedSources`/`PublishRepositoryUrl` embed the SourceLink commit SHA.
`git diff` confirms **no harness source change** since the qualified candidate
commit — only evidence documentation. The published artifact's own hash is
recorded by the workflow's qualification job and reconciled after publication.