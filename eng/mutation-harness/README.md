# Penghou Mutation Harness (`mh`)

Generic mutation-measurement tooling for the engineering portfolio. Lives under
`eng/` — it is **engineering assurance tooling, not a published product library**
(`IsPackable=false` on every project).

> **Vocabulary note.** Penghou's *product* vocabulary uses "Mutation" for
> resource-write authorization (`Penghou.IO.Abstractions.MutationStartRequest`,
> `IResourceMutationJournal`). This harness is a different concept: deliberate
> source-code mutation used to measure whether a test suite actually detects
> defects. Keeping it under `eng/` preserves that separation.

---

## What it does

The harness independently establishes whether a mutation campaign:

- mutated the intended production code;
- activated the intended mutant;
- executed the intended tests;
- observed the mutation in the correct process or runtime;
- classified outcomes correctly;
- produced populations and scores that reconcile with raw evidence;
- never mistook an infrastructure failure for a behavioural result.

It does **not** merely run mutation tools.

---

## Build and test

```bash
cd eng/mutation-harness
dotnet build MutationHarness.slnx -c Release
dotnet test  MutationHarness.slnx -c Release --no-build
```

Expected: **119/119 harness tests, 25/25 fixture oracle tests.**

Prerequisites: .NET 8 SDK. `System.Text.Json` is pinned at 8.0.5 (closes
GHSA-8g4q-xg66-9fp4 / GHSA-hh2w-p6rv-4g7w). Builds clean under the
repository's `TreatWarningsAsErrors=true`.

---

## Operator workflow (executed examples)

The CLI binary is `MutationHarness.Cli/bin/Release/net8.0/mh.exe`.

### 1. Identity

```bash
mh version --json
```
Reports harness version, measurement-contract identity, adapter set, execution
boundaries, and the mandatory control count (13). Exit `0`.

### 2. Environment diagnostics

```bash
mh doctor --json
```
Reports OS, architecture, and per-adapter toolchain availability. A missing
toolchain is a **warning** (exit `0`, status `Incomplete`) — `doctor` describes
the environment, it does not fail it. Campaigns that need an absent toolchain
are rejected later, not silently degraded.

### 3. Discovery (advisory only)

```bash
mh discover --repository <path> --json
```
Lists production and test project candidates. **Discovery never selects a
target for you** — the campaign file must name both explicitly.

### 4. Write a campaign file

```json
{
  "schemaVersion": "1.0.0",
  "repository": "<absolute path or remote URL>",
  "sourceRevision": "<40-char git SHA>",
  "productionTarget": "src/MyLib/MyLib.csproj",
  "testTarget": "src/MyLib.Tests/MyLib.Tests.csproj",
  "adapter": "DefectiveVariants",
  "toolVersion": "1.0.0",
  "executionBoundary": "in-process",
  "evidenceDestination": "D:/temp/<RUN-ID>/artifacts/evidence",
  "selection": { "mode": "bounded", "maxMutants": 13 }
}
```

`productionTarget` and `testTarget` are **mandatory**. The CLI refuses to guess
between multiple plausible candidates — an ambiguous configuration is rejected
before any expensive work.

### 5. Validate

```bash
mh validate --config campaign.json --json
```

Executed outcomes:

| Input | Status | Exit |
|---|---|---|
| Missing `productionTarget` / `testTarget`, bad SHA, `maxMutants` unset in bounded mode | `ValidationFailed` | **1** |
| Complete, unambiguous configuration | `Ok` | **0** |

### 6. Plan

```bash
mh plan --config campaign.json --json
```
Echoes the resolved budget, selection and evidence destination. Exit `0`.

### 7. Capabilities

```bash
mh capabilities --json
```
Per-adapter and per-boundary qualification state. Distinguishes **implemented**,
**executed** and **qualified** — an adapter is never described as qualified
because it compiles.

---

## Commands

| Command | Purpose |
|---|---|
| `version` | harness, schema and measurement-contract identity |
| `doctor` | environment and toolchain diagnostics |
| `discover` | production/test candidate listing (advisory) |
| `capabilities` | adapter and execution-boundary qualification state |
| `validate` | configuration and target validation |
| `plan` | campaign planning and resource estimation |
| `run` | bounded campaign execution |
| `status` | campaign and checkpoint status |
| `resume` | compatible interrupted-campaign resumption |
| `cancel` | controlled cancellation |
| `normalize` | native result normalization |
| `reconcile` | population and outcome reconciliation |
| `verify` | evidence and measurement integrity verification |
| `report` | human- and machine-readable reporting |

---

## Output and exit-code contract

Every command emits a versioned JSON envelope:

```json
{
  "schemaVersion": "1.0.0",
  "command": "validate",
  "status": "Ok",
  "qualified": true,
  "data": { },
  "errors": [],
  "warnings": []
}
```

`status` values: `Ok`, `Incomplete`, `ValidationFailed`,
`QualificationFailed`, `InfrastructureFailed`, `Unsupported`, `Cancelled`.

| Exit | Meaning |
|---:|---|
| `0` | command completed; where applicable, qualification passed |
| `1` | configuration/target validation rejected |
| `2` | measurement or mandatory-control failure (**not** success) |
| `3` | environment/tooling failure (**not** a behavioural result) |
| `4` | requested capability unsupported or deferred |
| `130` | interrupted by operator |

**Guarantees:**
- A failed qualification is never indistinguishable from success.
- A campaign with **zero executed tests is never reported as qualified**.
- An unsupported adapter fails explicitly — it is never simulated.
- Every published ratio is recomputable from the underlying normalized record.

---

## Qualified execution boundaries

| Boundary | State | Evidence |
|---|---|---|
| In-process source-level defective variants | **Qualified** | Semantic fixture corpus, 13 variants, DKR 9/11 |
| Child-process mutation activation | **Qualified (synthetic fixture)** | `ProcessBoundaryBridge` R01–R10 |
| Native Stryker.NET / cargo-mutants / Stryker-JS execution | **Not executed in this commission** | Adapter implemented; live tool runs outstanding |

**A synthetic fixture result must never be reported as native mutation-tool
execution.**

---

## Architecture

```
MutationHarness/
  Adapters/            IMutationAdapter + Stryker.NET / cargo-mutants / Stryker-JS / DefectiveVariants
  Config/              CampaignConfiguration, ConfigurationManager, budgets
  Governor/            ResourceGovernor (memory/disk/time/concurrency bounds)
  Checkpoint/          CheckpointManager (create/validate/compatibility)
  Normalizer/          CanonicalOutcome, Population, MutationResultNormalizer
  Orchestrator/        MutationCampaignOrchestrator
  ProcessBoundary/     ProcessBoundaryBridge (out-of-process activation)
  Store/               EvidenceStore (SHA-256 manifest, tamper detection)
MutationHarness.Tests/ 119 tests incl. ProcessBoundary R01–R10
MutationHarness.Cli/   `mh` operator CLI (thin over the engine)
Fixtures/              semantic fixture corpus + out-of-process fixture server
governance-validator.ps1   GV-001..GV-013
```

---

## Known limitations

1. **Native tool execution is unqualified.** No live `dotnet stryker`,
   `cargo mutants` or `npx stryker` run has been executed. Adapter code paths are
   implemented and configuration-validated only.
2. **Out-of-process qualification used a synthetic activation fixture.** It proves
   the *bridge*, not the mutation tool.
3. **No CLI `run` execution path is qualified** — `run` validates targets,
   budgets and adapter availability, and refuses to launch. Executing a campaign
   requires an authorized run.
4. **Single platform (Windows).** No Linux/WSL2 execution.
5. **No harness self-mutation campaign** has been executed.
6. **Interruption/resume is engine-qualified** (checkpoint compatibility, no
   duplicate/missing identities, no revision mixing) but has not been exercised
   end-to-end against a live interrupted campaign.

See the commission receipt for the full gate register and limitation
reconciliation.

---

## Governance

The harness enforces the measurement contract
`PENGHOU-MUTATION-CONTRACT-2026-R1` and the thirteen mandatory false-assurance
controls recorded in the commission receipt. Key prohibitions encoded in the
engine, not only documented:

- infrastructure failure is never classified as a kill or as a survival;
- surviving mutants are never silently removed from the denominator;
- no equivalence judgement is fabricated by the harness;
- zero-test execution is a `RuntimeError` (unknown), never a survivor;
- raw tool output is preserved alongside normalized output.