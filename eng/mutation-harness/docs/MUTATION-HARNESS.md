# Penghou Mutation Harness — canonical documentation

**Scope:** the harness under `eng/mutation-harness`. It is engineering assurance
tooling, not a product library, and it is deliberately separate from Penghou's
"Mutation" resource-write authorization domain.

---

## 1. Architecture

```
native engine (Stryker.NET | StrykerJS | cargo-mutants)
        │  genuine raw report(s)
        ▼
production normalizer ──► canonical normalized record (.json)
        │                          │
        │                          ▼
        │                 INDEPENDENT witness (separate reader)
        │                          │
        ▼                          ▼
   reconciliation: agreement is evidence, disagreement is a detected defect
        │
        ▼
   policy evaluation (DKR / strict effectiveness / unresolved)
        │
        ▼
   evidence sealing (SHA-256 manifest) + verification
```

**The witness never reuses the production normalizer, classification map or
population aggregation.** Two independent readers of the same artifact agreeing
is evidence; a single reader is not. This is why `CargoMutantsIndependentWitness`
and `StrykerIndependentWitness` are maintained separately from
`MutationResultNormalizer`.

## 2. Installation and local usage

```bash
dotnet tool restore                                    # from a pinned manifest
mh version --json                                      # identity and schema versions
mh doctor --json                                       # environment and toolchain contract
mh controls --json                                     # derived control headline
mh normalize   --input <native-report> [--population <mutants.json>] \
               --campaign <id> --config-hash <hash> [--output <path>]
mh reconcile   --input <normalized.json> --raw <native-report> \
               [--mutants <mutants.json>]
mh policy      --input <normalized.json> [--min-dkr 0.8] \
               [--min-strict-effectiveness 0.7] [--max-unresolved 0] \
               [--summary <path>]
mh seal        --input <normalized.json> --raw <native-report> \
               --campaign <id> --project <id>
mh verify      --manifest <manifest-path>
```

## 3. Native engine setup

| Engine | Version | Install | Reports |
|---|---|---|---|
| Stryker.NET | 4.2.0 | pinned `dotnet-tools.json`, restored with `dotnet tool restore` | `mutation-report.json` |
| StrykerJS | 10.1.1 | pinned `package.json` + committed `package-lock.json`, restored with `npm ci` | `reports/mutation/mutation.json` |
| cargo-mutants | 25.0.0 | `cargo install cargo-mutants --locked --version 25.0.0` | `mutants.out/outcomes.json` + `mutants.out/mutants.json` |

## 4. Supported platforms

| Engine | windows-latest | ubuntu-latest |
|---|---|---|
| Stryker.NET | **qualified** | **unsupported** — engine-side failure, see §9 |
| StrykerJS | **qualified** | **qualified** |
| cargo-mutants | **qualified** | **qualified** |

## 5. Configuration

A downstream repository maintains: its engine configuration, its qualification
policy (`mutation-qualification.json` reference in `adoption/andirit/`), its
scope and its thresholds. The harness owns parsing, reconciliation, witnesses
and evidence.

## 6. Metrics

Every metric is recomputed at evaluation time; a published ratio that cannot be
recomputed is a detected defect (exit 2).

| Metric | Numerator | Denominator | Notes |
|---|---|---|---|
| Canonical DKR | Killed | Killed + Survived | Excluded, uncovered, compile-error and unresolved stay OUTSIDE it, but remain visible |
| Native score | Killed | TotalGenerated | Engine-reported where available |
| **Strict effectiveness** | Killed | Killed + Survived + NoCoverage | **Uncovered mutants are UNDETECTED, never removed** |
| Unresolved | TimedOut + RuntimeError + Unknown | — | Gate-able, never silently dropped |

Zero denominators are reported explicitly rather than producing a zero metric.
cargo-mutants has no coverage concept, so its strict effectiveness equals its DKR
by construction — that is stated, not hidden.

## 7. Independent witnesses

- `StrykerIndependentWitness` — reads the standard mutation-testing report
  schema (`files` → `mutants[]`), used for Stryker.NET and StrykerJS.
- `CargoMutantsIndependentWitness` — reads the cargo-mutants PAIR
  (`outcomes.json` + `mutants.json`).

Both fail closed on: missing or truncated artifacts, unknown native statuses,
duplicate or conflicting identities, missing mutant records, unexpected
additional records, altered classifications, altered reported metrics and
unsupported schemas.

## 8. Qualification policies and reusable CI

`.github/workflows/mutation-qualification-reusable.yml` is consumable by any
downstream repository with `uses:`. It runs the engine, normalizes,
independently reconciles, evaluates the policy, seals and verifies evidence,
uploads the evidence **even when qualification fails**, and requires no
publication credentials.

## 9. Known limitations

1. **Stryker.NET on Linux** fails inside `Stryker.Core.Initialisation.
   InputFileResolver`. Bounded investigation evidence is preserved; the cell is
   classified **unsupported**. Reusable workflows cannot report it as qualified.
2. **No bit-for-bit report reproducibility** is claimed: engines embed
   timestamps, durations and runner paths. The contract is *semantic*
   reproducibility — identical populations and classifications on every
   platform — which is asserted by tests for StrykerJS and cargo-mutants.
3. **No cargo-mutants coverage-aware metric** exists, because the engine has no
   coverage concept. Inventing one would be a false equivalence.

## 10. Failure diagnosis

| Exit | Meaning | Action |
|---|---|---|
| 0 | Success (and, for `policy`, qualification passed) | — |
| 1 | Validation failed (missing/malformed input, ambiguous policy) | fix the invocation |
| 2 | Qualification failed — reconciliation disagreement, unmet policy, or tampered evidence | investigate; do not weaken the witness |
| 3 | Infrastructure failure | environment |
| 4 | Unsupported engine/report | check the supported matrix |
| 130 | Cancelled | operator |

## 11. Version upgrades

Engine upgrades require: a compatibility assessment, report-schema
qualification against a genuine artifact of the new version, and regression
evidence. See `NativeQualification/fixtures/js/engine-pins.json` for the
current pin register.

## 12. Downstream adoption

See `adoption/andirit/` for the reference package and the five-stage model.

## 13. Control register

`Governance/control-register.json` is embedded in the shipped package. The
headline is **derived** from its rows by `mh controls`; a register that does not
reconcile is a failed control in its own right.

## 14. Publication

Canonical NuGet publication entry point: .github/workflows/publish.yml with
family: MutationHarness. This is the same workflow that publishes the Penghou
product package families, reusing the repository existing trusted publisher and
NuGet/login@v1 OIDC exchange - no separate publication path and no long-lived
registry credential exists for the harness.

Selecting family: MutationHarness publishes only the harness; the existing
families are independently selectable and unaffected.

The workflow runs three stages, each a separate job:

1. Qualify - main-only dispatch guard, full harness test suite on .NET 8 and
   .NET 10, derived control headline, net8.0-pinned pack, exact artifact set,
   SHA-256 recording, immutable-version rejection, and isolated package-only
   consumption.
2. Publish - environment nuget, id-token write, OIDC login, hash re-verification
   of the downloaded bytes, package then symbol push, and a registry
   flat-container reconciliation (a push exit code is not publication evidence).
3. Public - install from the public registry with no local source, then prove
   normalize, reconcile, policy, seal and verify from a genuine native report,
   including a tamper negative control that must be rejected with exit 2.

A standalone mutation-harness-publish.yml existed earlier and has been removed:
nuget.org trusted-publisher policies bind to the exact workflow filename and
that field is not editable on an existing policy, so a separate file could not
reuse the repository trusted publisher. See
evidence/PENGHOU-MUTATION-PUBLICATION-01/D-PB020-consolidated-publication.md.
