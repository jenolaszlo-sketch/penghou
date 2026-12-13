# D-PB009: Distribution independently consumed (G-P09)
# D-PB010: Release artifacts and documentation verified (G-P10)
# D-PB011: Canonical integration and remote identity verified (G-P11)

**Date:** 2026-12-13
**Release candidate:** `Penghou.MutationHarness.Tool` **0.1.0-preview.6** (unpublished)

---

## 1. Distribution inventory (D-PB009)

| Component | Identity | Distribution mechanism |
|---|---|---|
| NuGet package | `Penghou.MutationHarness.Tool` 0.1.0-preview.6 | NuGet (unpublished candidate) |
| CLI tool | `mh`, net8.0, `PackAsTool` | inside the package |
| Independent witnesses | `StrykerIndependentWitness`, `CargoMutantsIndependentWitness` | embedded in the package DLL — confirmed by string search inside `MutationHarness.dll` |
| Engine classification | `EngineOutcome` | embedded in the package |
| Control register | `control-register.json` | embedded in the package |
| Reusable workflow | `.github/workflows/mutation-qualification-reusable.yml` | `workflow_call`, consumable by downstream repositories |
| Configuration contract | `adoption/andirit/mutation-qualification.json` | reference schema |
| Engine/platform matrix | `NativeQualification/fixtures/js/engine-pins.json` | machine-readable |
| Documentation | `eng/mutation-harness/docs/MUTATION-HARNESS.md` | in-repository |
| Consumer example | `eng/mutation-harness/adoption/andirit/` (7 files) | in-repository |

**Independent consumption, isolated environments, no source reference:**

| Environment | Mechanism | Lifecycle |
|---|---|---|
| Hosted windows-latest | `dotnet tool install --add-source <job-built feed>` | normalize → reconcile → policy → seal → verify, all three engines, plus tamper/unsupported negative controls |
| Hosted ubuntu-latest | same | same |
| Local Windows (this commission) | same | same, including the cargo-mutants evidence pair |

Both hosted consumer jobs verified `penghou.mutationharness.tool (version '0.1.0-preview.6') was successfully installed`.

## 2. Release artefacts and documentation (D-PB010)

| Artifact | Bytes | SHA-256 | SHA-512 |
|---|---:|---|---|
| `Penghou.MutationHarness.Tool.0.1.0-preview.6.nupkg` | 1 414 223 | `5D3B5AA4C06CD3F2809D6DEA32E5D68CA5C216C2FDAAEFE794962465EB0D4807` | `680BA12BDBDA8E0CB8BE056FBB8CCF56D44BC777756ACA100D2BFCC5C475675E3E3050099F095A78D143177499B4445DE65049CB726471EA30F7357C63497C04` |
| `Penghou.MutationHarness.Tool.0.1.0-preview.6.snupkg` | 51 759 | `F7245258C19D70F6A48BDAD1D27C3C18957EE67C06388FA0FCFDE7B593739B77` | `48B2847CDF7B0A9EB4CBACF8FA09CA95D02799C4503767653770C058FC09AFF8EB6AE22B0E0A4CB8DA225C10EFD203C5CEDEAC2F93BA9F21107E1B21BC5E94ED` |

**Package inspection:** identity/version confirmed; 57 entries; `tools/net8.0/any/` payload; `Registration`/`ToolCommandName=mh`; Apache-2.0; repository metadata present; `EngineOutcome`, `control-register.json` and `CargoMutantsIndependentWitness` confirmed **inside** `MutationHarness.dll`; **no workstation path** present; no secrets, no evidence archives, no duplicated binaries; no Penghou product dependency (the harness library is `IsPackable=false` and the tool is the only packable project under `eng/mutation-harness`).

**Documentation verified** against the implementation: every CLI command documented in `docs/MUTATION-HARNESS.md` exists and was exercised; the supported matrix matches `engine-pins.json`; the failure-diagnosis table matches the observed exit codes (0/1/2/4/130).

**Documented upgrade process** distinguishes engine version changes, report-schema changes, harness implementation changes, witness changes, canonical evidence-schema changes and downstream configuration changes, each with its required evidence.

## 3. Canonical integration and remote identity (G-P11: PASS)

| Item | Value |
|---|---|
| Final canonical commit | **`90567f4c643bb8ebf0e227e37a12b5675f24bd40`** |
| Remote `main` (independent ref query) | `90567f4c643bb8ebf0e227e37a12b5675f24bd40` — **identical** |
| Working tree | clean (0 entries) |
| Worktrees | 3 — the same three present at admission; **none created** |
| Canonical source identity | local HEAD == remote ref == merge source, verified by `git ls-remote` rather than by push exit status |
| Product isolation | `git diff --name-only` against the predecessor seal shows changes confined to `eng/mutation-harness/**` and `.github/workflows/**` |
| Candidate provenance | packed from canonical `main` at `90567f4` |
| Evidence seal | `eng/mutation-harness/evidence/PENGHOU-MUTATION-PUBLICATION-01/` |
| Publication status | **withheld** |

Suite at seal: **252/252** harness tests on net8.0 and net10.0, plus 25/25
fixture oracles. Control headline derived live: **14 of 14 controls
mechanically enforced, 52 registered witnesses**.