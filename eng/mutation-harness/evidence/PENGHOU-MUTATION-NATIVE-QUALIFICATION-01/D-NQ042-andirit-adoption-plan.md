# D-NQ042: Andirit Adoption Plan

**Commission:** PENGHOU-MUTATION-NATIVE-QUALIFICATION-01
**Date:** 2026-12-12
**Subject repository:** `jenolaszlo-sketch/andirit` (registered canonical checkout `D:\projects\Andirit`)
**Author repository:** `jenolaszlo-sketch/penghou`, branch `commission/penghou-mutation-native-qualification-01`

> **This document is a plan. It is written from Penghou and it changes nothing in
> Andirit.** Andirit's repository was inspected read-only. Its branch
> (`commission/mcp-operational-adoption-01`, HEAD `34cb6b2c`), its 11 uncommitted
> entries, and its own commission state are left exactly as they were.

---

## 1. What Andirit already has (inspected, not changed)

| Asset | Location | State observed |
|---|---|---|
| Bespoke out-of-process mutant-activation bridge | `tests/Andirit.Mcp.MutationHarness.Tests/MutationHarnessControls.cs` | Qualified against the ordinary Release server build; positive direction proven by a scoped Stryker smoke campaign recorded as **D-H306** |
| Activation transport | `ANDIRIT_MCP_McpServer__Repositories__0__Location` env-var forwarding through `StdioServerFixture` | In use by the bridge tests |
| Tools-level mutation tests | `tests/Andirit.Mcp.ToolsMutation.Tests/` | Present |
| Stryker.NET configuration | `src/Andirit.Mcp.Server/stryker-config.json`, `src/Andirit.Mcp.Tools/stryker-config.json` | vstest runner, progress/json/html reporters, thresholds 80/60/50, coverage-analysis off, mutation-level standard |
| CI | `.github/workflows/ci.yml`, `benchmarks.yml`, `publish.yml`, `registry-assurance.yml` | Four workflows |
| Self-describing agent guidance | `AGENTS.md`, `docs/mcp-operational-guide.md`, `docs/agent-guidance.md` | Includes its own mutation-harness notes |
| Native `.gitignore` coverage of `StrykerOutput/` | repository `.gitignore` | Already present |

**The decisive fact for adoption:** Andirit already owns a *mutation-activation*
mechanism and its own qualification. That mechanism is Andirit-specific: it
activates a mutant inside a child MCP server process and proves the production
artifact does not. Penghou's harness does not replace it and must not be wired
into it as a dependency.

## 2. What Andirit does not have (the actual gap)

1. **No independent reconciliation of a native population.** Andirit's Stryker
   configuration publishes thresholds; nothing in the inspected state
   recomputes the population from the raw report with a parser that does not
   share code with the measurement. A mutated `mutation-report.json` would
   still satisfy a threshold check.
2. **No evidence sealing.** No manifest binds report hashes to a campaign
   identity, so a report cannot later be shown to be the report that ran.
3. **No cross-engine coverage.** Andirit's configuration is Stryker.NET-only.
   Its Tree-sitter work spans ~25 languages; those components have no mutation
   qualification path at all.
4. **No mechanical control register.** The controls are documented in prose in
   `AGENTS.md` (and in commission receipts); nothing derives the headline from
   rows, which is exactly how two Penghou commissions produced wrong headline
   arithmetic.
5. **No repeatable native qualification workflow.** Mutation evidence is a
   scoped smoke campaign (D-H306), not a repeatable hosted cell.

## 3. Adoption boundary — what must remain Andirit's

**Andirit-bespoke components that MUST remain (do not replace, do not wrap):**

| Component | Why it must stay |
|---|---|
| `ANDIRIT_MCP_*` env-var activation transport | It is the production mechanism under test; replacing it would invalidate D-H306 and the isolation evidence |
| `StdioServerFixture` | Same |
| `tests/Andirit.Mcp.MutationHarness.Tests` | Independent negative controls for the bridge |
| `tests/Andirit.Mcp.ToolsMutation.Tests` | Tools-level mutation behaviour specific to Andirit's MCP surface |
| `src/Andirit.Mcp.Server/stryker-config.json` | Encodes Andirit's own mutation policy (thresholds, ignores, coverage analysis) |
| The D-H306 smoke campaign | The only evidence that an activated mutant actually executes across Andirit's process boundary |

## 4. What Penghou's harness would add

| Capability | Penghou artifact | Andirit benefit |
|---|---|---|
| Independent reconciliation of any Stryker-family report | `NativeReportPipeline.Reconcile` + embedded `StrykerIndependentWitness` | Thresholds become falsifiable: a tampered or stale report fails with exit 2 instead of passing |
| Evidence sealing and verification | `mh seal` / `mh verify` with SHA-256 manifests | A published score can be re-verified months later against the exact artifact |
| Cross-engine qualification | `NativeQualification/fixtures/{js,rust,dotnet}` + hosted workflow | Tree-sitter's Rust/JS components become qualifiable without inventing new tooling |
| Mechanical control register | `Governance/control-register.json` + `mh controls` | Headline control arithmetic is computed, not typed |
| Portable path contract | `PathContract` | Windows and Linux produce identical behaviour |
| Schema-strict native parsing | `MutationReportPopulation` | A report without per-mutant records is rejected instead of silently normalized to zero |

## 5. Proposed adoption sequence (each step independently reversible)

**Phase 1 — Measurement integrity only (no engine changes).**
Add the harness as a local tool dependency pinned to the built package
(`Penghou.MutationHarness.Tool`), not as a project reference and not as a source
build. Add one CI step after the existing Stryker step that runs
`mh normalize` + `mh reconcile --raw` against the produced `mutation-report.json`
and requires exit 0. Nothing about how Andirit runs Stryker changes. **If this
step is removed, Andirit returns to exactly its current state.**

**Phase 2 — Evidence retention.**
Add `mh seal` to the same step and upload the manifest plus the report as a
build artifact. This is additive to Andirit's existing artifact practice.

**Phase 3 — Non-.NET qualification (optional, gated on Andirit wanting it).**
Introduce the JS/Rust fixtures under `Andirit`-owned paths for the Tree-sitter
components. This requires an owner decision and is *not* part of the minimal
adoption; the charter's Andirit question is whether adoption is possible without
weakening assurance, and the answer does not require Phase 3.

**Explicitly NOT proposed:**
- Publishing the harness to public NuGet.
- Making Andirit's activation bridge call the harness.
- Moving Andirit's Stryker configuration.
- Editing `AGENTS.md` in the same change as any functional adoption.

## 6. Assurance impact assessment

| Andirit assurance property | Effect of Phase 1–2 | Reasoning |
|---|---|---|
| D-H306 activation evidence | **Unaffected** | The bridge, its tests and the smoke campaign are untouched |
| Isolation controls | **Unaffected** | No process model changes |
| Stryker thresholds | **Strictly stronger** | A threshold pass now also requires the population to reconcile independently |
| Regression speed | **+one tool invocation** | No new engine run; the harness reads an existing report |
| CI matrix | **Unchanged** | Same runners, same OS coverage |
| Supply chain | **+1 pinned local dependency** | Not published; resolved from a pinned feed path |
| Failure semantics | **Explicit** | exit 2 on reconciliation failure, exit 1 validation, exit 4 unsupported — never a silent pass |

## 7. Risks and mitigations

| Risk | Mitigation |
|---|---|
| Andirit's Stryker report shape differs from the fixtures | `DetectEngine` fails closed with exit 4 rather than normalizing an unrecognised shape; the adoption step would fail visibly, not silently |
| The harness's own StrykerJS qualification is newer than its Stryker.NET one | Both cells are recorded with engine versions in the terminal report; the adoption uses Stryker.NET, the more mature cell |
| Penghou `.gitignore`/conventions differ from Andirit's | Phase 1 adds no files beyond the tool manifest and one CI step |
| Local-feed resolution in Andirit CI | Package is pinned by exact version; feed path is Andirit's own choice (artifact or internal feed). Public publication is not required and is not recommended |

## 8. Owner decisions required

1. Approve Phase 1 (measurement integrity only) as a separate, reversible change.
2. Decide whether Phase 3 (non-.NET qualification) is wanted at all.
3. Decide the package distribution route: internal feed, build artifact, or
   neither (run the harness from a pinned tool manifest restored in CI).
4. Confirm that Andirit's `AGENTS.md` duplication of workstation-level rules is
   consolidated in a *separate* change, not bundled with functional adoption.

## 9. Charter answers

- **Can Andirit adopt without weakening its assurance?** Yes — Phase 1–2 are
  strictly additive and leave the activation bridge, its tests and the D-H306
  evidence untouched.
- **Which bespoke Andirit components must remain?** The env-var activation
  transport, `StdioServerFixture`, both mutation test suites, the two
  Stryker configurations, and the D-H306 smoke campaign (§3).
- **Which repository-local governance instructions should be consolidated?**
  Andirit's `AGENTS.md` restates workstation-level lifecycle and governance
  rules that the workstation instruction files already own; it should retain
  only Andirit-specific disciplines (graph freshness, capability boundaries,
  MCP operational rules) and link to the workstation files for the rest.
  Penghou's own `AGENTS.md` has the same duplication and is in scope for the
  same consolidation on its side.
- **Is public NuGet publication recommended?** No. Local/private consumption
  with an exact pinned version satisfies adoption; publication would add
  supply-chain surface with no adoption benefit.
- **Is controlled downstream adoption recommended?** Yes, as Phase 1, reversible,
  and separate from any governance text change.