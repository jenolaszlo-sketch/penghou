# Andirit adoption reference package (PENGHOU-MUTATION-DISTRIBUTION-01, Phase I)

**Status:** reference materials prepared by the Penghou distribution commission.
**Andirit was NOT modified, committed to, or opened against.** Everything here is
a proposal the successor adoption commission can implement directly.

**Andirit state inspected (read-only, this commission):**

| Field | Value |
|---|---|
| Canonical repository | `jenolaszlo-sketch/andirit` |
| Branch at inspection | `commission/canonical-closure-01-01` |
| HEAD at inspection | `90787f694d211620cdd16d88aaac53bb65eedf04` |
| CI SDK | 10.0.x (`actions/setup-dotnet@v4`) |
| Production projects | `src/Andirit`, `.Abstractions`, `.CSharp`, `.LatticeDb`, `.Mcp.Abstractions`, `.Mcp.Server`, `.Mcp.Tools`, `.Refresh`, `.TreeSitter`, `.Verse` |
| Existing mutation assets | `tests/Andirit.Mcp.MutationHarness.Tests/MutationHarnessControls.cs` (out-of-process activation bridge controls), `tests/Andirit.Mcp.ToolsMutation.Tests/`, `src/Andirit.Mcp.Server/stryker-config.json`, `src/Andirit.Mcp.Tools/stryker-config.json`, D-H306 scoped Stryker smoke campaign |
| Existing workflows | `ci.yml`, `benchmarks.yml`, `publish.yml`, `registry-assurance.yml` |

> The predecessor adoption plan (D-NQ042) referenced an older Andirit branch and
> HEAD; those references are superseded by the values above. Andirit has moved.

## What Andirit keeps

The following are Andirit-bespoke and MUST remain: the `ANDIRIT_MCP_*`
env-var activation transport, `StdioServerFixture`, both mutation test suites,
the two repository-local Stryker configurations, and the D-H306 smoke campaign.
The reference package does not replace or wrap any of them.

## Files in this package

| File | Purpose |
|---|---|
| `dotnet-tools.json` | Proposed harness tool pin (exact version, restored with `dotnet tool restore`) |
| `mutation-qualification.json` | Proposed qualification policy: engine, scope, report location, metrics, thresholds, witnesses, evidence output |
| `native-engine/stryker-config.json` | Proposed Stryker.NET delta for the Stage 1 bounded scope |
| `workflow-invocation.yml` | The complete CI surface: one reusable-workflow call |
| `STAGES.md` | The five-stage adoption model with entry/exit criteria |
| `AGENTS.md-integration.md` | Minimal agent-guidance delta |
| `ROLLBACK.md` | Migration and rollback instructions |

## Staged model (summary; full criteria in STAGES.md)

1. **Operational smoke qualification** — prove tool restoration, genuine
   execution, independent reconciliation and evidence production on a bounded
   scope. No score thresholds.
2. **Baseline characterization** — measure representative components; no
   thresholds that would invalidate the first honest baseline.
3. **Test effectiveness improvement** — investigate survivors and uncovered
   mutants, strengthen assertions, fix defects found.
4. **Regression prevention** — introduce justified thresholds.
5. **Continuous assurance** — scheduled/change-scoped campaigns.

## Resource implications

From this commission's hosted measurements (same fixtures, same shapes):

| Signal | Measured value |
|---|---|
| Stryker.NET campaign (18 mutants, bounded fixture) | ~1m20s on windows-latest |
| StrykerJS campaign (20 mutants) | ~45s on windows-latest, ~20s on ubuntu-latest |
| cargo-mutants campaign (22 mutants) | ~1m05s on ubuntu-latest |
| Hosted independent consumer exercise (3 engines, full contract) | ~35s on ubuntu-latest |
| Evidence artifact size (reports + manifests) | ~50–120 KB per campaign |

Andirit's real component scope is substantially larger than the qualification
fixture, so Stage 1 must bound the scope deliberately (see `mutation-qualification.json`)
and measure the actual campaign duration before scheduling anything.

## Local developer commands

```bash
dotnet tool restore                              # restore the pinned harness
mh doctor --json                                 # confirm the toolchain contract
mh normalize --input <native-report.json> --campaign local --config-hash dev
mh reconcile --input <native-report.json>.normalized.json --raw <native-report.json>
mh policy --input <record> --max-unresolved 0    # local policy smoke
```

## Rollback

See `ROLLBACK.md`. Rollback removes the tool pin, the workflow call and the
policy file; nothing else changes, and Andirit's own Stryker evidence remains
untouched.