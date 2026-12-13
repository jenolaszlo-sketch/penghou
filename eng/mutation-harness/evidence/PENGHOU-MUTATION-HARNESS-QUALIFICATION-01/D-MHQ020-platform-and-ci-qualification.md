# D-MHQ020–022: Windows, Linux and Hosted CI Qualification

**Commission:** PENGHOU-MUTATION-HARNESS-QUALIFICATION-01
**Phases G and H — cross-platform and hosted execution**
**Date:** 2026-12-11

---

## 1. Authoritative hosted run

| Field | Value |
|---|---|
| Run ID | **48874460808** |
| Workflow | `Mutation Harness CI` (`.github/workflows/mutation-harness-ci.yml`) |
| Trigger | push to `commission/mutation-harness-hardening-02` |
| Commit | `8a0b32f13432f6a254afec18574ba3b444ba482c` |
| Conclusion | ✅ **SUCCESS** |
| Duration | 1m47s |
| Runs recorded locally | 3 (`48873142360`, `48873690516`, `48874460808`) |

## 2. Job matrix — all PASS

| Job | OS | Result |
|---|---|---|
| Regression (net8.0) | windows-latest | ✅ 1m34s |
| Regression (net10.0) | windows-latest | ✅ 1m43s |
| Regression (net8.0) | ubuntu-latest | ✅ 39s |
| Regression (net10.0) | ubuntu-latest | ✅ 40s |
| CLI and packaging | windows-latest | ✅ 1m29s |
| CLI and packaging | ubuntu-latest | ✅ 46s |
| Native adapter smoke | windows-latest | ✅ 1m2s |
| Native adapter smoke | ubuntu-latest | ✅ 24s |

**Coverage: Windows and Linux, net8.0 and net10.0 — 8/8 jobs green.**

## 3. What each job actually verified

**Regression (both OS, both TFMs)**
1. Build the out-of-process fixture server (launched child process).
2. Build the full harness solution.
3. Harness regression suite — **143/143 tests**.
4. Semantic fixture oracle suite — **25/25 tests**.
5. Mandatory control witnesses — `ControlEnforcementTests` +
   `CanonicalOutcomeTests` + `EvidenceStoreTests` + `CheckpointManagerTests`.

**CLI and packaging (both OS)**
1. `dotnet pack` the tool → package identity and SHA-256 recorded.
2. **Package-only consumer install**: create a manifest in a clean consumer
   directory, install from the candidate feed, restore exact version, run
   `mh version --json`, run `mh doctor --json` — **with no Penghou source tree**.
3. Fail-closed exit-code contract: an incomplete campaign file is rejected.
4. Upload package + hashes as a run artifact.

**Native adapter smoke (both OS)**
1. Install pinned `dotnet-stryker` **4.2.0**.
2. `mh doctor --json` toolchain detection.
3. Fail-closed rejection of an unavailable adapter (`CargoMutants`).

## 4. Cross-platform package evidence

| Platform | Package | SHA-256 |
|---|---|---|
| windows-latest | `Penghou.MutationHarness.Tool.0.1.0-preview.1.nupkg` (2687.1 KB) | `3D9C6D970E0F71C12C5E8D8697FF8D4A0FD76C486E92EDB02F295E1D395BCF82` |
| ubuntu-latest | `Penghou.MutationHarness.Tool.0.1.0-preview.1.nupkg` (2686.8 KB) | `C980316F724C2EB8A0C4926D5E6F963EACB3661FC40D723B362527EAECA3D4A4` |

Local build (host: Windows, .NET 10 SDK): `9B6FE40B8048591F557FA126E593F9BF3F8B4687617384729B0D9C386502C33C`.

**The three digests differ.** This is recorded, not reconciled away: package bytes
are build-environment dependent (compiler, symbol provenance, embedded
untracked-source metadata). **Any published identity must be asserted against
one specific build's digest**, which is what the prepared publication workflow
does. Recorded CI artifact digests: windows `sha256:4885d…`, ubuntu
`sha256:f90a9…`.

## 5. CI artifact retention — explicitly NOT permanent

| Artifact | Size | Expires |
|---|---|---|
| `mutation-harness-windows-latest` | 2,727,725 B | **2027-01-10T21:00:38Z** |
| `mutation-harness-ubuntu-latest` | 2,727,369 B | **2027-01-10T20:59:57Z** |

These are **30-day GitHub artifact uploads**. They are **not** durable
preservation. Their SHA-256 digests, the run identity and the retention dates
are recorded in the repository evidence so the numbers remain verifiable after
expiry; re-execution is the recovery path. Package bytes are additionally
reproducible from the recorded candidate commit.

## 6. Platform annotations recorded

GitHub reported a Node.js 20 deprecation notice affecting the actions used by
this workflow (forced onto Node 24). Functionally green, but the action set
should be re-pinned at a future revision. Recorded rather than suppressed.

## 7. Defects found by hosted execution (not by local build)

| Defect | Where | Resolution |
|---|---|---|
| Non-net8.0 targets missing on test and fixture projects → `NETSDK1005` | `mutation-harness-ci.yml` regression | All five solution projects multi-targeted `net8.0;net10.0` |
| Concurrent `AssemblyInfo` generation conflict (`MSB3713`) | matrix build | Resolved by the same multi-target change |
| `dotnet new tool-manifest --output` writes `dotnet-tools.json`, not `.config/dotnet-tools.json` → consumer install failed on both platforms | `Package-only consumer install` | Workflow uses the realistic consumer flow (create manifest in the consumer directory) |

All three were **workflow/project defects, not harness defects** — the harness
itself built and tested unchanged.

## 8. Local platform qualification

| Platform | Status |
|---|---|
| Windows 11 / .NET 8 + 10 | ✅ **Qualified** — 143/143, 25/25, CLI, exit codes, package-only consumer flow (install / restore / invoke / uninstall) |

## 9. Gate results

- **G-MHQ-G: PASS** — actual hosted Windows **and** Linux execution against the
  exact admitted candidate, with all platform qualification gates satisfied.
- Windows operational qualification: ✅. Linux operational qualification: ✅.