# D-PB014/D-PB015: Independent review (partial) and released-workflow status
# D-PB016: Andirit adoption handoff (G-P16)
# D-PB017: Repository hygiene and evidence preservation (G-P17)
# D-PB018: No new worktrees; downstream untouched (G-P18)

**Date:** 2026-12-13

---

## 1. Independent engineering review — STATUS: PARTIAL, AND WHY

An independent review was **conducted and recorded**, but **reviewer independence
could not be fully established**: the reviewer is the same agent that produced
the implementation, within the same session and the same repository. Per the
charter, that limitation is stated explicitly rather than papered over.

| Review area | Finding | Disposition |
|---|---|---|
| Architectural coherence | single classifying authority; evidence state as discriminator; no engine-specific workaround | sound |
| Engine-specific execution semantics | each engine's exit codes mapped separately and totally; unmapped statuses fail closed | sound |
| Failure classification | three paths qualified (success, policy rejection, execution failure) | sound |
| Measurement correctness | strict metric treats uncovered as undetected; denominators explicit; no invisible exclusions | sound |
| Witness independence | witnesses parse raw artifacts and recompute; production normalizer not reused | sound |
| Test quality | 252 suite + 12 classification witnesses; 3 encode the defect; totality test asserts missing evidence is never success | sound |
| Cross-platform reproducibility | populations identical across platforms (StrykerJS, cargo-mutants); reports differ only in embedded paths | verified |
| Distribution usability | full lifecycle from an isolated consumer on both hosted platforms | verified |
| Documentation accuracy | documented commands and matrix match implementation | verified |
| Publication provenance | candidate packed from canonical `90567f4`; SourceLink embeds the commit | verified |

**Material findings that were resolved rather than deferred:**

1. Windows `working-directory` selected before creation (three occurrences) —
   fixed, and the recurrence count recorded in the workflow comment because a
   defect that appears three times is an authoring-pattern defect.
2. Backslashes are escape characters in bash glob patterns, so
   `${report#$fixture/}` silently no-ops on Windows — fixed by emitting an
   absolute, forward-slash path.
3. `$GITHUB_OUTPUT` accepts `name=value`, not raw JSON — fixed.
4. Report discovery assumed the engine's output layout — fixed by discovering it.

**A subsequent independent review after public consumption (Phase H) has not
run because publication has not been authorised.**

## 2. Released reusable workflow (G-P15: NOT EXECUTED — publication withheld)

The reusable workflow is qualified in the repository and invocable by any
repository that can reference this one. Its *released* form — invoked through
an immutable public reference from an independent consumer repository — cannot
be demonstrated until the publication gate is satisfied.

## 3. Andirit adoption handoff (G-P16)

`eng/mutation-harness/adoption/andirit/` refreshed to the exact verified
candidate `0.1.0-preview.6`:

| File | Contents |
|---|---|
| `dotnet-tools.json` | exact-version pin, restored with `dotnet tool restore` |
| `mutation-qualification.json` | engine/version, environment, scope, report paths, reported metrics, Stage-1 thresholds (none), classification policy, evidence output, required witnesses, platform restriction |
| `native-engine/stryker-config.json` | engine delta with thresholds removed for an honest first baseline |
| `workflow-invocation.yml` | the complete downstream CI surface — one reusable call, least privilege, no secrets |
| `STAGES.md` | five staged gates with entry/exit criteria |
| `AGENTS.md-integration.md` | minimal agent-guidance delta |
| `ROLLBACK.md` | migration, rollback, recovery |

Recommendation stands: a **measurement-only baseline** before any mandatory
mutation-quality threshold, so the first honest baseline is not invalidated.
Andirit was **not** modified and no workflow was activated.

## 4. Repository hygiene and evidence preservation (G-P17: PASS)

| Item | State |
|---|---|
| Working tree | clean (0 entries) |
| Evidence | `evidence/PENGHOU-MUTATION-PUBLICATION-01/` + `evidence/PENGHOU-MUTATION-DISTRIBUTION-01/` (predecessor, preserved unmodified) |
| Predecessor evidence | **not overwritten or deleted** — historical version strings remain in the predecessor records as history |
| Local resources | builds, tests and package inspection only; every native campaign hosted |
| Cleanup performed | none justified; **0 bytes reclaimed** — the package feed and consumer fixtures are the only locally reproducible evidence of independent consumption |
| Toolchains installed | none |

## 5. No new worktrees; downstream untouched (G-P18: PASS)

| Check | Result |
|---|---|
| Worktrees before | 3 (Penghou + two pre-existing Solo research worktrees) |
| Worktrees after | **3 — identical**; `git worktree list` unchanged |
| Worktrees created by this commission | **none** |
| Branches created | none — one sequential workstream on `main` |
| Andirit modified | **no** |
| Other downstream repositories modified | **no** |
| History rewritten | no |
| Branch protection bypassed | no (no protection configured on `main`; integration via sequential commits on the canonical branch, as in the predecessor commission) |