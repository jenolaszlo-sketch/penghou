# D-PB003: RL-02 implementation correction and regression witnesses (G-P03)
# D-PB004: Reusable workflow successful path (G-P04)
# D-PB005: Failure classification independently qualified (G-P05)

**Date:** 2026-12-13

---

## 1. Implementation correction (G-P03)

The smallest coherent architectural change, not an engine-specific workaround:

| # | Correction | Mechanism |
|---|---|---|
| 1 | Engine invocation is **explicit** | `engine-arguments` input is mandatory; a call without it fails with exit 4 immediately. Auto-discovery is not used, because a nonexistent target and a broken threshold are different outcomes |
| 2 | Exit status is **observed and recorded** | the engine step writes `engine_exit_status` to the job outputs and never decides success itself |
| 3 | One **classifying authority** | "Classify the execution outcome" is the only step that decides *why* the run reached its state; it writes a machine-readable `execution-manifest.json` into the evidence directory and every later stage reads that manifest |
| 4 | **Evidence state is the discriminator** | a non-zero exit can never be reinterpreted as a policy rejection when nothing was produced |
| 5 | Total, engine-specific mapping | `EngineOutcome` maps every `(engine, exit status, evidence state)` triple to exactly one canonical outcome; unmapped exit statuses fail closed as execution failures |

## 2. Regression witnesses

`MutationHarness/NativeQualification/EngineOutcome.cs` +
`MutationHarness.Tests/NativeQualification/EngineOutcomeTests.cs` — **12 cases**.

**Failing before remediation.** The pre-remediation behaviour is
"tolerate 0/1/2 for every engine". The three defect tests fail against it:

| Test | Assertion that fails under the old logic |
|---|---|
| `DEFECT_EngineExit1WithNoProject_IsExecutionFailureNotPolicyRejection` | old logic returns `tolerated-outcome` for exit 1 with no report |
| `DEFECT_EngineExit1WithEmptyReport_IsEvidenceInvalid` | old logic returns `tolerated-outcome` |
| `DEFECT_UndocumentedExitStatus_FailsClosed` | old logic returns `tolerated-outcome` for 134 |

**Passing after remediation.** All 12 pass:

| Group | Cases |
|---|---|
| Defect regression | 3 |
| Corrected states (success, policy rejection, crash, missing) | 5 |
| Engine-specific semantics (cargo exit 2, StrykerJS 1, unsupported) | 3 |
| Totality (every engine × evidence state × status classifies; missing evidence is never success or policy) | 1 |

Additionally, the failing-before evidence is corroborated by the preserved
predecessor hosted runs, and the passing-after evidence by run
`49170098586` / `49170728399` (see §4).

## 3. Successful execution path (G-P04: PASS)

Invoked from an **independent consumer context** — a job supplying only caller
inputs, exercising the same code path a downstream repository would:

```
Reusable workflow from an independent consumer context
  engine: stryker-dotnet   runner: windows-latest
  tool-source: source      tool-version: 0.1.0-preview.5
  min-dkr: 0.5            max-unresolved: 0
```

**All fifteen steps green** (run `49170098586`, job `151254937673`):

```
1 Set up job ✓            9 Restore the harness tool ✓
2 Run actions/checkout ✓  10 Normalize the native report ✓
3 Setup runtime ✓         11 Reconcile against the independent witness ✓
6 Build the fixture ✓     12 Evaluate the qualification policy ✓
7 Execute the native engine ✓  13 Seal and verify evidence ✓
8 Classify the execution outcome ✓  14 Upload evidence ✓
                                           15 Human-readable summary ✓
```

The policy report from that run, from the packaged tool:

```json
"population": { "total": 18, "killed": 10, "survived": 3,
                "noCoverage": 2, "excluded": 2, "compileError": 1,
                "timedOut": 0, "runtimeError": 0, "unknown": 0 },
"metrics":    { "dkr": 0.769231, "dkrDenominator": 13,
                "strictEffectiveness": 0.666667, "strictDenominator": 15,
                "unresolved": 0 },
"qualified": true, "failures": []
```

## 4. Failure classification (G-P05: PASS)

Three independent classifications, each in the same consumer context:

| Path | Invocation | Result | Classification |
|---|---|---|---|
| Policy rejection | `min-dkr: 0.99` vs a genuine 0.769231 | job **failed**, exit 2, `[QualificationFailed] policy` — "DKR 0.769231 is below the required minimum 0.990000"; evidence sealed and uploaded despite the failure | genuine qualification failure |
| Execution failure | `engine-arguments: ''` | job **failed** at the engine step; `engine-arguments is required …` — never reaching policy | execution failure |
| Successful qualification | §3 | job **success** | execution success + policy pass |

**The RL-02 property is now demonstrated**: exit 1 with no report is
*not* a policy result, and a policy result is *not* success.