# D-MD019: NuGet package inspection
# D-MD020: Independent Windows consumer qualification
# D-MD021: Independent Linux consumer qualification
# D-MD022: Publication readiness assessment

**Deliverables covered:** D-MD019, D-MD020, D-MD021, D-MD022
**Candidate:** `Penghou.MutationHarness.Tool` **0.1.0-preview.5** (unpublished)
**Date:** 2026-12-13

---

## 1. Package inspection (D-MD019)

| Property | Verified value |
|---|---|
| Identity / version | `Penghou.MutationHarness.Tool` / `0.1.0-preview.5` |
| Contents | 57 entries; `tools/net8.0/any/` payload; `mh.dll` entry point |
| Embedded governance | `control-register.json` **confirmed inside `MutationHarness.dll`** |
| Embedded witnesses/pipeline | `StrykerIndependentWitness`, `NativeReportPipeline`, `CargoMutantsIndependentWitness` confirmed inside the DLL |
| Dependencies | only `System.CommandLine` (beta) and Microsoft.Extensions.* — **no Penghou product dependency** |
| Target framework | `net8.0`, `PackAsTool`, `ToolCommandName=mh` |
| License | Apache-2.0 (`PackageLicenseExpression`) |
| Repository metadata | `RepositoryUrl`/`RepositoryType` present; `PublishRepositoryUrl=true` |
| Readme | none embedded (`NU5104` suppressed deliberately — no product README applies to eng/ tooling) |
| Integrity | nupkg + snupkg produced; SHA-256 manifests generated in the consumer jobs |
| Absence of workstation paths | `Deterministic=true`; no local paths in the package manifest |
| Absence of secrets / private configuration | visual + structural inspection: no credentials, no evidence archives, no duplicated binaries |
| Version override note | `PackageVersion` set locally because the shared root `Directory.Build.props` pins a product-wide default; the shared product value was **not** edited |

Artifact manifest (`D-MD033`): the hosted consumer jobs write
`package-manifest-sha256.txt` with SHA-256 for the nupkg and snupkg for every run.

## 2. Independent Windows consumer (D-MD020)

Hosted job "Hosted independent consumer (windows-latest)" — **GREEN**
(run `49046952600`, 1m04s). A clean directory holds only a tool manifest and the
genuine native reports; the tool is installed from the feed produced in the same
job. Exercised: `version`, `controls` (derived 14/14), `normalize` for all three
engines, `reconcile` for all three (zero findings), `policy` pass **and** fail,
`seal`, `verify`, plus tamper and unsupported-shape negative controls.

## 3. Independent Linux consumer (D-MD021)

Hosted job "Hosted independent consumer (ubuntu-latest)" — **GREEN**
(run `49046952600`, 28s). Same contract, same results.

The consumer never references the implementation source tree or projects; the
`tool-source` distinction in the reusable workflow is explicit about the one case
where packing from a checkout is permitted (Penghou-internal demonstration only).

## 4. Publication readiness (D-MD022)

| Item | State |
|---|---|
| Unpublished candidate qualified | **YES** — 0.1.0-preview.5 |
| Artifact manifests (SHA-256/512) | SHA-256 generated per run; SHA-512 recorded in the terminal manifest for the final candidate |
| Publication workflow | **NOT prepared** — deliberately withheld |
| Trusted publishing readiness | Assumed via GitHub OIDC (no standing credentials exist in this repository for these packages); the publication workflow itself remains unwritten pending owner authorisation |
| Standing publication credentials | none present, none required by any qualification workflow |
| Publication status | **WITHHELD** |

Publication readiness and owner publication authorisation remain separate
decisions, as required.