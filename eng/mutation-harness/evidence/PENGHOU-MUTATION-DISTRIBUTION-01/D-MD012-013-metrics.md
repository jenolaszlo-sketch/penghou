# D-MD012: Canonical metrics specification
# D-MD013: Independent metrics reconciliation

**Deliverables covered:** D-MD012, D-MD013
**Date:** 2026-12-13

---

## 1. Canonical metrics specification (D-MD012)

Every metric is recomputed at evaluation time from the population. A published
ratio that cannot be recomputed from the population is a **detected defect
(exit 2)**, never accepted.

| Metric | Numerator | Denominator | Definition notes |
|---|---|---|---|
| Total population | — | — | every generated mutant, each with exactly one terminal disposition |
| Killed / caught | Killed | — | Stryker: `Killed`; cargo: `CaughtMutant` |
| Surviving / missed | Survived | — | Stryker: `Survived`; cargo: `MissedMutant` |
| Uncovered | NoCoverage | — | engine-reported only; never inferred |
| Excluded / ignored | Excluded | — | engine-reported only; never inferred |
| Compile errors | CompileError | — | Stryker: `CompileError`; cargo: `Unviable` |
| Timeouts | TimedOut | — | always outside every kill ratio |
| Other engine outcomes | RuntimeError, Unknown | — | surfaced, never absorbed into Cancelled |
| Native reported score | Killed | TotalGenerated | engine-reported where the engine publishes one |
| **Canonical DKR** | Killed | **Killed + Survived** | the primary score; always reported with its denominator |
| **Strict effectiveness** | Killed | **Killed + Survived + NoCoverage** | **uncovered mutants are UNDETECTED, never removed** |
| Unresolved | TimedOut + RuntimeError + Unknown | — | independently gate-able |

**Guarantees enforced mechanically:**

- **No invisible exclusions.** The reconciliation recomputes
  `classified == total`; a population member that is not classified fails.
- **No unexplained denominator changes.** DKR's denominator is asserted to be
  exactly `Killed + Survived` at every evaluation.
- **No successful qualification of a missing population.** An empty population
  throws; a generated mutant with no outcome throws; a report whose own totals
  disagree with its rows throws.
- **No silent aggregation across incompatible metrics.** Each engine's native
  vocabulary is preserved and mapped explicitly; cargo-mutants has no coverage
  concept, so its strict effectiveness equals its DKR **by construction and the
  specification says so**.
- **No automatic conversion of a favourable DKR into a claim of adequate test
  effectiveness.** `mh policy` reports both metrics separately; a consumer must
  choose which gate to apply.
- **Explicit zero-denominator handling.** A zero DKR denominator or strict
  denominator produces an explicit "cannot be evaluated" failure, never a zero.
- **Explicit timeout handling.** Timeouts are counted, reported and included in
  the unresolved metric.
- **Independent recomputation.** The shipped `mh reconcile` recomputes DKR, the
  strict metric and the unresolved count from the raw artifact through a witness
  that does not reuse the production normalizer.

## 2. Independent metrics reconciliation (D-MD013)

Executed against genuine hosted evidence through the packaged tool:

| Engine | Platform | Population | DKR (declared) | Strict effectiveness | Unresolved | Witness agreement |
|---|---|---|---|---|---|---|
| Stryker.NET | windows-latest | 18 | 0.769231 (13) | 0.666667 (15) | 0 | yes, zero findings |
| StrykerJS | windows-latest | 20 | 0.833333 (18) | 0.833333 (18) | 0 | yes, zero findings |
| StrykerJS | ubuntu-latest | 20 | 0.833333 (18) | 0.833333 (18) | 0 | yes, zero findings |
| cargo-mutants | windows-latest | 22 | 0.863636 (22) | 0.863636 (22) | 0 | yes, zero findings |
| cargo-mutants | ubuntu-latest | 22 | 0.863636 (22) | 0.863636 (22) | 0 | yes, zero findings |

Negative controls demonstrating the guarantees:

| Injected defect | Detection |
|---|---|
| Killed count inflated in the normalized record | five findings: denominator, classified-vs-total, DKR, native score, witness disagreement → exit 2 |
| DKR published as an unrecomputable value | "published DKR != recomputed" → exit 2 |
| Raw artifact substituted after normalization | SHA-256 mismatch → exit 2 |
| Uncovered mutants excluded from the record | classification accounting failure → exit 2 |