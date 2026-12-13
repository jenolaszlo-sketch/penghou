# D-MD007: Stryker.NET Linux investigation
# D-MD008: cargo-mutants Windows qualification
# D-MD009: Final native execution matrix

**Deliverables covered:** D-MD007, D-MD008, D-MD009
**Date:** 2026-12-13
**Hosted runs:** `49044669337`, `49046473099`

---

## 1. Stryker.NET on Linux — bounded investigation (D-MD007)

**Budget:** one hosted investigation job per run, two diagnostic invocations,
no dependency upgrades. Recorded before execution and not exceeded.

**Investigation performed** (job "Bounded investigation - Stryker.NET on Linux
(R-01)"):

| Invocation | Result |
|---|---|
| Repository-relative POSIX-separator paths (`src/.../NativeQual.csproj`) | exit 134, stack inside `Stryker.Core.Initialisation.InputFileResolver` |
| Absolute platform-native paths (`$(pwd)/...`) | exit 134, different failure mode, same engine frames |
| Harness involvement in the stack trace | **none** |

**Attribution analysis** against the charter's candidate causes:

| Candidate cause | Finding |
|---|---|
| Native engine defect | **consistent with the evidence** — failure originates inside `InputFileResolver.AnalyzeAllNeededProjects` |
| Runtime incompatibility | not indicated; same runtime on both platforms, and the engine installs identically |
| OS assumptions | consistent (Windows accepts the relative POSIX form, Linux does not) |
| Path handling | ruled out for the harness — absolute native paths change the failure mode rather than fixing it; the harness's own POSIX pass-through defect is separately fixed and pinned by `PathContract` tests |
| Filesystem case sensitivity | not indicated |
| Working-directory configuration | not indicated — both invocations ran from the fixture root |
| Dependency restoration | not indicated — `dotnet tool restore` succeeds and `dotnet tool list` reports 4.2.0 |
| Harness invocation | ruled out |
| Fixture construction | not indicated — the identical fixture qualifies on windows-latest |

**Classification: ENGINE-SIDE FAILURE (environmentally blocked), not a harness
defect.** Affected configuration: Stryker.NET 4.2.0, .NET 8, ubuntu-latest.

**Protection against misrepresentation:** the investigation job is a distinct
job named "Bounded investigation", is documented in the workflow as explicitly
NOT a qualification cell, and the reusable workflow cannot classify this cell
as qualified because it accepts only engines whose qualification cell is
declared in `engine-pins.json`.

## 2. cargo-mutants on Windows (D-MD008) — **CLOSED, QUALIFIED**

Hosted job "Native cargo-mutants (windows-latest)":

| Item | Value |
|---|---|
| Engine | cargo-mutants 25.0.0 (`cargo install --locked --version 25.0.0`) |
| Toolchain | stable minimal (rustup), channel pinned by `rust-toolchain.toml` |
| Runner | windows-latest |
| Population | **22 mutants: 19 caught, 3 missed, 0 timeout, 0 unviable** |
| Missed mutants | `src/lib.rs:31:5` (`format_list` ×2), `src/lib.rs:16:5` (`is_adult`) — the fixture's deliberately unasserted contracts |
| Raw reports preserved | `mutants.out/outcomes.json` + `mutants.out/mutants.json` |
| Outcome hash | `49E3CD5FE5DC4226DDB5C001EF6346A4D004CB6AE073128794228DE199DCD3EB` (Linux) / `dca085002fd08368bf078cf5cf5f35edc18d527dd0091ccea031e6773b6893bf` (Windows) |
| Independent witness | agrees with the production normalization; zero findings |
| Cross-platform equality | Windows and Linux populations are **identical** — the semantic reproducibility contract |
| Evidence sealed and verified | yes, through the shipped tool |

**R-02 is closed.** No additional workstation toolchain was installed.

## 3. Final native execution matrix (D-MD009)

| Engine | Version | windows-latest | ubuntu-latest | Population | DKR | Strict effectiveness |
|---|---|---|---|---|---|---|
| Stryker.NET | 4.2.0 | **QUALIFIED** | **UNSUPPORTED** (engine-side, D-MD007) | 18 (10K/3S/2Ign/2NC/1CE) | 10/13 = 76.92% | 10/15 = 66.67% |
| StrykerJS | 10.1.1 | **QUALIFIED** | **QUALIFIED** | 20 (15K/3S/2NC) | 15/18 = 83.33% | 15/18 = 83.33% |
| cargo-mutants | 25.0.0 | **QUALIFIED** | **QUALIFIED** | 22 (19 caught/3 missed) | 19/22 = 86.36% | 19/22 = 86.36% |

Cell classification vocabulary used: **Qualified** (5), **Unsupported** (1),
and none of Engine failure / Harness failure / Environmentally blocked /
Qualified with restrictions / Not executed.

Machine-readable form: `NativeQualification/fixtures/js/engine-pins.json`
(per-engine supported and restricted platforms).