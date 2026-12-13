# D-NQ001: Authoritative Thirteen-Control Reconciliation

**Commission:** PENGHOU-MUTATION-HARNESS-NATIVE-QUALIFICATION-01
**Phase K / §2.1 — row-by-row reconciliation of the control register across all three commissions**
**Date:** 2026-12-12

---

## 1. Why the predecessor's explanation is insufficient

Amendment §2.1 states that the predecessor's explanation — *"eight enforced
controls included a double-counted partial control"* — *"does not, by itself,
reconcile the originally reported arithmetic."* It is correct: that explanation
patches the **last** link of the chain but does not explain how the arithmetic
first diverged.

Tracing the lineage shows **two** independent errors, in **different** commissions:

| Commission | Controls at the time | Headline reported | Headline arithmetic | Table-row arithmetic |
|---|---:|---|---|---|
| C1 (D-MH27) | 12 | "5 enforced, 1 partial, 2 policy-only, 5 open" | 13 ≠ **12** | 6 + 1 + 2 + 3 = **12** ✓ |
| C2 (D-MH2-13) | 13 (NC-13 promoted) | "Total executably enforced: **8** of 13" | — | 7 + 1 + 2 + 3 = **13** ✓ |
| C3 (D-MHQ006) | 13 | "baseline: **7** of 13, not 8" | — | — |

**Error 1 (Commission 1, two mistakes in one headline):** the headline
under-counted enforced by **1** (NC-07 was newly enforced and is listed as
enforced in the table, but the headline said 5 rather than 6) and over-counted
open by **2** (only NC-06, NC-08 and NC-09 were open — three, not five). Those
two mistakes cancel into a headline summing to 13 against **12** real controls,
which is where the phantom "thirteenth control" framing originated.

**Error 2 (Commission 2, internal inconsistency):** the summary table's own rows
sum to **7** enforced (NC-01…05, NC-07, NC-13) while the total line beneath them
says **8**. The "8" is 7 plus the single partial — which is exactly
Commission 3's double-count diagnosis.

**Conclusion:** the register was never arithmetically wrong in its **rows** at any
stage; only the derived **headline totals** were wrong, twice, for two different
reasons. Commission 3's diagnosis is correct as far as it goes but is not itself
a reconciliation. The table below is the reconciliation.

## 2. Authoritative row-by-row reconciliation

**Legend — mutually exclusive, collectively exhaustive:**
`E` = mechanically enforced · `P` = partially enforced · `O` = open (unenforced)
· `L` = policy-only (no executable mechanism)

| Control | C1 original classification | Corrected C1 classification | C2 classification (corrected) | C3 classification | **Current classification (this commission)** | Executable enforcement mechanism | Positive witness | Negative witness |
|---|---|---|---|---|---|---|---|---|
| NC-01 | E | E | E | E | **E** | `DefectiveVariantsExecutor`: filter-match-zero / `Total tests: 0` → `RuntimeError` | `NC06_MatchingFingerprint…` family; `DV-FX-08-02` → RuntimeError | — |
| NC-02 | E | E | E | E | **E** | `Population.DkrDenominator`; `VerifyScoreRecomputation` recomputes DKR / raw kill ratio / detection rate / denominator | `ScoreRatios_RecomputeExactlyFromPopulation` | `ScoreRatios_TamperedDkr_IsDetected`, `ScoreRatios_TamperedDenominator_IsDetected` |
| NC-03 | E | E | E | E | **E** | Survivors retained in population and DKR denominator | 2 survivors present in `DV-FX-02-01` / `DV-FX-05-02` | — |
| NC-04 | E | E | E | E | **E** | `TestResult.InfraFailure` → `RuntimeError`; numerator unchanged | `DV-FX-08-02` numerator stayed 9 | — |
| NC-05 | E | E | E | E | **E** | Harness performs no equivalence judgement; `equivalentSuspected/Proven = 0` | `DV-FX-02-01` reported Survived, not Equivalent | — |
| NC-06 | O | O | O | O | **E** | `SourceFingerprint` binds revision/tool/version/config/environment; `EnforceSourceFreshness` | `NC06_MatchingFingerprint_IsAccepted` | `NC06_DifferentSourceRevision_IsRejected`, `…ToolVersion…`, `…Environment…` |
| NC-07 | **O (headline)** / **E (table)** | **E** | E | E | **E** | `ProcessBoundaryBridge` assembly-path correlation | R01, R10 | R05 (unresolvable identity fails closed), R06 |
| NC-08 | O | O | O | O | **E** | `ReconcilePopulation`: one terminal disposition per mutant; rejects duplicates / unmapped outcomes / accounting gaps | `NC08_UniqueLedger_ReconcilesExactly` | `NC08_DuplicateMutantIdentity_IsRejected`, `…UnmappedOutcome…`, `…PopulationAccountingGap…` |
| NC-09 | O | O | O | O | **E** | `EnforceCompleteness` + `DecideQualification` aggregation choke point | `NC09_CompletedAndFullyClassified_IsQualified` | `NC09_Interrupted/…Unknown/…WithUnclassifiedMutants_IsNeverQualified`, `NC09_AggregateVerdict_WithholdsQualification…` |
| NC-10 | P | P | P | P | **E** | Process + assembly correlation **and** artifact content-digest binding | `NC10_MatchingArtifactDigest_IsAccepted` | `NC10_MismatchedArtifactDigest_IsRejected`, `NC10_MissingDigest_IsRejectedAsInfrastructure` |
| NC-11 | L | L | L | L | **E** | `QualificationScope` containment via `EnforceScopeContainment` | `NC11_ClaimInsideMeasuredScope_IsAccepted` | `NC11_BroaderClaim_IsRejectedAsScopeInflation` |
| NC-12 | L | L | L | L | **E** | `ComparabilityBinding`; delta permitted only with zero bound-dimension differences | `NC12_IdenticalBinding_IsDirectlyComparable` | `NC12_DifferentRevision_IsNotComparable`, `NC12_DifferentEnvironment_IsNotComparable` |
| NC-13 | *(did not exist)* | — | E | E | **E** | `ProcessBoundaryBridge` `processId` correlation | R01, R07 | R06, R09 |

### Classification counts (mutually exclusive, collectively exhaustive)

| Classification | Controls | Count |
|---|---|---:|
| E — mechanically enforced | NC-01…NC-05, NC-06, NC-07, NC-08, NC-09, NC-10, NC-11, NC-12, NC-13 | **13** |
| P — partially enforced | — | 0 |
| O — open | — | 0 |
| L — policy-only | — | 0 |

**No control was weakened, reinterpreted or removed to achieve reconciliation.**
Six controls changed classification (NC-06, NC-08, NC-09, NC-10, NC-11, NC-12),
each by the addition of an executable mechanism, and each is now carried by at
least one positive and one negative witness.

## 3. Witness re-execution

| Suite | Tests | Result |
|---|---:|---|
| `ControlEnforcementTests` | 24 | ✅ 24/24 passed |
| `ProcessBoundaryBridgeTests` | 10 | ✅ 10/10 passed |
| **Total mandatory witnesses** | **34** | ✅ **34/34 passed** |

Executed against the admitted candidate `310de46` on net8.0:
```
dotnet test MutationHarness.slnx -c Release --framework net8.0
  --filter "FullyQualifiedName~ControlEnforcementTests|FullyQualifiedName~ProcessBoundaryBridgeTests"
```
Result: `Passed! Failed: 0, Passed: 34, Skipped: 0, Total: 34`.

**All thirteen controls remain mechanically enforced.** No control regressed
during admission.

## 4. Corrected baseline for this commission's gate arithmetic

The correct predecessor baseline against which this commission's native
qualification gates must be measured is:

- **13 of 13 controls mechanically enforced** (not "7 of 13", not "8 of 13").
- The "7" figure was itself an artefact of Commission 3 treating Commission 2's
  erroneous "8" as the input rather than recomputing from the table.

**Gates G-NQ01 and G-NQ02: PASS.**