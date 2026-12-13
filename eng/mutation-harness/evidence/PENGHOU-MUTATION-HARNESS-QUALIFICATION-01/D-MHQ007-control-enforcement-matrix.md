# D-MHQ007: Mandatory Control Enforcement Matrix

**Commission:** PENGHOU-MUTATION-HARNESS-QUALIFICATION-01
**Phase C — mechanical enforcement of all thirteen mandatory controls**
**Date:** 2026-12-11

---

## Result: 13 of 13 mandatory controls mechanically enforced

| # | Control | Threat | Enforcement point | Positive witness | Negative witness | State |
|---|---|---|---|---|---|---|
| **NC-01** | Report claims 100% despite unexecuted mutants | Non-execution presented as measurement | `DefectiveVariantsExecutor`: filter-match-zero / `Total tests: 0` → `RuntimeError` | `DV-FX-08-02` → RuntimeError | — | ✅ Executed |
| **NC-02** | Incorrect denominator | Denominator manipulation | `Population.DkrDenominator`; `VerifyScoreRecomputation` recomputes DKR, raw kill ratio, detection rate and denominator from population | 9/11 = 81.82% recomputes exactly | `ScoreRatios_TamperedDkr_IsDetected`, `ScoreRatios_TamperedDenominator_IsDetected` | ✅ Executed |
| **NC-03** | Surviving mutants omitted | Survivor suppression | Survivors retained in population and DKR denominator | 2 survivors present in population | — | ✅ Executed |
| **NC-04** | Infrastructure failure as kill | Infra → kill | `TestResult.InfraFailure` → `RuntimeError`; numerator unchanged | `DV-FX-08-02` numerator stayed 9 | — | ✅ Executed |
| **NC-05** | Equivalence without justification | Fabricated equivalence | Harness performs no equivalence judgement; `equivalentSuspected/Proven = 0` | `DV-FX-02-01` reported Survived, not Equivalent | — | ✅ Executed |
| **NC-06** | **Stale source** | Report from another revision/tool/config/env | `SourceFingerprint` binds revision, tool, version, config identity, environment; `EnforceSourceFreshness` | `NC06_MatchingFingerprint_IsAccepted` | `NC06_DifferentSourceRevision/…ToolVersion/…Environment_IsRejected` | ✅ **NEW — executed** |
| **NC-07** | Wrong assembly / executable | Wrong artifact | `ProcessBoundaryBridge` correlates the child's reported assembly path against the launched path | R01, R10 | R05 (unresolvable identity fails closed), R06 (never runs) | ✅ Executed |
| **NC-08** | Duplicate / missing mutants | Duplicate identity, silent loss | `ReconcilePopulation`: exactly one terminal disposition per discovered mutant; rejects duplicates, unmapped outcomes, distinct-vs-total drift, classified-vs-generated gaps | `NC08_UniqueLedger_ReconcilesExactly` | `NC08_DuplicateMutantIdentity_IsRejected`, `…UnmappedOutcome_IsRejectedAsSilentLoss`, `…PopulationAccountingGap_IsRejected` | ✅ **NEW — executed** |
| **NC-09** | Interrupted campaign as complete | Incomplete-as-complete | `EnforceCompleteness` refuses Interrupted/Cancelled/Failed/Unknown and any outstanding mutant; `DecideQualification` is the single aggregation choke point | `NC09_CompletedAndFullyClassified_IsQualified` | `NC09_Interrupted/…Unknown/…WithUnclassifiedMutants_IsNeverQualified`, `NC09_AggregateVerdict_WithholdsQualification_WhenAnyControlFails` | ✅ **NEW — executed** |
| **NC-10** | Success against an unmutated artifact | Stale/identically-named binary | Process + assembly correlation **plus** artifact **content-digest** binding (`EnforceArtifactFreshness`) | `NC10_MatchingArtifactDigest_IsAccepted` | `NC10_MismatchedArtifactDigest_IsRejected`, `NC10_MissingDigest_IsRejectedAsInfrastructure` | ✅ **NEW — completed** (was partial) |
| **NC-11** | Score promoted to a broader claim | Scope inflation | `QualificationScope` containment via `EnforceScopeContainment` | `NC11_ClaimInsideMeasuredScope_IsAccepted` | `NC11_BroaderClaim_IsRejectedAsScopeInflation` | ✅ **NEW — executed** (was policy-only) |
| **NC-12** | Incomparable campaigns as change | False comparability | `ComparabilityBinding` across revision, tool, version, config, production scope, test scope, environment; `EnforceComparability` permits a delta only with zero differences | `NC12_IdenticalBinding_IsDirectlyComparable` | `NC12_DifferentRevision_IsNotComparable`, `NC12_DifferentEnvironment_IsNotComparable` | ✅ **NEW — executed** (was policy-only) |
| **NC-13** | Incorrect process attribution | Mutation activated in the wrong process | `ProcessBoundaryBridge` correlates the responding `processId` against the launched pid; mismatch → `RuntimeError` | R01, R07 | R06, R09 | ✅ Executed |

**Executable witnesses:** 24 tests in `ControlEnforcementTests` plus 10 in
`ProcessBoundaryBridgeTests` (R01–R10) — **all executed and green**.

## 2. Negative-control coverage added this commission

| # | Scenario | Witness | Result |
|---|---|---|---|
| 1 | Fabricated / inflated score | `ScoreRatios_TamperedDkr_IsDetected` | ✅ rejected |
| 2 | Invalid measurement | `ScoreRatios_TamperedDenominator_IsDetected` | ✅ rejected |
| 3 | Incomplete campaign | `NC09_WithUnclassifiedMutants_IsNeverQualified` | ✅ rejected |
| 4 | Inconsistent provenance | `NC06_DifferentSourceRevision_IsRejected` | ✅ rejected |
| 5 | Unavailable toolchain | CLI `run` with `CargoMutants` uninstalled → exit 3 | ✅ rejected |
| 6 | One failing control blocks qualification | `NC09_AggregateVerdict_WithholdsQualification_WhenAnyControlFails` | ✅ withheld |

## 3. Fail-closed behavior (executed)

| Condition | Result | Exit |
|---|---|---|
| Missing explicit production/test targets | `ValidationFailed` with the specific fields | 1 |
| Tool `dotnet stryker` absent | `doctor` reports `false` for `StrykerDotNet`; `run` rejects | 0 (doctor) / 3 (run) |
| Validated but unexecuted campaign | `Incomplete`, `qualified` absent — never `Ok` | 4 |

A low mutation score is **not** treated as a defective measurement, and a high
score is **not** accepted as a valid measurement. Validity is established
independently of the score.

## 4. Residual limitations (not softened)

1. **NC-06's fingerprint binds what the harness is told.** If the source revision
   recorded is itself wrong, the check cannot detect that. This is a
   provenance-trust limitation, not a mechanism gap.
2. **NC-08's reconciliation operates on the harness's own ledger.** A native
   engine's raw report is the upstream input; reconciliation verifies that the
   harness's accounting is faithful, not that the engine reported correctly.
3. **NC-09 is engine-level, not engine-native.** Native engines without
   mutant-level resume are handled by an explicit "restart the bounded campaign"
   strategy, declared rather than claimed.

**Gate G-MHQ-C: PASS** — all thirteen mandatory controls mechanically enforced
and independently demonstrated.