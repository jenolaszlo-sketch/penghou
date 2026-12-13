# D-MD023: Downstream configuration reference
# D-MD024: Andirit adoption implementation plan
# D-MD025: Agent governance consolidation

**Deliverables covered:** D-MD023, D-MD024, D-MD025
**Date:** 2026-12-13

---

## 1. Downstream configuration reference (D-MD023)

Reference package at `eng/mutation-harness/adoption/andirit/`:

| File | Contents |
|---|---|
| `dotnet-tools.json` | exact-version harness pin (restore with `dotnet tool restore`) |
| `mutation-qualification.json` | engine/version, environment, scope, report paths, metrics reported, thresholds (Stage 1: none), classification policy, evidence output, required witnesses, platform restriction |
| `native-engine/stryker-config.json` | engine configuration delta with thresholds removed for an honest first baseline |
| `workflow-invocation.yml` | the complete downstream CI surface — one reusable-workflow call, least privilege, no secrets |
| `STAGES.md` | five-stage model with entry/exit criteria |
| `AGENTS.md-integration.md` | minimal agent-guidance delta |
| `ROLLBACK.md` | migration, rollback and recovery |

What a downstream repository must maintain: its tests, its engine configuration,
its scope, its thresholds, its remediation decisions and its artifact retention
preference. Everything else — pins inside its own manifest, parsing,
normalization, reconciliation, witnesses, evidence sealing/verification — is
owned by the shared infrastructure.

Responsibilities eliminated from downstream repositories: implementing mutation
parsing, classification, population reconciliation, independent witnesses,
evidence manifests, control registers and qualification policy evaluation.

## 2. Andirit adoption implementation plan (D-MD024)

Andirit was inspected **read-only**; it was not modified, committed to, or opened
against.

| Field | Inspected value (this commission) |
|---|---|
| Repository | `jenolaszlo-sketch/andirit` |
| Branch | `commission/canonical-closure-01-01` |
| HEAD | `90787f694d211620cdd16d88aaac53bb65eedf04` |
| CI SDK | 10.0.x |
| Production projects | 12 under `src/` |
| Existing mutation assets | `MutationHarnessControls.cs`, `Andirit.Mcp.ToolsMutation.Tests`, two `stryker-config.json` files, D-H306 smoke campaign |

> The predecessor plan (D-NQ042) referenced an older branch and HEAD. Those
> values are superseded by the table above; the charter's requirement not to
> assume historical state is exactly why the re-inspection was performed.

**Andirit-bespoke components that must remain:** the `ANDIRIT_MCP_*` env-var
activation transport, `StdioServerFixture`, both mutation test suites, the two
repository Stryker configurations, and the D-H306 smoke campaign.

**Staged model:** 1 operational smoke (bounded scope, no thresholds) → 2 baseline
characterization → 3 test-effectiveness improvement → 4 regression prevention
with owner-approved thresholds → 5 continuous assurance (scheduled/change-scoped).

**Resource implications** (measured on this commission's hosted fixtures; Andirit's
real scope is larger and must be measured in Stage 1 before scheduling): Stryker.NET
campaign ≈ 1m10s on windows-latest for an 18-mutant fixture; cargo-mutants ≈ 3m00s
on windows-latest and ≈ 1m00s on ubuntu-latest for a 22-mutant fixture; evidence
artifacts ≈ 50–120 KB per campaign.

**Andirit is ready to begin bounded operational adoption** subject to the owner
authorising Stage 1.

## 3. Agent governance consolidation (D-MD025)

Penghou's repository `AGENTS.md` was reviewed. **No mutation-harness instruction
was removed.** The reasoning, per the charter's instruction not to remove
substantive assurance requirements to shorten documentation:

- The existing instructions concern **product-domain** rules (shared contracts,
  provider boundaries, resource-mutation authorization, model/HTTP transport
  contracts). They are substantive product governance, not duplicated harness
  instructions.
- The harness's own instructions live in
  `eng/mutation-harness/docs/MUTATION-HARNESS.md` and are referenced, not copied,
  so no duplication exists to consolidate.
- The Andirit `AGENTS.md` consolidation is a *downstream* change and is specified
  as a delta in `AGENTS.md-integration.md`; it must not be executed against
  Andirit by this commission.

Rule taxonomy recorded for the successor:

| Class | Examples |
|---|---|
| Mechanically enforced | control register reconciliation, fail-closed parsing, independent reconciliation, evidence verification, exit-code semantics |
| Enforced by CI | native matrix cells, hosted consumer qualification, workflow gates, locked dependency restoration |
| Developer/agent judgement | remediation prioritisation, threshold selection (owner-approved), equivalence triage |
| Owner approval | thresholds, publication, downstream adoption, engine upgrades |