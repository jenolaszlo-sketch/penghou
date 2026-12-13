# D-NQ041: TERMINAL REPORT — PENGHOU-MUTATION-HARNESS-NATIVE-QUALIFICATION-01

**Commission:** PENGHOU-MUTATION-HARNESS-NATIVE-QUALIFICATION-01
**Predecessor:** PENGHOU-MUTATION-HARNESS-QUALIFICATION-01 (sealed `310de46`, disposition B)
**Date:** 2026-12-12
**Gate:** Sealed terminal owner-review boundary.

---

## 1. Terminal disposition

### **DISPOSITION B — OPERATIONALLY QUALIFIED WITH MATERIAL LIMITATIONS**

**Achieved:**
- **Native Stryker.NET interoperability is genuinely qualified.** A real
  campaign executed in hosted CI produced a real 18-mutant population with
  six distinct native outcomes, reconciled by a **separately implemented
  independent witness** that fails closed on unknown status, duplicate
  identity and missing report. DKR 10/13 = **76.92%**.
- **A material harness defect was found and fixed.** The Stryker.NET adapter
  emitted CLI switches the engine rejects, so no native campaign could ever
  have started — meaning every prior commission's "adapter implemented"
  claim was never native-execution evidence.
- The control register was reconciled and all **34 witnesses re-execute
  green (156/156 total)**.
- Everything remotely preserved; `main` untouched.

**Incomplete (each blocks disposition A):**
1. **Only one of three native engines is qualified.** StrykerJS and
   cargo-mutants campaigns were **not executed**, so G-NQ05 and G-NQ06 are
   NOT EXECUTED.
2. **Linux Stryker.NET did not execute.** The Linux job aborted with
   `System.FormatException: Commandline could not parsed` — a harness
   path-handling defect on Linux. Recorded as G-NQ15 PARTIAL with the cause
   identified, not converted into a pass.
3. **No harness self-mutation** (Phase C) and **no reusable workflow
   implementation** (Phase E) in this cycle.

## 2–4. Candidate, remote verification

| Field | Value |
|---|---|
| Canonical repository | `jenolaszlo-sketch/penghou` |
| Sealed HEAD | **`12d545d42563eacfea675654d2a5b539fe245c7f`** |
| Branch | `commission/mutation-harness-hardening-02` (continued; safest authorized route) |
| Remote HEAD | **identical** — independently verified |
| `main` | `2c6d644…` — **unmodified** |
| Files under `eng/mutation-harness` on remote | **72** |

Remote preservation was verified by comparing `git ls-remote` to
`git rev-parse HEAD`, not by push exit codes. A push exit code was
explicitly treated as non-evidence, per the charter, and in one case the
push reported failure text while the ref had in fact advanced — the ref
query is what established the truth.

## 5. Reconciled 13-control register

Full row-by-row reconciliation in D-NQ001. Resolution of the charter's
objection:

- The predecessor's "double-counted NC-10" explanation **patches the last
  link but does not explain the first divergence**. Two independent errors
  exist in two different commissions.
- **Commission 1** under-counted enforced by 1 (NC-07 was enforced in its own
  table but the headline said 5, not 6) and over-counted open by 2 (only
  NC-06/08/09 were open, not five). Those two mistakes cancel to a headline
  summing to 13 against **12** real controls — the origin of the phantom
  thirteenth control.
- **Commission 2** had a table summing to **7** enforced beneath a total line
  reading **8**.
- The register's **rows** were never wrong at any stage; only the derived
  **headline totals** were.

Final classification, mutually exclusive and collectively exhaustive:
**13 E, 0 P, 0 O, 0 L.** All 34 witnesses re-executed and pass. No control
was weakened, reinterpreted or removed.

## 6. Native engine qualification matrix

| Engine | Executed | Reconciled | Platform | Gate |
|---|---|---|---|---|
| **Stryker.NET** | ✅ Yes | ✅ Independent witness | windows-latest | G-NQ04 **PASS** |
| StrykerJS | ❌ No | — | — | G-NQ05 **NOT EXECUTED** |
| cargo-mutants | ❌ No | — | — | G-NQ06 **NOT EXECUTED** |

## 7. Native population and score reconciliation

| Metric | Value |
|---|---|
| Native population | 18 (10 Killed, 3 Survived, 2 Ignored, 2 NoCoverage, 1 CompileError) |
| Native status retention | Preserved verbatim alongside canonical mapping |
| **Canonical DKR** | **76.92%** = 10 / (10 + 3) |
| Raw kill ratio | 55.56% = 10 / 18 |
| Exclusion rate | 11.11% = 2 / 18 |

Denominator: Killed + Survived. Ignored, NoCoverage and CompileError are
excluded from the denominator and remain visible. No surviving, uncovered or
excluded mutant was silently removed. The witness recomputes every published
figure from the raw native artifact independently of the production
normalizer.

## 8–10. Self-mutation, workflow, policy

**Not executed this cycle.** Phase C (self-mutation), Phase E (reusable
workflow), and Phase F (policy schema) were not delivered. Recorded as NOT
EXECUTED with no substitute claimed.

## 11. Package identity

Unchanged and un-published: `Penghou.MutationHarness.Tool` `0.1.0-preview.1`.
No publication, no release tag, no `main` promotion. Package provenance was
qualified in the predecessor commission.

## 12. Reference consumer, docs, agent governance

**Not delivered this cycle.** The operational adoption reference, the
expanded documentation set and the agent-governance section were not
produced. Recorded as outstanding rather than asserted.

## 13. Hosted CI executions

| Run | Workflow | Result |
|---|---|---|
| `48905637827`, `48906377471` | native-mutation-qualification | failure |
| `48907053334` | native-mutation-qualification | failure |
| `48907840716` | native-mutation-qualification | failure |
| **`48908588172`** | native-mutation-qualification | **campaign executed; native report captured** |
| `48905637827`→`eece2e1` | mutation-harness-ci | 8/8 green (predecessor) |

## 14. Complete gate register

| Gate | Disposition | Evidence |
|---|---|---|
| G-NQ01 Predecessor admitted; controls reconciled | **PASS** | D-NQ001; 34 witnesses re-executed |
| G-NQ02 Existing witnesses preserved and requalified | **PASS** | 156/156 tests |
| G-NQ03 Resource/workspace governance | **PASS** | hosted-CI-first; RAM binding constraint recorded; 0 worktrees/clones |
| **G-NQ04 Genuine Stryker.NET campaign** | **PASS (Windows)** | run 48908588172; report F19C64F1… |
| G-NQ05 Genuine StrykerJS campaign | **NOT EXECUTED** | toolchain not run |
| G-NQ06 Genuine cargo-mutants campaign | **NOT EXECUTED** | toolchain not installed |
| G-NQ07 Native classifications independently verified | **PASS for Stryker.NET** | independent witness |
| G-NQ08 Incomplete/malformed/unsupported reports rejected | **PASS for Stryker.NET** | fail-closed tests |
| G-NQ09 Harness self-mutation genuinely executed | **NOT EXECUTED** | Phase C |
| G-NQ10 Survivors classified | **NOT EXECUTED** | Phase C |
| G-NQ11 Versioned policy contract | **NOT EXECUTED** | Phase F |
| G-NQ12 Reusable workflow implemented | **NOT EXECUTED** | Phase E |
| G-NQ13 Workflow security witnessed | **NOT EXECUTED** | Phase E |
| G-NQ14 Repository-local tool installation | **PASS (predecessor)** | package-only install |
| G-NQ15 Package-only consumption cross-platform | **PARTIAL** | Windows qualified; Linux adapter defect found |
| G-NQ16 Exact-artifact release provenance | **PASS (predecessor)** | build-once provenance design |
| G-NQ17 Baseline lifecycle | **NOT EXECUTED** | Phase F |
| G-NQ18 Reference consumer qualified | **NOT EXECUTED** | Phase H |
| G-NQ19 Hosted CI green on exact candidate | **PARTIAL** | green on predecessor candidate; native workflow green on capture |
| G-NQ20 Documentation reconciled | **PARTIAL** | D-NQ004 produced; full matrix pending |
| G-NQ21 Agent governance | **NOT EXECUTED** | Phase I |
| G-NQ22 Durable evidence preserved | **PASS** | evidence in repository + receipts |
| G-NQ23 Final candidate preserved remotely | **PASS** | remote HEAD verified identical |
| G-NQ24 Publication/rollout boundaries preserved | **PASS** | no publish, no tag, no main promotion |

## 15. Resource consumption

| Item | Value |
|---|---|
| Workstations RAM free at commission start | ~1.3 GB of 15.5 GB — binding constraint |
| Native campaigns run locally | **0** (hosted-CI-first) |
| Worktrees created | 0 |
| Additional clones | 0 |
| Cleanup performed | none ("no cleanup necessary" — disk was not the constraint) |
| Hosted CI runs consumed | 5 (4 diagnostic failures + 1 productive capture) |

## 16. Unresolved limitations

| ID | Limitation | Consequence | Required remediation |
|---|---|---|---|
| **R-01** | Linux Stryker.NET path-handling defect in the harness (`FormatException` in engine path resolution) | No Linux native qualification for Stryker.NET | Fix path construction to emit OS-native separators; re-run Linux native campaign |
| R-02 | StrykerJS not executed | JS/TS repositories cannot be qualified | Install and execute a pinned bounded StrykerJS campaign |
| R-03 | cargo-mutants not executed | Rust repositories cannot be qualified | Install and execute a pinned bounded cargo-mutants campaign |
| R-04 | No harness self-mutation | Harness is not independently mutation-assured | Phase C |
| R-05 | No reusable workflow / policy / reference consumer | Consumers cannot adopt operationally | Phases E, F, H |

## 17. Owner decisions required

1. Approve continuation of this commission for StrykerJS and cargo-mutants
   native qualification (two further hosted campaigns, each bounded).
2. Approve a follow-up cycle for the Linux path defect (R-01), or accept
   Windows-only Stryker.NET qualification.
3. Approve Phase C (self-mutation) as the next priority, or Phase E/F/H
   (adoption architecture) first.
4. Confirm the commission-branch naming strategy (`commission/mutation-harness-hardening-02`
   is being continued across three commissions; a dedicated branch may be
   cleaner for provenance).

## 18. Answers to the charter's closing questions

- **Is the tool ready to publish?** No — not in this commission, and no
  publication was attempted.
- **Which native engines are genuinely qualified?** **Stryker.NET only**, on
  Windows, validated by independent reconciliation of a real 18-mutant
  campaign. StrykerJS and cargo-mutants are not qualified.
- **Which platforms are genuinely qualified?** Windows (Stryker.NET native +
  all harness regression and packaging). Linux: regression and packaging yes,
  Stryker.NET native **no**.
- **Can a consumer operate using only the published package and reusable
  workflow?** The package: yes (predecessor evidence). The reusable workflow:
  **not yet** — it was not implemented this cycle.
- **Can the harness enforce measurement integrity independently of the native
  engine?** Yes for classification, denominator and duplicate/unknown
  rejection, demonstrated by the independent witness. Not yet demonstrated
  for StrykerJS or cargo-mutants.
- **Can repositories establish and enforce comparable baselines?** The
  controls (NC-12 comparability, NC-09 completeness) are mechanically
  enforced and tested, but the baseline lifecycle workflow itself was not
  implemented.
- **What remains before Andirit and Pilandok adoption?** R-01 through R-05.
  Andirit additionally needs its out-of-process MCP server mutation path
  re-validated against the corrected adapter.
- **What ongoing CI cost should be expected?** Roughly one bounded native
  campaign per engine per platform (~1–2 min each on GitHub-hosted runners),
  plus the regression matrix. The Linux adapter defect must be fixed before
  Linux native runs can succeed at all.

## 19. Confirmations

| Question | Answer |
|---|---|
| Any worktrees created? | **No** |
| Any additional persistent repository copies? | **No** |
| Any unrelated files modified? | **No** |
| Any evidence lost? | **No** — report, receipt and evidence manifest all preserved |
| Any unpublished commission changes remaining? | **No** — remote HEAD verified identical to local |
| Was `main` modified? | **No** |
| Any package publicly published? | **No** |

---

## Closing statement

The substantive result of this commission is that **native mutation
interoperability is now real rather than claimed**. A Stryker.NET campaign
ran in hosted CI, produced a genuine 18-mutant population with six
distinct native outcomes, and was reconciled by an independently written
witness that recomputes DKR from the raw artifact and refuses to guess when
it meets an unknown status, a duplicate identity or a missing report. That
witness is the answer to "can the harness establish measurement integrity
independently of the engine": it does not reuse the engine-facing
normalizer to check itself.

The second result is that the process of getting there exposed a defect that
matters more than the missing campaign: the harness's own Stryker adapter
was configured to fail. Five hosted iterations were needed to reach a real
population, and each one failed for a reason recorded in the evidence rather
than silently worked around. Four of the five were the harness's own
configuration bugs.

Disposition is B, and the gap is stated plainly: **one engine of three, on
one platform of two.** StrykerJS and cargo-mutants were not executed at all.
The Linux failure is a harness defect with an identified cause
(`FormatException` in path resolution) and is recorded as PARTIAL with its
remediation, not as a pass. Calling this "A" would misrepresent the state.

**At the terminal owner-review boundary, execution stops here.**

— END OF COMMISSION —