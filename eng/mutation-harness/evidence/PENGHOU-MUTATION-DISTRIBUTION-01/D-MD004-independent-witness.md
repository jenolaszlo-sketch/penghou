# D-MD004: Independent witness architecture
# D-MD005: cargo-mutants witness implementation report
# D-MD006: Independent witness qualification results

**Deliverables covered:** D-MD004, D-MD005, D-MD006
**Date:** 2026-12-13

---

## 1. Architecture (D-MD004)

Independence is structural, not asserted. Each engine's witness:

- lives in `MutationHarness/NativeQualification/` beside the production normalizer
  but **reuses none of its code** — not the normalizer, not the classification
  map, not the population aggregation;
- re-reads the raw artifacts from disk and re-derives the population and every
  metric;
- preserves the engine's native vocabulary and derives canonical
  classifications through its own mapping;
- fails closed on every recognised defect shape;
- is embedded in the shipped package, so a consumer reconciles with the same
  witness the harness used.

| Engine | Artifact(s) consumed | Witness |
|---|---|---|
| Stryker.NET | `mutation-report.json` (standard mutation-testing schema) | `StrykerIndependentWitness` |
| StrykerJS | `reports/mutation/mutation.json` (same schema, `framework.name` discriminator) | `StrykerIndependentWitness` |
| cargo-mutants | `outcomes.json` (results) + `mutants.json` (population descriptors) | `CargoMutantsIndependentWitness` |

## 2. cargo-mutants witness implementation (D-MD005)

Native vocabulary preserved and mapped explicitly:

| Native summary | Canonical | Rationale |
|---|---|---|
| `CaughtMutant` | Killed | a test failed for this mutant |
| `MissedMutant` | Survived | every test passed |
| `Timeout` | TimedOut | exceeded the configured timeout |
| `Unviable` | CompileError | the mutant could not be built |

**Genuine evidence correction.** The first implementation identified the
unmutated control run by `summary: "Baseline"`. The genuine report emits
`scenario: "Baseline"` **with** `summary: "Success"`. Matching on the summary text
alone misclassified the control run as a mutant outcome and failed real evidence.
The witness now identifies a mutant result **structurally** (scenario is an object
carrying a `Mutant`); the control run is counted separately. This discovery is
only possible because the witness was qualified against a genuine artifact
rather than a hand-written fixture.

The witness independently recomputes `total_mutants`, `caught`, `missed`,
`timeout` and `unviable` and **rejects a report whose own totals disagree with
its rows**.

## 3. Witness qualification results (D-MD006)

Against the genuine hosted pair (22 mutants, 19 caught, 3 missed):

| Result | Value |
|---|---|
| Population independently derived | 22 |
| Caught / missed / timeout / unviable | 19 / 3 / 0 / 0 |
| Baseline control runs detected | 1 |
| Definitive kill ratio recomputed | 19/22 = 86.36% |
| Native vocabulary retained | `CaughtMutant`, `MissedMutant` present; canonical names absent |
| Cross-platform equality with the Windows pair | identical population and ratios |

**Negative controls (all 13 required by the charter, all detecting):**

| # | Control | Outcome |
|---|---|---|
| NC01 | Missing mutant descriptors | `FileNotFoundException` |
| NC02 | Missing outcomes artifact | `FileNotFoundException` |
| NC03 | Truncated report | fail closed (invalid JSON) |
| NC04 | Unknown native status | fail closed — never coerced |
| NC05 | Duplicate outcome for one mutant | fail closed |
| NC06 | Outcome for a mutant never generated | fail closed |
| NC07 | Generated mutant with no outcome | fail closed |
| NC08 | Altered outcome classification | fail closed (contradicts the engine's own totals) |
| NC09 | Altered reported metrics | fail closed |
| NC10 | Unsupported report schema | fail closed |
| NC11 | Duplicate mutant descriptor | fail closed |
| NC12 | Empty population | fail closed |
| NC13 | Preserved evidence modified by a control | fail closed |

Every control first asserts that the mutation actually landed (the mutated file
differs from the preserved evidence), so no control can pass vacuously.
**19/19 witness tests pass.**

## 4. Register and control-count reconciliation

The register gained **NC-14** — "every engine in the supported matrix is
reconciled by a separately maintained independent witness". The headline is
derived live by `mh controls`:

```
14 of 14 controls mechanically enforced (0 partial, 0 open, 0 policy-only)
registeredWitnesses: 52
```

The witness count is recomputed from the register rows, never copied from a
previous document. Suite state: **240/240** harness tests on net8.0, plus 25/25
fixture oracles.