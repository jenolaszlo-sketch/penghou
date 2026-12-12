# D-NQ031: SEALED EVIDENCE MANIFEST — PENGHOU-MUTATION-NATIVE-QUALIFICATION-01

**Commission:** PENGHOU-MUTATION-NATIVE-QUALIFICATION-01
**Sealed HEAD:** `b6cd8f2cc197d9824fa6057710dc4aa3a005d965`
**Branch:** `commission/penghou-mutation-native-qualification-01`
**Productive hosted run:** `49022316719`
**Reproduction run at the sealed commit:** `49023193613` — identical job profile
(six of seven jobs green; only Stryker.NET on ubuntu-latest failed, the upstream
engine defect recorded as R-01). The qualification cells are therefore
reproducible at the sealed HEAD, not a one-off.
**Date:** 2026-12-12

Hashes are SHA-256, uppercase hex, matching `mh` output and
`Get-FileHash`. Every population quoted in D-NQ030 was recomputed from these
artifacts during this commission.

---

## 1. Native reports preserved in the repository

| Artifact | Engine | Host | SHA-256 | Size |
|---|---|---|---|---:|
| `native-stryker-report.json` | Stryker.NET 4.2.0 | windows-latest | `F19C64F150D889C55D98A8155467D34E73131845D1081BBB8E0C74388D865736` | 11.8 KB |
| `native-stryker-windows-49022316719.json` | Stryker.NET 4.2.0 | windows-latest (hosted) | `F19C64F150D889C55D98A8155467D34E73131845D1081BBB8E0C74388D865736` | 11.8 KB |
| `native-strykerjs-report.json` | StrykerJS 10.1.1 | local Windows | `C1CCC2285B3DC93DAD83D7F1AFBB8D0B9C47C8DEACDFB431A6499A7A7AF7360A` | 12.8 KB |
| `native-strykerjs-windows-49022316719.json` | StrykerJS 10.1.1 | windows-latest (hosted) | `68A437EABE848E3044002F5FE813A2B461E3CB046515336F9AA8F8AAAA4D8481` | 12.9 KB |
| `native-strykerjs-ubuntu-49022316719.json` | StrykerJS 10.1.1 | ubuntu-latest (hosted) | `64D62BB26BFA4D8356D2224F71E269C86749BAE051E820FCE2EAF3AD52FEE1C6` | 12.8 KB |
| `native-cargo-mutants-49022316719.json` | cargo-mutants 25.0.0 | ubuntu-latest (hosted) | `49E3CD5FE5DC4226DDB5C001EF6346A4D004CB6AE073128794228DE199DCD3EB` | 11.4 KB |

`native-stryker-report.json` and `native-stryker-windows-49022316719.json` are
byte-identical (the fixture is deterministic). Both are retained deliberately:
one is the predecessor-preserved artifact, the other is this commission's hosted
capture, and their equality is itself the reproducibility evidence.

## 2. Populations recomputed from those artifacts

| Engine | Host | Total | Killed | Survived | Excluded | NoCoverage | CompileError | Caught/Missed (cargo) | DKR |
|---|---|---:|---:|---:|---:|---:|---:|---|---:|
| Stryker.NET 4.2.0 | windows-latest | 18 | 10 | 3 | 2 | 2 | 1 | — | 10/13 = 76.92% |
| StrykerJS 10.1.1 | windows-latest | 20 | 15 | 3 | 0 | 2 | 0 | — | 15/18 = 83.33% |
| StrykerJS 10.1.1 | ubuntu-latest | 20 | 15 | 3 | 0 | 2 | 0 | — | 15/18 = 83.33% |
| cargo-mutants 25.0.0 | ubuntu-latest | 22 | — | — | — | — | — | 19 / 3 | 19/22 = 86.36% |

cargo-mutants' three survivors, from its own `missed.txt`:
`src/lib.rs:31:5` (`format_list` × 2) and `src/lib.rs:16:5` (`is_adult`) — the
fixture's deliberately unasserted contracts. Corroborated by 22 preserved `.diff`
files in the same artifact.

## 3. Independent reconciliation

| Artifact | Reconciled | Witness totals | Findings |
|---|---|---|---|
| Stryker.NET (both hosted and local consumer) | **yes** | total 18, killed 10, survived 3, denominator 13 | none |
| StrykerJS (local consumer) | **yes** | total 20, killed 15, survived 3, denominator 18 | none |
| StrykerJS hosted ×2 | population recounted from raw | total 20, killed 15, survived 3 | none |

The witness (`StrykerIndependentWitness`) is embedded in the shipped package and
does not reuse the production normalizer; `mh reconcile` re-derives from the raw
artifact, recomputes every published ratio, and checks the recorded SHA-256.

## 4. Package identity

| Field | Value |
|---|---|
| Package | `Penghou.MutationHarness.Tool` |
| Version | `0.1.0-preview.4` |
| Target | net8.0, PackAsTool, ToolCommandName `mh` |
| Built from | this tree, `MutationHarness.Cli` |
| Embedded governance | `control-register.json` (confirmed inside `MutationHarness.dll`) |
| Embeds pipeline/witness | confirmed inside `MutationHarness.dll` |
| Published publicly | **no** |

## 5. Hosted job results (run 49022316719)

| Job | Result |
|---|---|
| Verify native toolchains (windows-latest / ubuntu-latest) | green / green |
| Native Stryker.NET (windows-latest) | **green** |
| Native Stryker.NET (ubuntu-latest) | failed — upstream engine defect (R-01) |
| Native StrykerJS (windows-latest) | **green** |
| Native StrykerJS (ubuntu-latest) | **green** |
| Native cargo-mutants (linux) | **green** |
| Independent package consumer (no Penghou source) | **green** — normalize, reconcile (0 findings), seal, verify, tamper negative control exit 2 |

## 6. Suite state at seal

| Suite | Framework | Result |
|---|---|---:|
| `MutationHarness.Tests` | net8.0 | 214 / 214 |
| `MutationHarness.Tests` | net10.0 | 214 / 214 |
| `MutationQualificationFixture.Tests` | net8.0 / net10.0 | 25 / 25 |
| Control register headline | — | `13 of 13 controls mechanically enforced (0 partial, 0 open, 0 policy-only)`, 39 registered witnesses |

## 7. Commission evidence files

| File | Purpose |
|---|---|
| `D-NQ030-terminal-report.md` | Terminal disposition B, gate register, residual limitations |
| `D-NQ031-evidence-manifest.md` | This manifest |
| `D-NQ042-andirit-adoption-plan.md` | Andirit adoption plan; Andirit repository untouched |

## 8. Integrity statement

No native population was manufactured, mocked or carried over without
recomputation. Every number in D-NQ030 is either recomputed from a preserved
artifact listed in §1 or quoted from an engine's own report. No control was
weakened, reinterpreted or removed. `main` was not modified. No worktree, clone,
or separate evidence repository was created. No package was published.

— END OF MANIFEST —