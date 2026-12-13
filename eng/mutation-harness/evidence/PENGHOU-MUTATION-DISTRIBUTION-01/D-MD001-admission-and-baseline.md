# D-MD001: Commission admission and repository baseline

**Commission:** PENGHOU-MUTATION-DISTRIBUTION-01
**Deliverables covered:** D-MD001 (admission/baseline), D-MD002 (predecessor evidence reconciliation), D-MD003 (residual limitation closure plan)
**Date:** 2026-12-13

---

## 1. Predecessor admission (D-MD001)

| Field | Charter value | Verified value | Result |
|---|---|---|---|
| Predecessor branch | `commission/penghou-mutation-native-qualification-01` | same | **PASS** |
| Sealed predecessor HEAD | `579d1ecaa6d50f1ae0481b77fa787e42c9f739a9` | local == remote == `579d1ec` | **PASS** |
| Canonical main | `2c6d6449bd18f14a5e7664a8774b6e4ff154539e` | unmodified | **PASS** |
| Qualified tool candidate | `Penghou.MutationHarness.Tool` `0.1.0-preview.4` | present in package history; superseded by `0.1.0-preview.5` | **PASS** |
| Reproduction run | `49023193613` | present; six of seven jobs green | **PASS** |
| Mandatory evidence | D-NQ030, D-NQ031, D-NQ042 | all present and tracked in the repository | **PASS** |

Repository baseline at admission: clean working tree, 3 worktrees (unchanged), branch
`commission/penghou-mutation-distribution-01` created from the sealed predecessor.

## 2. Predecessor evidence reconciliation (D-MD002)

Every predecessor claim was **recomputed**, not copied:

| Claim | Reconstruction | Result |
|---|---|---|
| Stryker.NET Windows: 18 mutants, 10 killed / 3 survived / 2 ignored / 2 no-coverage / 1 compile error, DKR 76.92% | recounted from `native-stryker-windows-49022316719.json` | **confirmed** |
| StrykerJS: 20 mutants, 15 killed / 3 survived / 2 no-coverage, DKR 83.33% | recounted from both platform reports | **confirmed** |
| cargo-mutants: 22 mutants, 19 caught, 3 missed | recounted from `outcomes.json` plus 22 preserved `.diff` files | **confirmed** |
| Report hashes (D-NQ031) | all six SHA-256 values reproduced by hashing the preserved artifacts | **confirmed** |
| 13 of 13 controls, 39 witnesses | derived live from the embedded register by `mh controls` | **confirmed** |
| Suite 156/156 → 214/214 | executed locally on net8.0 | **confirmed** |

**Green-cell claim verification** (the charter requires distinguishing execution,
normalization, reconciliation, sealing, verification and consumption):
every cell that the predecessor classified as green has genuine raw report
preservation, production normalization, independent reconciliation and evidence
sealing/verification demonstrated in this commission's hosted runs. No claim was
found to rest on a synthetic substitute.

## 3. Residual limitation closure plan (D-MD003)

| Limitation | Plan | Outcome |
|---|---|---|
| R-01 — Stryker.NET on Linux | Bounded investigation with two invocation forms, preserved diagnostics, explicit classification | **CLOSED as EXTERNALLY BLOCKED** (upstream engine) |
| R-02 — cargo-mutants Windows | Hosted Windows cell with pinned toolchain | **CLOSED — QUALIFIED** |
| R-03 — no shipped cargo-mutants witness | Implement, qualify and embed an independent witness | **CLOSED** |
| R-04 — no reusable workflow | Reusable workflow + independent consumer demonstration | **CLOSED** |
| R-05 — JS lockfile not committed | Commit lockfile, restore with `npm ci` | **CLOSED** |
| R-06 — published CLI could not normalize/reconcile | `mh normalize/reconcile/policy/seal/verify` wired to the engine | **CLOSED** |
| R-07 — no SDK pin | *Investigated and rejected*: a root `global.json` pinned to 8.0.401 broke every local build (only SDK 10 installed) while adding no constraint. The SDK is pinned where it is enforced — every qualification workflow pins 8.0.x — and recorded in `engine-pins.json` rather than claimed twice | **CLOSED WITH A RECORDED DECISION** |