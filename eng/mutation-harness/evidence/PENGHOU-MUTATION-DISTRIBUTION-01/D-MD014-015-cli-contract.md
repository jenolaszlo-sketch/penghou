# D-MD014: CLI and configuration contract
# D-MD015: CLI implementation qualification

**Deliverables covered:** D-MD014, D-MD015
**Date:** 2026-12-13

---

## 1. CLI contract (D-MD014)

`Penghou.MutationHarness.Tool` 0.1.0-preview.5, command `mh`, net8.0.

| Command | Purpose | Key inputs | Exit semantics |
|---|---|---|---|
| `version` | harness/schema/contract identity | `--json` | 0 |
| `doctor` | environment and toolchain diagnostics | `--json` | 0 (status may be Incomplete) |
| `controls` | **derived** control register headline + witness coverage | `--json` | 0; 2 if the register does not reconcile |
| `normalize` | native report → canonical record | `--input`, `--campaign`, `--config-hash`, `--output`, `--population` | 0; 1 validation; 3 infrastructure; 4 unsupported |
| `reconcile` | independent re-derivation from the raw artifact | `--input`, `--raw`, `--mutants` | 0; **2 on any disagreement** |
| `policy` | qualification policy evaluation | `--input`, `--min-dkr`, `--min-strict-effectiveness`, `--max-unresolved`, `--summary` | 0 qualified; **2 unmet**; 1 ambiguous |
| `seal` | SHA-256 evidence manifest | `--input`, `--raw`, `--campaign`, `--project` | 0; 1; 3 |
| `verify` | manifest verification against disk | `--manifest` | 0; **2 tampered**; 1 missing |

**Contract properties**

- **Stable, versioned output**: every command accepts `--json` and emits the
  versioned envelope (`schemaVersion` is part of the contract).
- **Deterministic exit codes**: 0 success, 1 validation, 2 qualification failed,
  3 infrastructure, 4 unsupported, 130 cancelled — each exercised by a negative
  control in hosted CI.
- **Discoverable**: `mh [command] --help` on every command.
- **Version reporting**: `mh version` reports harness, contract, adapter, result
  and output schema versions; `mh controls` reports the derived control headline.
- **Engine and report-format discovery**: `DetectEngine` identifies the engine
  from the report itself (framework name for StrykerJS; outcomes/descriptors shape
  for cargo-mutants) and fails closed on an unrecognised shape.
- **Compatibility metadata**: `engine-pins.json` declares every engine version,
  report artifact and supported/restricted platform.
- **Stable evidence schema**: the normalized record carries `schemaVersion`,
  population, scores, denominator, native score and formula, raw-report path and
  SHA-256.
- **Safe handling of bad evidence**: missing (1), malformed (1/3), truncated
  (throws), empty population (throws), unknown status (throws), duplicate identity
  (throws), substituted artifact (2), tampered manifest (2).

**Downstream configuration contract** (reference at
`adoption/andirit/mutation-qualification.json`): a consumer specifies engine and
version, execution environment, project scope, native report locations,
qualification metrics, acceptance thresholds, outcome classification policy,
evidence output location, required independent witnesses and platform
restrictions. `mh policy` rejects unsupported or ambiguous policies rather than
guessing.

**Orchestration decision**: a single `mh qualify` command was **not** added. The
reusable workflow already composes normalize → reconcile → policy → seal →
verify, and `mh policy` composes locally; a second orchestration layer would
duplicate the native-engine orchestration boundary the architecture assigns to
CI. The interface stays small and composable.

## 2. CLI implementation qualification (D-MD015)

Exercised from the packaged tool in clean consumer directories — hosted on
windows-latest AND ubuntu-latest, and locally — against genuine hosted evidence
for all three engines:

| Step | Result |
|---|---|
| Tool install/restoration from a local feed, no source access | PASS |
| `version`, `controls` (derived headline) | PASS |
| `normalize` — Stryker.NET | PASS (18 mutants, DKR 0.769231, strict 0.666667) |
| `normalize` — StrykerJS | PASS (20 mutants, DKR 0.833333) |
| `normalize` — cargo-mutants pair with `--population` | PASS (22 mutants, DKR 0.863636) |
| `reconcile` — all three engines | PASS, zero findings each |
| `policy` — reachable thresholds | PASS (exit 0) |
| `policy` — unreachable threshold | PASS (exit 2 with an explicit finding) |
| `seal` + `verify` | PASS |
| Negative control: tampered population | PASS — exit 2 |
| Negative control: substituted raw artifact | PASS — exit 2, SHA-256 mismatch |
| Negative control: tampered sealed manifest | PASS — exit 2 |
| Negative control: unrecognised report shape | PASS — exit 4 |
| Negative control: missing report | PASS — exit 1 |

Both hosted consumer jobs are green in run `49046952600`.