# Andirit adoption stages (entry and exit criteria)

## Stage 1 - Operational smoke qualification
Entry: harness tool pinned; one bounded component selected; CI workflow call added.
Exit criteria (ALL required):
- `dotnet tool restore` succeeds in a clean hosted runner.
- A genuine Stryker.NET campaign executes and produces a raw `mutation-report.json`.
- The report is preserved as a build artifact with its SHA-256.
- `mh normalize` + `mh reconcile` succeed with ZERO findings against the raw report.
- `mh seal` + `mh verify` close the evidence chain.
- NO score threshold is enabled.

## Stage 2 - Baseline characterization
Entry: Stage 1 exit met on at least two components.
Exit: a recorded baseline (population, DKR, strict effectiveness, unresolved) per
component, with survivors triaged by cause (equivalent-suspect, uncovered,
genuine test gap). No gate.

## Stage 3 - Test effectiveness improvement
Entry: Stage 2 baseline recorded.
Exit: semantic assertions strengthened for each genuine gap; defects corrected;
a re-measured population demonstrating improvement.

## Stage 4 - Regression prevention
Entry: Stage 3 complete; owner approval of each threshold.
Exit: `minStrictEffectiveness` (and any additional gate) enabled with a documented
justification per threshold; a failing gate demonstrated to block CI.

## Stage 5 - Continuous assurance
Entry: Stage 4 stable.
Exit: scheduled and/or change-scoped campaigns running with evidence retention;
dashboards or summaries reviewed on a defined cadence.
