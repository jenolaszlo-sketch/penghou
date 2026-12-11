# D-MHQ004: Workstation Resource Admission and Safe Cleanup Register

**Commission:** PENGHOU-MUTATION-HARNESS-QUALIFICATION-01
**Phase A — resource admission, bounded cleanup inventory and execution**
**Date:** 2026-12-11

---

## 1. Measured resource admission

| Resource | Measured | Assessment |
|---|---|---|
| C: free space | **38.1 GB** of 300 GB | Adequate |
| D: free space | **89.9 GB** of 631.7 GB | Adequate |
| Free physical RAM | **1.1 GB** of 15.5 GB | **BINDING CONSTRAINT** |
| Active `dotnet`/`node`/`cargo` processes | **25** | Multiple active campaigns present |
| Estimated local peak need | small (build + 2 test frameworks) | Feasible locally |
| Mutation harness build+test artifacts | **19.4 MB** across 415 files | Small |
| Other Penghou product `bin`/`obj` | 52.8 MB | **Not commission-owned — untouched** |

**Conclusion:** disk is not the limiting factor. **RAM is.** A builds-and-tests
sized local workload fits; a native mutation campaign does not. Per owner
decision 7, expensive qualification work is routed to hosted GitHub Actions
rather than installing additional local toolchains or competing for the 1.1 GB
of free RAM.

### Active-campaign protection
No LatticeDBSharp, GremlinSharp, Andirit, Pilandok or other commission process
was inspected, signalled, or interrupted. The 25 observed `dotnet` processes
were counted only, never targeted.

### Toolkit resource admission
The workstation lifecycle tool (`WorkspaceLifecycle.ps1`) could **not** be
invoked in this shell: it requires `pwsh` (not installed) and .NET
`[SHA256]::HashData(...)` (unavailable in Windows PowerShell 5.1). This is an
**environmental constraint, recorded rather than worked around**. Resource
admission was performed by direct measurement instead, with an explicit
manifest and budget recorded at
`D:\temp\MUTATION-HARNESS-HARDENING-02\manifest.json`
(budget: 512 MB C:, 2 GB D:, 8 processes, 600 s, 2 workers).

## 2. Bounded cleanup inventory

Scope was restricted to: the harness's own build output and clearly attributable
predecessor artifacts. **No workstation-wide scan was performed.**

| Candidate | Classification | Size |
|---|---|---|
| `eng/mutation-harness/**/bin`, `**/obj` | SAFE-REGENERABLE | 19.4 MB |
| Local NuGet feed `C:\Windows\Temp\opencode\mhq-feed` | SAFE-REGENERABLE | ~2.8 MB |
| Consumer verification directory `C:\Windows\Temp\opencode\mhq-consumer` | SAFE-REGENERABLE | small |
| `mutation-harness/TestResults/**` (`.trx`, `coverage.cobertura.xml`) | SAFE-REGENERABLE (hash recorded in evidence) | 2.5 MB |
| Penghou product `bin`/`obj` (52.8 MB) | **SOURCE-PROTECTED (unrelated)** | retained |
| Everything not positively identified | **UNKNOWN-PROTECTED (default)** | retained |

## 3. Cleanup decision — executed

**Decision: NO deletion performed. Recorded as the deliberate outcome.**

Rationale:
1. The reclaimable total (**≈25 MB**) is immaterial against 38.1 GB / 89.9 GB
   free. Deleting it would recover 0.06% of C:.
2. The binding constraint is **RAM, not disk**. Deleting `bin`/`obj` forces a
   rebuild, and under 1.1 GB free RAM a rebuild is the higher-risk operation.
3. Deleting `bin`/`obj` would invalidate the locally-verified regression
   evidence for this candidate until a rebuild re-established it.
4. Nothing required deletion to proceed: hosted CI carries the expensive
   qualification, so no local storage pressure materialised.

**No repository directory, `.git` directory, worktree, untracked source file,
global NuGet cache, language cache, SDK, sealed evidence, or unrelated temporary
directory was touched.** No `git clean`, no `reset --hard`, no stash, no branch
deletion, no force push.

## 4. Before/after free space

| Mount | Before | After | Delta |
|---|---|---|---|
| C: | 38.1 GB | 38.1 GB | 0 |
| D: | 89.9 GB | 89.9 GB | 0 |

## 5. Remaining resource restrictions

1. **Free RAM 1.1 GB** — a native mutation campaign must not be launched locally.
   Native qualification runs in hosted CI only.
2. **Lifecycle tool not executable in this shell** (`pwsh` / .NET 8 hashing
   missing) — registration recorded by explicit manifest instead.
3. **Hosted CI minutes** — the qualification workflow is deliberately bounded
   (regression + CLI + toolchain smoke); a full native mutation campaign requires
   explicit campaign authorization and was **not** scheduled.

**Gate G-MHQ-A: PASS** — canonical checkout admitted, existing work preserved,
resource constraints established, cleanup independently justified (as "none
necessary"), no active campaign interrupted, and a feasible bounded execution
plan established (hosted CI).