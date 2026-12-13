# D-MHQ006: Authoritative Thirteen-Control Register

**Commission:** PENGHOU-MUTATION-HARNESS-QUALIFICATION-01
**Phase B — predecessor reconciliation and authoritative control classification**
**Date:** 2026-12-11

---

## 1. Resolution of the predecessor's count discrepancy

The predecessor commission reported *"eight of thirteen mandatory controls
enforced"* together with *"NC-06, NC-08 and NC-09 open. NC-10 partially
enforced."* The commission charter flagged that these figures account for only
twelve of thirteen controls and required resolution from the authoritative
definitions.

**Resolution — NC-10 was double-counted.** The predecessor register (D-MH2-13)
enumerates all thirteen identities and its category counts sum to thirteen
exactly:

| Category | Controls | Count |
|---|---|---:|
| Fully executably enforced | NC-01, NC-02, NC-03, NC-04, NC-05, NC-07, NC-13 | 7 |
| Partially enforced | NC-10 | 1 |
| Open (unenforced) | NC-06, NC-08, NC-09 | 3 |
| Policy-only (not executable) | NC-11, NC-12 | 2 |
| **Total** | | **13** |

The headline *"8 of 13"* is derived as 7 fully enforced **plus** the partial
NC-10 — but NC-10 is simultaneously reported as "partially enforced". So the
"8" and the "1 partial" describe the same control twice. **There is no missing
thirteenth classification**; the arithmetic on the register's own table is
sound and only the derived headline was wrong.

**Authoritative predecessor baseline: 7 of 13 controls mechanically enforced,
not 8.** This commission's later results are stated against that corrected
baseline.

## 2. Independent verification of predecessor enforcement claims

Each claim was checked against source and executable evidence rather than
narrative:

| Control | Claimed | Verified by | Source claim |
|---|---|---|---|
| NC-01 zero-test execution | Enforced | `DefectiveVariantsExecutor` filter-match-zero / `Total tests: 0` guard | ✅ Confirmed in source |
| NC-02 denominator | Enforced | `Population.DkrDenominator = Killed + Survived`; ratios recomputed in tests | ✅ Confirmed |
| NC-03 survivor suppression | Enforced | Survivors retained in population + denominator | ✅ Confirmed |
| NC-04 infra-as-kill | Enforced | `TestResult.InfraFailure` → `RuntimeError` | ✅ Confirmed |
| NC-05 fabricated equivalence | Enforced | Harness performs no equivalence judgement | ✅ Confirmed |
| NC-06 stale source | **Open** | No source-fingerprint binding existed | ✅ Confirmed open |
| NC-07 wrong assembly | Enforced | `ProcessBoundaryBridge` assembly-path correlation (R01, R10) | ✅ Confirmed |
| NC-08 duplicate mutants | **Open** | No dedup / reconciliation existed | ✅ Confirmed open |
| NC-09 interrupted-as-complete | **Open** | Checkpoint engine exists; no completeness gate | ✅ Confirmed open |
| NC-10 unmutated success | **Partial** | Process+assembly correlation; no artifact content-digest binding | ✅ Confirmed partial |
| NC-11 scope inflation | Policy-only | No executable scope containment | ✅ Confirmed policy-only |
| NC-12 comparability | Policy-only | No executable comparability gate | ✅ Confirmed policy-only |
| NC-13 process attribution | Enforced | `processId` correlation in the bridge (R01, R07) | ✅ Confirmed |

**A source-code inspection alone cannot establish behavioral enforcement** — so
for every control classed "enforced" above, the classification rests on an
executed witness in the suite, not on the presence of code.

## 3. Predecessor claims re-verified independently

| Predecessor claim | Verification method | Result |
|---|---|---|
| Canonical placement `eng/mutation-harness/` | `git ls-tree` on remote branch | ✅ Confirmed (53 files at commit `00a891a`) |
| Clean build, zero warnings | Local rebuild of the admitted candidate | ✅ Confirmed |
| 119/119 + 25/25 regression | Re-executed the admitted candidate locally | ✅ Confirmed exactly |
| 14 CLI commands | `MutationHarness.Cli` source | ✅ Confirmed |
| Real toolchain probing | `HasMutationTool` probes the adapter's own entry point | ✅ Confirmed (and it correctly reports `dotnet stryker` as absent) |
| Remote HEAD == local HEAD at sealed candidate | `git ls-remote` vs `git rev-parse` | ✅ Confirmed (`00a891a`) |
| `main` unmodified | `git rev-parse origin/main` vs pre-commission value | ✅ Confirmed (`2c6d644`) |

## 4. Classification status before this commission's remediation

| State | Controls | Count |
|---|---|---:|
| Implemented + executed + verified | NC-01, 02, 03, 04, 05, 07, 13 | 7 |
| Partial | NC-10 | 1 |
| Open | NC-06, 08, 09 | 3 |
| Policy-only | NC-11, 12 | 2 |

**Gate G-MHQ-B: PASS** — the predecessor reconciliation is complete and all
thirteen controls carry an authoritative classification, with the count
discrepancy resolved without inventing any classification.