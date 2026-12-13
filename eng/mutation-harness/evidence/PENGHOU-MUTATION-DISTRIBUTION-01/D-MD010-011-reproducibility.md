# D-MD010: Dependency and lockfile register
# D-MD011: Reproducibility qualification

**Deliverables covered:** D-MD010, D-MD011
**Date:** 2026-12-13

---

## 1. Dependency and lockfile register (D-MD010)

| Component | Pin mechanism | Location | Locked restoration |
|---|---|---|---|
| Stryker.NET | `dotnet-tools.json` (version-controlled) | `NativeQualification/fixtures/dotnet/.config/` | `dotnet tool restore` |
| StrykerJS + vitest | `package.json` + `package-lock.json` (lockfileVersion 3) | `NativeQualification/fixtures/js/` | `npm ci` — **executed end to end** |
| cargo-mutants | `cargo install --locked --version 25.0.0` in the workflow | `.github/workflows/` | yes |
| Rust toolchain | `rust-toolchain.toml` (channel = stable) | `NativeQualification/fixtures/rust/` | rustup honours the file |
| .NET runtime | `actions/setup-dotnet@v4` with `dotnet-version: 8.0.x` | all qualification workflows | yes |
| Node.js | `actions/setup-node@v4` with `node-version: 24` (engine requires ≥22) | StrykerJS cells | yes |
| GitHub Actions | all major actions pinned by major-version tag (`@v4`) | all workflows | yes |
| Harness package | exact version in the consumer manifests (`0.1.0-preview.5`) | `adoption/andirit/dotnet-tools.json`, hosted consumers | yes |
| Companion register | `engine-pins.json` | `NativeQualification/fixtures/js/` | n/a (register) |

**Documented upgrade process** distinguishes the six required categories:

| Change class | Required evidence before adoption |
|---|---|
| Engine version change | Compatibility assessment + report-schema qualification against a genuine artifact of the new version + regression evidence |
| Native report-schema change | Witness qualification against the new schema, including the unsupported-schema negative control |
| Harness implementation change | Full suite + independent witness re-execution |
| Independent witness change | Re-qualification against all preserved genuine artifacts |
| Canonical evidence-schema change | Explicit schema version bump + seal/verify compatibility check |
| Downstream configuration change | Policy validation + a fresh baseline measurement |

## 2. Reproducibility qualification (D-MD011)

**No bit-for-bit report reproducibility is claimed.** Engines embed timestamps,
durations, absolute runner paths and nondeterministic ordering; two genuine
StrykerJS reports from different platforms therefore have different SHA-256
values. The contract that is instead defined and verified is **semantic
reproducibility**:

> The population, every native status, every canonical classification and every
> derived metric are identical across executions and platforms. Only embedded
> environment data may differ.

**Verified:**

| Contract element | Evidence |
|---|---|
| StrykerJS Windows vs Ubuntu | 20 mutants, 15K/3S/2NC, DKR 83.33% — identical; hashes differ only through embedded paths |
| cargo-mutants Windows vs Linux | 22 mutants, 19 caught/3 missed, DKR 86.36% — identical |
| Clean-environment reconstruction | every qualification job checks out only the repository and restores from committed pins; no undocumented workstation state |
| Locked restoration executed | `npm ci` produced byte-stable dependency versions (lockfileVersion 3, resolved 10.1.1/10.1.1/3.2.4) |

**A pin that could not be honoured was removed rather than claimed**: a root
`global.json` pinning SDK 8.0.401 was trialled and removed because this
workstation has only SDK 10.0.401 installed, which broke every build while adding
no real constraint. The SDK is pinned in every qualification workflow, where it is
actually enforced, and recorded above instead of being asserted twice.