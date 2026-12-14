# D-PB021: Publication completed and independently qualified

**Date:** 2026-12-14
**Package:** `Penghou.MutationHarness.Tool` **0.1.0-preview.6**
**Publication path:** `.github/workflows/publish.yml`, `family: MutationHarness`
**Publication run:** `49344388144`
**Public-consumption runs:** `49350150908` (windows-latest + ubuntu-latest)

---

## 1. Publication (G-P13: PASS)

| Item | Value |
|---|---|
| Registry index | `https://api.nuget.org/v3-flatcontainer/penghou.mutationharness.tool/index.json` lists `0.1.0-preview.6` |
| Package identity | `Penghou.MutationHarness.Tool`, `0.1.0-preview.6`, `Apache-2.0`, git repository metadata |
| Symbol package | published alongside |
| Artifacts published | `.nupkg` and `.snupkg` — exactly the two authorized |
| Packages NOT published | none; no existing Penghou package was republished |
| Credential model | GitHub OIDC via `NuGet/login@v1`, one temporary API key per job. No long-lived key exists |

The publish job ran qualification first: full harness suite on .NET 8 and
.NET 10, derived control headline, net8.0-pinned pack, exact artifact set,
hash recording, immutable-collision rejection, and isolated package-only
consumption. Only then did it exchange the OIDC token and push.

**A defect in the publish job is recorded rather than hidden:** its final step,
which reconciles registry state, failed only because nuget.org indexing
exceeded the step's 200-second budget. The package had already been pushed and
was listed by the time the run was inspected, so this is a workflow tuning
defect, not a publication failure. The authoritative evidence is the registry's
own index, which this commission queried directly.

## 2. Published-artifact integrity (G-P10/P14 support)

The published `.nupkg` bytes differ from the qualified artifact bytes. nuget.org
applies documented transformations; the only difference found was:

| Comparison | Result |
|---|---|
| Qualified artifact entries | 57 |
| Published artifact entries | 58 |
| Payload entries differing | **none** |
| Added entry | `.signature.p7s` — the nuget.org author signature |

So the published package contains exactly the qualified payload plus the
registry's signature. The published nupkg SHA-256 is
`82BC831EF519BE64C5D13A3B57CB1BEBE198A58ABB9A3C39F604A76E380F3B0B`
(1 427 224 bytes); the qualified artifact's SHA-256, recorded by the workflow's
qualification job, is `0b302d4ca43fd419d044adaee3a47a9675e6679461ee6c9df63bd97743b69ef7`.
The difference is the documented transformation, not a content change.

## 3. Independent public consumption (G-P14: PASS)

Proven in an isolated hosted consumer on **both** platforms — the consumer
installs from nuget.org with no local source and no repository source:

| Step | windows-latest | ubuntu-latest |
|---|---|---|
| Registry indexing wait | ✓ | ✓ |
| Published identity and provenance (nuspec, git repository metadata) | ✓ | ✓ |
| Published structure (author signature present) | ✓ | ✓ |
| Install into an isolated directory | ✓ | ✓ |
| `mh version` / `mh controls` (derived 14-of-14 headline) | ✓ | ✓ |
| normalize a genuine preserved native report | ✓ | ✓ |
| reconcile against the independent witness, zero findings | ✓ | ✓ |
| policy satisfied | ✓ | ✓ |
| seal + verify | ✓ | ✓ |
| Negative control: tampered population rejected with exit 2 | ✓ | ✓ |

The same lifecycle was also proven locally on the workstation in a directory
holding only `dotnet-tools.json` and the raw native reports.

Windows used the genuine Stryker.NET report
(`native-stryker-windows-49022316719.json`); Linux used the genuine StrykerJS
report (`native-strykerjs-ubuntu-49022316719.json`) — so the public proof runs
on each platform against the native evidence that platform actually produced.

## 4. Canonical publication entry point

`.github/workflows/publish.yml` is now the single NuGet publication entry point
for the repository, with `family` selecting `Transport`, `Workflow`,
`IOProtocols` or `MutationHarness`. The consolidation is recorded in
`eng/mutation-harness/docs/MUTATION-HARNESS.md` §14 and in D-PB020.

## 5. Retained failure evidence

The following are preserved as evidence rather than deleted:

| Run | Outcome | Why retained |
|---|---|---|
| `49230267571`, `49284787092`, `49286604687` | OIDC exchange failed — workflow-filename binding | Established that the trusted-publisher filename cannot be edited, which drove consolidation |
| `49330965729` | qualification failed — fixture server not built | Established that the process-boundary fixture server is not part of the harness solution and must be built explicitly |
| `49335427412` | publish failed — hash path rewrite no-op | Established that qualification and publication must record the same names |
| `49344388144` | published; reconciliation step timed out | The successful publication; the timeout is a tuning defect recorded above |