# D-MHQ023–029: Package Design, Integrity and Workflow Qualification

**Commission:** PENGHOU-MUTATION-HARNESS-QUALIFICATION-01
**Phases H and I — NuGet tool distribution and reusable CI**
**Date:** 2026-12-11

---

## 1. Package identity (D-MHQ023)

| Field | Value |
|---|---|
| Product | Penghou Mutation Harness |
| `PackageId` | **`Penghou.MutationHarness.Tool`** |
| `ToolCommandName` | **`mh`** |
| `PackAsTool` | `true` |
| Version | **`0.1.0-preview.1`** |
| License | Apache-2.0 |
| Distribution | NuGet.org — **NOT published** |
| Versioning | Independent of Penghou product package families |

**Only the CLI project is packable.** The core library, tests and fixtures are
bundled as internal dependencies. No internal engineering library is exposed as
a separate package, and no dependency on any Penghou product runtime package was
introduced. Consumers never need to clone Penghou.

### Runtime strategy (evidence-based)
.NET 8 LTS ended **2026-11-10**; at 2026-12-11 it is out of support. The
package multi-targets `net8.0;net10.0` so all existing net8.0 qualification
evidence remains valid while the public package also ships a supported TFM.
`System.Text.Json` is referenced only on net8.0 (NU1510: implicit in net10.0).

## 2. Dependency and security assessment (D-MHQ024)

| Dependency | Version | Assessment |
|---|---|---|
| `System.CommandLine` | 2.0.0-beta4.22272.1 | **Prerelease.** Carried over from the CLI's existing implementation. Recorded as an avoidable-prerelease debt; a stable release should be adopted at the release revision. |
| `Microsoft.Extensions.Hosting` | 8.0.0 | Stable, no advisory |
| `Microsoft.Extensions.Logging` | 8.0.0 | Stable, no advisory |
| `Microsoft.Extensions.Logging.Abstractions` | 8.0.0 | Stable, no advisory |
| `Newtonsoft.Json` | 13.0.3 | Stable, no advisory |
| `System.Text.Json` | 8.0.5 (**net8.0 only**) | **Remediates the two GHSA advisories** (`GHSA-8g4q-xg66-9fp4`, `GHSA-hh2w-p6rv-4g7w`) that were open in the predecessor |

Builds clean under the repository's `TreatWarningsAsErrors=true`; the CI run
reports zero warnings.

## 3. Package integrity (D-MHQ025)

| Identity | Local (this host) | CI windows-latest | CI ubuntu-latest |
|---|---|---|---|
| SHA-256 | `9B6FE40B8048591F557FA126E593F9BF3F8B4687617384729B0D9C386502C33C` | `3D9C6D970E0F71C12C5E8D8697FF8D4A0FD76C486E92EDB02F295E1D395BCF82` | `C980316F724C2EB8A0C4926D5E6F963EACB3661FC40D723B362527EAECA3D4A4` |
| Size | 2687.2 KB | 2687.1 KB | 2686.8 KB |

**The digests differ per build environment.** This is recorded as a fact, not
hidden: the publication workflow pins an exact commit and verifies the exact
package bytes and hashes produced from that commit, so "the package distributed
is the package qualified" is enforced by hash equality on one build rather than
by an assumed reproducible digest.

Package contents: `tools/net8.0/any/…` and `tools/net10.0/any/…` (multi-target),
`lib/…` (bundled core library), `README.md`, `PackageIcon`-free, Apache-2.0
license metadata, repository commit provenance.

## 4. Package-only consumer qualification (D-MHQ026/027)

### Windows — executed locally, against a controlled local feed
| Step | Result |
|---|---|
| `dotnet new tool-manifest` in a clean consumer directory | ✅ |
| `dotnet tool install Penghou.MutationHarness.Tool --version 0.1.0-preview.1 --add-source <feed>` | ✅ installed |
| `dotnet mh version --json` **with no Penghou source tree present** | ✅ ran |
| `dotnet tool restore --add-source <feed>` (exact-version restore) | ✅ |
| `mh validate` invalid config → **exit 1** | ✅ deterministic rejection |
| `mh validate` valid config → **exit 0** | ✅ |
| `dotnet tool uninstall` | ✅ tool and manifest entry removed |

### Linux — executed in hosted CI (job `CLI and packaging (ubuntu-latest)`)
| Step | Result |
|---|---|
| `dotnet pack` | ✅ |
| manifest create / install / exact-version restore / `mh version` / `mh doctor` | ✅ all green |
| Package + SHA-256 uploaded | ✅ |

**Both platforms prove package-only installation without a Penghou checkout.**

## 5. Reusable workflow qualification (D-MHQ028)

`.github/workflows/mutation-harness-reusable.yml` — **prepared and
structurally validated, not executed**.

Inputs: `harness-version` (exact pin), `adapter`, `config-path`,
`evidence-path`, `max-mutants`. Outputs: `qualification-status`.

Architecture: Penghou owns the implementation; NuGet distributes versioned
packages; consumers pin an exact harness version and own their own
configuration, test suites and policies; the workflow only orchestrates and
preserves evidence.

**Fail-closed by construction:** the qualification step propagates its nonzero
exit code (no `|| true`), so a failed campaign fails the job.

**Not executed because no consumer repository is authorized to be modified in
this commission.** Consumers must reference reusable workflows by immutable
commit identity, not a moving branch — recorded as the adoption requirement.

## 6. Publication workflow readiness (D-MHQ029)

`.github/workflows/mutation-harness-publish.yml` — **prepared, manually gated,
never invoked.**

Controls:
- `workflow_dispatch` only; requires exact release commit, exact package
  version and an owner approval id.
- Verifies the checkout's HEAD equals the requested commit.
- Verifies the exact package filename and version, records SHA-256.
- Runs package-only consumer verification against those exact bytes.
- Re-verifies hashes before push.
- Fails with an explicit owner-action message if the NuGet trusted publisher is
  not configured.
- Environment `mutation-harness-release` isolates publication permissions;
  OIDC `id-token: write` only in the publish job.

**Owner action required for publication:** create a NuGet trusted publisher for
repository `jenolaszlo-sketch/penghou`, workflow
`.github/workflows/mutation-harness-publish.yml`, environment
`mutation-harness-release`. **Not created by this commission.**

## 7. Confirmations

- No public publication, no release tag, no `main` promotion.
- Existing Penghou product package families and `publish.yml` untouched.
- All three new workflow files are additions; no existing workflow modified.
- No package was pushed to NuGet.org.