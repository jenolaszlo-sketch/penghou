# D-PB001: Predecessor admission (G-P01)
# D-PB002: RL-02 root cause (G-P02)

**Commission:** PENGHOU-MUTATION-PUBLICATION-01
**Date:** 2026-12-13
**Canonical main at admission:** `92351947adc4911fd220ad175f59f3f98eaf228c`
**Canonical main at seal:** `bd9b74f18d944c8c7385eb80ee19ddba9939d887`

---

## 1. Predecessor admission (G-P01: PASS)

Every admission expectation was **independently verified**, not assumed:

| Charter expectation | Verified | Result |
|---|---|---|
| Canonical main `92351947…` | local == remote == that commit | **PASS** |
| Distribution `0.1.0-preview.5` | package history and csproj version | **PASS** |
| Disposition B | `D-MD035-terminal-report.md` present and read | **PASS** |
| 5 qualified cells / Stryker.NET Linux unsupported | reconstructed from preserved native evidence, per-engine populations recounted from the raw artifacts | **PASS** |
| Independent witnesses | three shipped witnesses (`StrykerIndependentWitness`, `CargoMutantsIndependentWitness`) confirmed inside the packed DLL, none reusing the production normalizer | **PASS** |
| RL-02 and its reproduction conditions | reproduced locally before any correction (see §2) | **PASS** |
| Andirit reference adoption package | `eng/mutation-harness/adoption/andirit/` present (7 files) | **PASS** |
| Publication and registry state | registry query for `penghou.mutationharness.tool` returned **404 — not published**; repo tag `v0.1.0-preview.1` points at an unrelated historical commit | **PASS** |
| Next version availability | `0.1.0-preview.6` is free in both the registry and the repository tags | **PASS** |

Predecessor evidence seal reconstructed: `D-MD030`, `D-MD031`, `D-MD033`,
`D-MD035` all present; the six genuine native reports re-hashed and matched.

## 2. RL-02 root cause (G-P02: PASS — established, reproduced locally)

**The exact root cause, reproduced on the workstation before any correction:**

`dotnet stryker` invoked with **no arguments** exits `1` with
`No .csproj or .fsproj file found, please check your project or solution`.

The reusable workflow:

1. invoked the engine with no arguments and relied on configuration
   auto-discovery;
2. treated exit statuses `0`, `1` and `2` as tolerable **for every engine** —
   Stryker.NET's score-threshold break, StrykerJS's score break and
   cargo-mutants' "survivors" gate were collapsed into one tolerance class;
3. therefore accepted that **execution failure** as a legitimate
   score-threshold break;
4. failed one step later at report location, far from its cause, with no
   classification — so an engine that never ran was indistinguishable from one
   that ran and broke a threshold, and a missing report could not be told apart
   from a policy result.

Reproduction evidence (local, before remediation):

```
$ cd eng/mutation-harness/NativeQualification/fixtures/dotnet
$ dotnet tool restore          # Restore was successful
$ dotnet stryker               # exit=1
No .csproj or .fsproj file found, please check your project or solution
```

**Two further defects of the same class were found during remediation and are
recorded rather than folded into the first:**

- a step selected `working-directory:` for a directory that did not yet exist,
  which Windows runners reject before any script runs (occurred **three times**
  in this workflow family — an authoring-pattern defect, not an accident);
- bash prefix removal (`${report#$fixture/}`) silently does nothing when the
  path contains backslashes, because backslashes are escape characters in glob
  patterns; the resulting doubled path then broke every downstream step. This
  is the same platform asymmetry the Phase-B `PathContract` exists to prevent,
  reappearing in shell rather than in C#.
- `$GITHUB_OUTPUT` is a command stream accepting `name=value`; appending raw
  JSON to it fails the step with `Invalid format '{'`.

**No engine-specific workaround was used.** The correction is architectural:
explicit invocation, recorded status, one classifying authority, and evidence
state as the discriminator.