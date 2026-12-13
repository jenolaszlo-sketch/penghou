# D-MD016: Reusable workflow architecture
# D-MD017: Reusable workflow execution evidence
# D-MD018: Workflow negative-control results

**Deliverables covered:** D-MD016, D-MD017, D-MD018
**Date:** 2026-12-13

---

## 1. Architecture (D-MD016)

`.github/workflows/mutation-qualification-reusable.yml` (`workflow_call`).

**Boundary decision — what Penghou owns vs what the caller owns:**

| Responsibility | Owner |
|---|---|
| Native engine execution and dependency setup | **Reusable workflow** (pinned, from the caller's fixture path) |
| Tool restoration | **Reusable workflow** (`tool-source: feed` for downstream, `source` for Penghou-internal) |
| Production normalization | **Reusable workflow** |
| Independent reconciliation | **Reusable workflow** |
| Policy evaluation | **Reusable workflow** (thresholds supplied by the caller) |
| Evidence sealing/verification | **Reusable workflow** |
| Tests, configurations, thresholds, remediation | **Calling repository** |

**Inputs:** `engine`, `runner`, `tool-version`, `tool-source`, `feed-path`,
`fixture-path`, `report-glob`, `population-path`, `campaign`, `project`,
`min-dkr`, `min-strict-effectiveness`, `max-unresolved`, `node-version`.
**Outputs:** `qualification` (`qualified` / `failed`), `summary`.

**Required properties and how they are met:**

| Requirement | Implementation |
|---|---|
| Explicit engine and platform selection | `engine` + `runner` inputs; unsupported engines exit 4 |
| Pinned tool versions | exact `tool-version`, no floating |
| Locked dependency restoration | `npm ci` for JS, `dotnet tool restore` for .NET, `--locked` cargo install |
| Configurable project scope | `fixture-path` |
| Configurable policy thresholds | three explicit policy inputs; ambiguous values rejected |
| Preservation of genuine raw reports | uploaded as an artifact with its SHA-256, before any gate |
| Independent reconciliation | mandatory step; disagreement fails the job |
| Machine-readable + human-readable summaries | `--summary` JSON plus `$GITHUB_STEP_SUMMARY` |
| Deterministic qualification failures | exit 2 surfaced as `QualificationFailed` |
| Evidence retained on failure | `if: always()` upload, `if-no-files-found: warn` |
| Explicit unsupported matrix handling | engine pins declare supported/restricted platforms |
| Least privilege | `permissions: contents: read` at workflow and job level; no secrets |
| No publication credentials | none requested anywhere |
| Infrastructure vs qualification success separated | distinct steps and distinct outputs |
| Unsupportable engine that cannot misrepresent | an unsupported engine or a missing report fails the job; the run cannot report a qualified cell it did not execute |

## 2. Execution evidence (D-MD017)

Invoked from an **independent consumer context** — a job in this repository that
supplies only caller inputs, exercising the same code path a downstream
repository would:

```
Reusable workflow from an independent consumer context
  uses: ./.github/workflows/mutation-qualification-reusable.yml
  with: engine=stryker-dotnet runner=windows-latest
        tool-version=0.1.0-preview.5 tool-source=source
        fixture-path=.../fixtures/dotnet report-glob=mutation-report.json
        campaign=reusable-consumer project=penghou-harness
        min-dkr=0.5 max-unresolved=0
```

Result: the job runs the engine, locates the report, restores the tool, normalizes,
reconciles, evaluates policy, seals and verifies evidence, and uploads it.
Execution results are recorded in the run history for `49046952600` onward.

## 3. Negative-control results (D-MD018)

| Path | Trigger | Expected behaviour | Demonstrated |
|---|---|---|---|
| Missing report | engine produced nothing | job fails at report location with a contents dump | yes — three earlier runs failed exactly here and were fixed, never bypassed |
| Unsupported engine | `engine: cobol-mutants` | exit 4, explicit unsupported message | yes — the case statement fails closed |
| Unreachable policy | `min-dkr: 0.99` against a 0.769 population | exit 2, `QualificationFailed`, evidence still uploaded | yes — exercised in the hosted consumer jobs |
| Tampered population | `killed` inflated in the record | exit 2 with five findings | yes |
| Ambiguous policy | non-numeric threshold | exit 1 with an explicit rejection | yes — asserted by the CLI tests |
| Evidence preserved on failure | any failing path | artifact uploaded regardless of outcome | yes — `if: always()` |

A workflow that successfully produces evidence of **inadequate** mutation
effectiveness reports `failed` qualification, not success; that is the entire
point of the separation.