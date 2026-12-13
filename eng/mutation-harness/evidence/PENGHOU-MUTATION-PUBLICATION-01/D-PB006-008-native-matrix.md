# D-PB006: Native matrix requalification (G-P06)
# D-PB007: Unsupported boundary (G-P07)
# D-PB008: Populations and metrics independently reconciled (G-P08)

**Date:** 2026-12-13
**Hosted runs:** `49170098586`, `49170728399`

---

## 1. Native matrix requalification (G-P06: PASS — all five cells)

Re-executed with the corrected distribution, each cell on hosted runners with
pinned engines and locked restoration:

| Engine | Version | Platform | Result | Population | DKR | Strict effectiveness |
|---|---|---|---|---|---|---|
| Stryker.NET | 4.2.0 | windows-latest | **success** | 18 (10K/3S/2Ign/2NC/1CE) | 10/13 = 76.92% | 10/15 = 66.67% |
| StrykerJS | 10.1.1 | windows-latest | **success** | 20 (15K/3S/2NC) | 15/18 = 83.33% | 83.33% |
| StrykerJS | 10.1.1 | ubuntu-latest | **success** | 20 (15K/3S/2NC) | 15/18 = 83.33% | 83.33% |
| cargo-mutants | 25.0.0 | windows-latest | **success** | 22 (19 caught/3 missed) | 19/22 = 86.36% | 86.36% |
| cargo-mutants | 25.0.0 | ubuntu-latest | **success** | 22 (19 caught/3 missed) | 19/22 = 86.36% | 86.36% |

For every qualified cell the full chain is established: genuine engine
execution → native report preservation (with SHA-256) → production
normalization → independent witness reconciliation (zero findings) → policy
evaluation → evidence sealing → independent verification.

Cargo-mutants' three survivors are the fixture's deliberately unasserted
contracts (`format_list` ×2, `is_adult`), corroborated by the preserved
`.diff` files — the population is genuine, not manufactured.

## 2. Unsupported boundary (G-P07: PASS — accurately represented)

| Cell | State |
|---|---|
| Stryker.NET 4.2.0 on ubuntu-latest | **UNSUPPORTED** |

Evidence: the bounded-investigation job runs both invocation forms and records
the engine-side stack trace; exit 134 with the trace entirely inside
`Stryker.Core.Initialisation.InputFileResolver`; absolute native paths change
the failure mode rather than fixing it; the harness absent from the trace.

Protection against misrepresentation:

- the investigation job is a **separate, explicitly named** job
  ("Bounded investigation — Stryker.NET on Linux (R-01)") documented as not a
  qualification cell;
- the reusable workflow accepts an engine only when its qualification cell is
  declared in `engine-pins.json`;
- the supported matrix is published both machine-readably
  (`engine-pins.json`) and human-readably (D-PB006, terminal report);
- no skip, no ignored failure and no permissive exit handling manufactures a
  green cell — the run reports failure for that job and the overall run is
  failure because of it, exactly as it should be.

## 3. Populations and metrics independently reconciled (G-P08: PASS)

Every population was recomputed from the preserved raw artifact, not inherited:

| Engine | Artifact | Recount | Agreement |
|---|---|---|---|
| Stryker.NET | `native-stryker-windows-49022316719.json` | 18 / 10 / 3 / 2 / 2 / 1 | matches |
| StrykerJS (win) | `native-strykerjs-windows-49022316719.json` | 20 / 15 / 3 / 2 | matches |
| StrykerJS (ubuntu) | `native-strykerjs-ubuntu-49022316719.json` | 20 / 15 / 3 / 2 | matches |
| cargo (ubuntu) | outcomes + mutants pair | 22 / 19 / 3 | matches |
| cargo (windows) | outcomes + mutants pair | 22 / 19 / 3 | matches |

Metric verification performed:

- **DKR numerator and denominator** — `Killed / (Killed + Survived)`; excluded,
  uncovered and compile-error mutants stay OUTSIDE the denominator and remain
  visible as separate counts.
- **Strict effectiveness** — `Killed / (Killed + Survived + NoCoverage)`; the
  two uncovered Stryker.NET mutants are counted as undetected (10/15, not
  10/13). Uncovered mutants cannot disappear from headline reporting.
- **Native score** — engine-reported (`Killed / TotalGenerated`) and recorded
  alongside the canonical metrics, with no silent equivalence between engines.
- **cargo-mutants has no coverage concept**, so its strict effectiveness equals
  its DKR by construction; this is stated rather than hidden.
- Native status strings are preserved next to the canonical classifications.

Independence verified: the witnesses parse the raw artifacts and recompute
counts and metrics themselves; they do not call the production normalizer, the
classification map or the population aggregation. Production normalization does
not validate itself, and disagreement is a detected defect.