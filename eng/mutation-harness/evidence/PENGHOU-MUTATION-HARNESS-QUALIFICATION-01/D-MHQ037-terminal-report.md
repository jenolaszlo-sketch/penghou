# D-MHQ037: TERMINAL REPORT — PENGHOU-MUTATION-HARNESS-QUALIFICATION-01

**Commission:** PENGHOU-MUTATION-HARNESS-QUALIFICATION-01
**Predecessor:** MUTATION-HARNESS-HARDENING-02 (disposition B)
**Date:** 2026-12-11
**Gate:** Sealed terminal owner-review boundary.

---

## 1. Overall terminal disposition

### **DISPOSITION B — QUALIFIED WITH MATERIAL LIMITATIONS**

**Achieved:**
- **All 13 mandatory controls mechanically enforced** — the Phase C target — with
  34 executable witnesses (24 control tests + 10 process-boundary tests). The
  predecessor's corrected baseline was 7/13, not 8/13.
- **Package built and proven as a package-only consumer tool on Windows and
  Linux**, from a controlled feed, with no Penghou source tree.
- **Real hosted Windows + Linux qualification** — 8/8 CI jobs green across
  net8.0 and net10.0.
- Canonical placement preserved; every milestone remotely preserved with
  independently verified remote HEAD.

**Incomplete (each blocks disposition A):**
1. **No native mutation campaign was executed** for Stryker.NET, StrykerJS or
   cargo-mutants. The toolchains are absent locally; hosted CI established
   Stryker.NET identity and fail-closed behavior only. The
   defective-variants adapter remains a contract-testing mechanism and is **not**
   presented as native execution.
2. **No harness self-mutation** was executed (Phase F), so no survivor analysis
   exists — recorded as absent, not as "none found".
3. **Linux qualification is hosted-CI evidence only** — direct Linux execution
   on a workstation is not available (WSL absent, confirmed by predecessor).

## 2–4. Candidate, branch and local/remote verification

| Field | Value |
|---|---|
| Canonical repository | `jenolaszlo-sketch/penghou` |
| Sealed HEAD | **`8a0b32f13432f6a254afec18574ba3b444ba482c`** |
| Branch | `commission/mutation-harness-hardening-02` |
| Remote HEAD (verified) | **identical** to local HEAD |
| `main` | `2c6d644…` — **unmodified** |
| Predecessor candidate retained | `00a891a` (ancestor of HEAD) |
| Files under `eng/mutation-harness` on remote | **53** |

Milestones committed, pushed and independently verified:

| Milestone | Commit |
|---|---|
| (predecessor sealed candidate) | `00a891ae65784bf04e488a50f8e8597aa3d96f08` |
| Six mandatory controls enforced | `e66038f4ec79306f7c3ec241e127b99d9e37b440` |
| NuGet tool packaging | `9049a7ab5975af9d9cb01a8dda21665feab56c79` |
| Qualification + reusable + publication workflows | `cc1782b40cd2c0aa9077f46685cfb3a92028664b` |
| Multi-target fix (hosted CI finding) | `3b10743e3e0e78c593e47639bea3e72b87fc8bd1` |
| **Sealed candidate** | `8a0b32f13432f6a254afec18574ba3b444ba482c` |

## 5. Gate outcomes

| Gate | Result |
|---|---|
| G-MHQ-A Resource admission & safe cleanup | **PASS** (no cleanup necessary — binding constraint is RAM 1.1 GB, not disk) |
| G-MHQ-B Predecessor reconciliation & 13-control register | **PASS** (count discrepancy resolved: NC-10 was double-counted; true baseline 7/13) |
| G-MHQ-C All 13 controls mechanically enforced | **PASS** |
| G-MHQ-D Native Stryker.NET qualification | **FAIL — no native campaign executed** |
| G-MHQ-D Native StrykerJS qualification | **FAIL — no native campaign executed** |
| G-MHQ-D Native cargo-mutants qualification | **FAIL — no native campaign executed** |
| G-MHQ-E Measurement integrity & adversarial qualification | **PASS** (population reconciliation, adversarial rejection, score recomputation; recovery partially) |
| G-MHQ-F Harness self-mutation & independent oracle | **FAIL — not executed** |
| G-MHQ-G Windows + Linux hosted qualification, package, reusable workflow | **PASS** |
| G-MHQ-H Package-only install on Windows and Linux | **PASS** |
| G-MHQ-I Reusable workflow + publication readiness | **PASS** (reusable verified structurally; publication prepared and explicitly gated) |
| G-MHQ-J Documentation & governance | **PASS** (README reconciled; capability matrix labels every unqualified capability) |

## 6. Mandatory control enforcement

**13 of 13 mechanically enforced.** Full matrix with positive and negative
witnesses in D-MHQ007. New this commission: NC-06 (source fingerprint),
NC-08 (population reconciliation), NC-09 (completeness gate + single
aggregation choke point), NC-10 artifact **content-digest** binding,
NC-11 (scope containment), NC-12 (comparability binding).

## 7–10. Native engines, scores, survivor analysis

**No native campaign executed for any engine.** No native or normalized
mutation score exists from this commission. The in-process defective-variants
figure (DKR 9/11 = 81.82% on the semantic fixture corpus) remains the
harness's own qualification evidence, **not a product measurement** and not
native-tool evidence. No self-mutation, therefore no survivors to analyse.

## 11. Defects discovered and remediated

| Defect | Discovery | Remediation |
|---|---|---|
| Non-net8.0 targets on test/fixture projects (`NETSDK1005`) | hosted CI | all five solution projects multi-targeted |
| Concurrent AssemblyInfo conflict (`MSB3713`) | hosted CI | same |
| `dotnet new tool-manifest --output` path assumption broke package-only consumer install on **both** platforms | hosted CI | workflow uses the realistic consumer flow |
| System.Text.Json GHSA advisories | inherited (LIM-07) | bumped to 8.0.5 — **closed** |

All four were workflow/project defects; the harness engine itself was unchanged.

## 12–13. Windows and Linux results

Both qualified through hosted CI (8/8 jobs green; runs `48873142360`,
`48873690516`, `48874460808`) plus local Windows verification. Package-only
consumer install proven on both. Full breakdown in D-MHQ020.

## 14. Package identity, version, hashes

`Penghou.MutationHarness.Tool` **0.1.0-preview.1**, `mh`. SHA-256 per build:
local `9B6FE40B…`, CI-Windows `3D9C6D97…`, CI-Ubuntu `C980316F…`. **The three
differ**; the publication workflow pins one exact commit and verifies that
build's bytes by hash, so the distributed package is provably the qualified one.

## 15. Hosted CI run identities

`48873142360` (failure), `48873690516` (failure), **`48874460808` (SUCCESS)** on
`commission/mutation-harness-hardening-02`. Workflow: `Mutation Harness CI`.

## 16. Storage and resource compliance

| Item | Value |
|---|---|
| C: free before/after | 38.1 / 38.1 GB |
| D: free before/after | 89.9 / 89.9 GB |
| Reclaimed | **0 MB** (no cleanup performed — immaterial, and forcing a rebuild under 1.1 GB RAM was the worse risk) |
| Commission footprint in repo | ~0.5 MB (53 source files) |
| Worktrees created | **0** |
| Additional persistent repo copies | **0** |
| Unrelated files modified | **0** |
| Active campaigns interrupted | **0** |

## 17. Remaining limitations

| ID | Limitation | Consequence |
|---|---|---|
| **L-01** | No native mutation campaign executed (Stryker.NET / StrykerJS / cargo-mutants) | Native adapter qualification is **unproven**; adapters must not be advertised as native-qualified |
| **L-02** | No harness self-mutation | Circular-assurance residual; the harness is not yet independently validated outside itself |
| **L-03** | Linux evidence is hosted-CI only | No workstation Linux evidence |
| **L-04** | `System.CommandLine` is prerelease | Tracked for the release revision |
| **L-05** | Reusable workflow not executed against a consumer | Consumer adoption remains untested end-to-end |
| **L-06** | Workstation lifecycle tool not executable in this shell | Registration recorded by explicit manifest |
| **L-07** | CI package digests are build-environment dependent | Publication must pin and hash one specific build |

## 18. Owner actions required for NuGet trusted publication

1. Create a NuGet **trusted publisher** for repository
   `jenolaszlo-sketch/penghou`, workflow
   `.github/workflows/mutation-harness-publish.yml`, environment
   `mutation-harness-release`.
2. Accept the qualification package (or direct the remediation listed below).
3. Authorize a specific canonical release revision commit and the exact package
   version to publish.
4. Resolve `System.CommandLine` to a stable release at the release revision.

## 19. Proposed next commission

**PENGHOU-MUTATION-HARNESS-NATIVE-QUAL-01** — execute bounded native mutation
campaigns for Stryker.NET (in-process and out-of-process), StrykerJS and
cargo-mutants in hosted CI against deterministic fixtures; then harness
self-mutation with independent reconciliation; then resolve the remaining
material limitations before any preview publication.

## 20. Explicit confirmations

| Question | Answer |
|---|---|
| Any worktrees created? | **No** |
| Any additional persistent repository copies? | **No** |
| Any unrelated files modified? | **No** |
| Any evidence lost? | **No** — all receipts, manifests and run identities recorded |
| Any unpublished commission changes remaining? | **No** — remote HEAD verified identical to local HEAD |
| Was `main` modified? | **No** — `2c6d644…` unchanged |
| Any package publicly published? | **No** |

---

## Closing statement

The commission moved the harness from an operationally qualified orchestration
framework to an **executably enforced measurement instrument** and a
**distributable NuGet tool**: 13 of 13 mandatory false-assurance controls are now
mechanically enforced with positive and negative witnesses; the package installs
and runs package-only on both Windows and Linux; and real hosted CI qualified
the exact candidate across both operating systems and both target frameworks.

Two things this commission found rather than assumed. First, the predecessor's
"eight of thirteen controls" was **arithmetically wrong** — NC-10 was counted
both inside the eight and as the single partial; the true baseline was 7. That
correction makes the 13/13 result a real advance rather than a recount. Second,
hosted CI found **three defects the local build could not see** — multi-target
gaps on projects never built for net10.0, and a `dotnet new tool-manifest --output`
assumption that broke package-only consumer installation on *both* platforms.

Disposition is B, not A, and the reason is stated plainly: **no native mutation
engine was actually run.** Hosted CI proved the packaging, the CLI, the controls
and both platforms — it did not execute a native mutation campaign, because the
toolchains are not installed locally and a full campaign requires explicit
campaign authorization. Recording that accurately is worth more than an
attractive label.

**At the terminal owner-review boundary, execution stops here.**

— END OF COMMISSION —