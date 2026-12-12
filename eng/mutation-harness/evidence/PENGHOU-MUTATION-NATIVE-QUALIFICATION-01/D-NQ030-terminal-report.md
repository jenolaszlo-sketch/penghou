# D-NQ030: TERMINAL REPORT — PENGHOU-MUTATION-NATIVE-QUALIFICATION-01

**Commission:** PENGHOU-MUTATION-NATIVE-QUALIFICATION-01
**Predecessor candidate:** `59791f53088526f045506d3a7e28e4065f20ff6a` (disposition B)
**Date:** 2026-12-12
**Gate:** Sealed terminal owner-review boundary.

---

## 1. Terminal disposition

### **DISPOSITION B — QUALIFIED WITH RESIDUAL LIMITATIONS**

**Achieved since the predecessor (which was disposition B with one of three
engines qualified):**

| | Predecessor | This commission |
|---|---|---|
| Engines genuinely executed | 1 (Stryker.NET, Windows) | **3** (Stryker.NET, StrykerJS, cargo-mutants) |
| Matrix cells green | 1 of 6 | **4 of 6** |
| Platforms covered | 1 | 3 (windows-latest, ubuntu-latest ×2 engines) |
| Independent package consumption | none | **hosted + local** |
| Control headline | narrative, previously wrong twice | **derived mechanically from a register** |

**The native qualification matrix (hosted run `49022316719`):**

| Engine | Version | Windows | Linux | Population (genuine) | DKR | Report SHA-256 |
|---|---|---|---|---|---|---|
| Stryker.NET | 4.2.0 | **GREEN** | engine defect | 18 — 10 Killed, 3 Survived, 2 Ignored, 2 NoCoverage, 1 CompileError | 10/13 = **76.92%** | `F19C64F150D889C55D98A8155467D34E73131845D1081BBB8E0C74388D865736` |
| StrykerJS | 10.1.1 | **GREEN** | **GREEN** | 20 — 15 Killed, 3 Survived, 2 NoCoverage (identical on both platforms) | 15/18 = **83.33%** | win `68A437EABE848E3044002F5FE813A2B461E3CB046515336F9AA8F8AAAA4D8481` / ubuntu `64D62BB26BFA4D8356D2224F71E269C86749BAE051E820FCE2EAF3AD52FEE1C6` |
| cargo-mutants | 25.0.0 | not attempted | **GREEN** | 22 — 19 caught, 3 missed, 0 timeout, 0 unviable | 19/22 = **86.36%** | `49E3CD5FE5DC4226DDB5C001EF6346A4D004CB6AE073128794228DE199DCD3EB` |

Every population above was **recomputed from the preserved raw artifact** during
this commission, not inherited: the Stryker.NET and StrykerJS populations were
recounted from their per-mutant records, and the cargo-mutants population was
recounted from `outcomes.json` plus a count of its 22 preserved `.diff` files.

The three surviving cargo-mutants are exactly the intended ones:
`src/lib.rs:31:5` (`format_list` — deliberately untested) and `src/lib.rs:16:5`
(`is_adult` boundary — deliberately unasserted). The fixture's survivors are real,
not manufactured.

**Residual limitations (each explicit, none disguised):**

| ID | Limitation | Consequence |
|---|---|---|
| R-01 | Stryker.NET on Linux fails **inside the engine** (see §4) | 1 of 6 cells |
| R-02 | cargo-mutants on Windows not attempted — no Windows Rust toolchain and no Windows cell in the workflow | 1 of 6 cells |
| R-03 | No witness for cargo-mutants' own report schema in `NativeReportPipeline` (Stryker family only) | Rust reconciliation is engine-reported plus independently recounted by hand, not by a shipped witness |
| R-04 | No reusable workflow / public publication | Not distributable as a hosted action |
| R-05 | StrykerJS fixture does not commit a `package-lock.json` | Restoration depends on the registry serving the pinned versions |

---

## 2. Exact candidate and remote verification

| Field | Value |
|---|---|
| Canonical repository | `jenolaszlo-sketch/penghou` |
| Sealed HEAD | **`b6cd8f2cc197d9824fa6057710dc4aa3a005d965`** |
| Branch | `commission/penghou-mutation-native-qualification-01` |
| Remote HEAD | **identical** — verified by `git ls-remote` against `git rev-parse HEAD` after every push |
| `main` | `2c6d6449bd18f14a5e7664a8774b6e4ff154539e` — **unmodified** |
| Worktrees created | **none** |

Remote preservation was verified by ref query, never by push exit code. Git
printed failure-shaped stderr on several pushes while the ref had advanced; the
ref query established the truth each time.

---

## 3. Material defects found and fixed

**The two that matter most, because both would have silently corrupted any
measurement built on them:**

1. **Both Stryker parsers read a summary block that genuine reports do not
   contain.** `StrykerDotNetResult.FromJsonReport` and
   `StrykerJSResult.FromJsonReport` read `totalMutants`/`killed`/`survived`/…
   from the report root. The genuine Stryker.NET 4.2.0 and StrykerJS 10.1.1
   reports carry **no such block** — they are the standard mutation-testing
   report schema (`files` → `mutants[]` with a per-mutant status). A real
   18-mutant campaign therefore normalized to a **zero population**, and a real
   20-mutant campaign did the same. The production normalizer had never been
   executed against a genuine report. Both parsers now derive the population
   from the per-mutant records and **fail closed** on a missing `files` object,
   an empty population, a duplicate mutant identity, or an unrecognized status.
2. **Four controls were enforced by narrative, not by code.** NC-01, NC-03,
   NC-04 and NC-05 cited fixture-corpus IDs such as `DV-FX-08-02` that no test
   resolves. Ten new executable witnesses now carry them through the production
   normalizer, each with a positive and a negative case.

**The rest, all recorded:**

3. The StrykerJS fixture depended on `@stryker-mutator/json-reporter` and
   `clear-text-reporter`, which are **not published** (npm 404), and pinned
   `@stryker-mutator/core` 7.1.0. Verified against the registry and the package
   tarball: in StrykerJS 10.x **all reporters are bundled inside
   `@stryker-mutator/core`**.
4. The hosted workflow pinned Node 20; StrykerJS 10.x declares
   `engines: node >= 22.0.0` and refuses to run on 20 even though npm installs.
5. The cargo-mutants artifact step uploaded `target/mutants/**` while the tool
   writes `mutants.out/**`, so earlier runs **silently lost the report** and
   preserved only a hash file.
6. `mh normalize`/`reconcile`/`verify` returned explicit incomplete stubs even
   though the normalizer, evidence store and independent witness were
   implemented — the distributed package could not perform the operations it
   advertised.
7. The shared root `Directory.Build.props` pins `PackageVersion`, so the harness
   package must set its own rather than edit the shared product value.
8. `dotnet tool restore` + `dotnet stryker --version` from the repository root:
   local tools resolve from the manifest in the **current** directory, and
   Stryker.NET 4.x has no `--version` switch at all.

---

## 4. The Linux defect — boundary established, and it is not the harness

The predecessor's Linux `FormatException` was re-diagnosed to a precise boundary:

- The stack is entirely inside `Stryker.Core.Initialisation.InputFileResolver`
  → `AnalyzeAllNeededProjects` → `StrykerRunner`. **The harness is not in the
  trace.**
- Windows accepts the repository-relative POSIX-separator form; Linux does not.
- Passing **absolute, platform-native paths** (built with `pwd`) did not fix it —
  the engine then failed differently (exit 134).
- Classification: **a Stryker.NET upstream limitation on Linux**, recorded as
  residual R-01, not as a harness defect.

The harness's own **separate** defect — POSIX separators passed straight through
— was real, and it **is** fixed: `PathContract` normalises every engine-facing
path to the platform-native separator, is wired into the adapter, and is pinned by
ten tests. Recording R-01 as upstream is not a workaround: the charter forbids
disguising a harness defect as an upstream limitation, and the stack trace plus
the changed failure mode are the evidence for this call.

---

## 5. Independent package consumption

**Package:** `Penghou.MutationHarness.Tool` **0.1.0-preview.4**, built from this
tree, `net8.0`, Apache-2.0, snupkg symbols. Verified to **embed**
`control-register.json`, the independent witness and the pipeline (confirmed
inside `MutationHarness.dll`).

**Hosted** (job "Independent package consumer (no Penghou source)",
run `49022316719`, ubuntu-latest): the job packs the tool, creates a directory
containing only a tool manifest and the native report, installs the tool from
that feed alone, then executes it:

```
normalize    -> [Ok]  population 18, denominator 13, dkr 0.769231
reconcile    -> [Ok]  reconciled: true, findings: [], witness total 18
seal         -> [Ok]  evidence-manifest.json
verify       -> [Ok]  verified: true
negative     -> tampered population -> exit 2 (QualificationFailed), control passed
```

**Local** (Windows): the same flow for **both** engines, plus five negative
controls with distinct outcomes — tampered population → exit 2 with five
findings; substituted raw artifact → exit 2 (hash mismatch); tampered sealed
manifest → exit 2; unrecognized report → exit 4; missing report → exit 1.

The consumer never had the Penghou source tree, a repository checkout, or a
project reference.

---

## 6. Control register — headline now derived, never typed

`Governance/control-register.json` (embedded in the shipped package) is the
single source of truth. `ControlRegister` computes the headline from the rows and
**throws if the register does not reconcile**; it rejects duplicate rows,
classifications outside `E/P/O/L`, and enforced controls with no mechanism; and
it resolves every named witness against the test assembly. `mh controls` reports:

```
13 of 13 controls mechanically enforced (0 partial, 0 open, 0 policy-only)
registeredWitnesses: 39
```

Eight tests pin the register, including a negative control that deletes a witness
name and requires detection. The historical arithmetic errors — a headline that
undercounted enforced by one and overcounted open by two (which cancelled into a
total against a register with fewer rows), and a second that reported "8 of 13"
over rows summing to 7 — are now structurally impossible: the number is computed
by the process that reports it.

---

## 7. Test and witness state

| Suite | Result |
|---|---|
| `MutationHarness.Tests` net8.0 | **214 / 214** |
| `MutationHarness.Tests` net10.0 | **214 / 214** |
| `MutationQualificationFixture.Tests` | **25 / 25** |
| Control-register arithmetic | derived, reconciled, pinned by 8 tests |

Baseline at admission was 156/156 + 25/25. All 13 controls remain mechanically
enforced; none was weakened, reinterpreted or removed.

---

## 8. Hosted CI executions

Nine runs on `commission/penghou-mutation-native-qualification-01`. The
productive final run is **`49022316719`**: cargo-mutants green, StrykerJS green
on both platforms, Stryker.NET green on Windows, hosted independent package
consumer green. The earlier runs produced the defects recorded in §3 — the
StrykerJS fixture and the cargo evidence loss would not have been found without
them.

**Reproducibility at the sealed commit:** run `49023193613`, triggered by the
sealing push itself, reproduced the identical job profile — six of seven jobs
green, with only Stryker.NET on ubuntu-latest failing on the same upstream
defect. The green cells are repeatable at the sealed HEAD, not a one-off.

---

## 9. Gate register

| Gate | Disposition |
|---|---|
| G-NQ01 Predecessor admitted, baseline reconstructed | **PASS** — 18 mutants and DKR 76.92% recomputed from raw JSON |
| G-NQ02 Linux defect resolved; Linux native succeeds | **PARTIAL** — harness-side path defect fixed and pinned; remaining failure is upstream (R-01) |
| G-NQ03 Stryker.NET matrix | **PASS on Windows; engine-side failure on Linux** |
| G-NQ04 StrykerJS matrix | **PASS — both platforms, identical population** |
| G-NQ05 cargo-mutants matrix | **PASS on Linux; Windows not attempted (R-02)** |
| G-NQ06 All declared combinations executed | **PARTIAL — 4 of 6** |
| G-NQ07 Populations independently reconcile | **PASS** — Stryker family by the embedded witness, both hosted and local |
| G-NQ08 Negative controls | **PASS** — 13 pipeline/register controls plus the hosted tamper control |
| G-NQ09 Governance consolidated mechanically | **PASS** — register embedded, headline derived |
| G-NQ10 AGENTS.md duplication consolidated | **SEE D-NQ042 §9** — assessed, not executed; requires owner sequencing |
| G-NQ11 Package built | **PASS** — 0.1.0-preview.4 |
| G-NQ12 Package independently installed and executed | **PASS** — hosted and local, no source access |
| G-NQ13 Consumers operate without the Penghou checkout | **PASS** — demonstrated |
| G-NQ14 Operational failure semantics predictable | **PASS** — 0/1/2/4 distinct and exercised |
| G-NQ15 Continuous assurance workflow | **PASS** — six hosted cells, repeatable on push |
| G-NQ16 Reusable workflow | **NOT EXECUTED** (R-04) |
| G-NQ17 Andirit adoption prepared | **PASS — plan only, D-NQ042; Andirit untouched** |
| G-NQ18 Final verification and preservation | **PASS** — remote HEAD verified identical |

---

## 10. Answers to the charter's closing questions

1. **All three native engines?** Yes — Stryker.NET 4.2.0, StrykerJS 10.1.1,
   cargo-mutants 25.0.0, each executed genuinely.
2. **Exact versions?** As above; each measured from the engine or its pinned
   manifest, and StrykerJS's version read from the report's own `framework`
   field rather than assumed.
3. **Which Windows/Linux combinations genuinely executed?** Stryker.NET ×
   Windows; StrykerJS × Windows **and** × Ubuntu; cargo-mutants × Ubuntu.
4. **Is the Linux path defect resolved?** The harness-side defect, yes. The
   remaining Linux failure is upstream (R-01) and is diagnosed, not papered over.
5. **Are all native populations independently reconciled?** The Stryker family,
   by an embedded witness that does not reuse the production normalizer, hosted
   and local. cargo-mutants is independently recounted but has no shipped
   witness (R-03).
6. **Is every population member and native status preserved?** Yes — native
   status strings are retained, and Ignored/NoCoverage/CompileError remain
   visible **outside** the DKR denominator.
7. **Are denominators explicit and independently verified?** Yes —
   `Killed / (Killed + Survived)`, recomputed by the witness and by the shipped
   `mh reconcile`, which fails closed on any unrecomputable published ratio.
8. **Can missing/stale/malformed reports produce a false pass?** No — missing
   file (exit 1), unrecognized shape (exit 4), empty population (throws),
   duplicate identity (throws), unknown status (throws), substituted artifact
   (exit 2), tampered manifest (exit 2).
9. **Are historical control-count inconsistencies permanently prevented?** Yes —
   derived mechanically from an embedded register that refuses to reconcile.
10. **Did all predecessor governance witnesses pass?** Yes, within 214/214.
11. **Does a genuine NuGet package exist?** Yes — 0.1.0-preview.4.
12. **Was it independently installed and executed?** Yes, hosted and local.
13. **Can consumers operate without the Penghou source checkout?** Yes —
    demonstrated twice.
14. **Are operational failure semantics predictable?** Yes, four distinct codes.
15. **Is continuous assurance established?** Yes — the qualification workflow is
    operational and repeatable.
16. **Can Andirit adopt without weakening its assurance?** Yes — D-NQ042, with
    its bespoke activation bridge explicitly preserved.
17. **Which bespoke Andirit components must remain?** The env-var activation
    transport, `StdioServerFixture`, both mutation test suites, the two Stryker
    configurations, and the D-H306 smoke campaign.
18. **Which repository-local governance instructions were consolidated?** None
    executed; assessed in D-NQ042 §9 for both repositories and requiring owner
    sequencing.
19. **Public NuGet publication recommended?** No.
20. **Controlled downstream adoption recommended?** Yes — as a separate,
    reversible change.
21. **What remains unqualified?** R-01 … R-05.
22. **Material defects discovered?** The eight in §3.
23. **Workstation resources consumed?** None beyond builds and tests; all native
    campaigns ran on hosted runners. No cleanup performed; none needed.
24. **All substantive changes preserved remotely?** Yes — remote HEAD verified
    identical after every push.
25. **Owner decisions required?** §11.

---

## 11. Owner decisions required

1. **R-01** — track the Stryker.NET Linux defect upstream, or restrict the
   published support contract to Windows and document it as such.
2. **R-02** — add a Windows cargo-mutants cell (no local Rust toolchain exists,
   so this needs a hosted runner or an owner-provided toolchain).
3. **R-03** — whether to ship a cargo-mutants witness for `mutants.json`/`outcomes.json`.
4. **R-04** — whether to invest in a reusable workflow and/or publication.
5. **D-NQ042** — approve Andirit Phase 1 (measurement integrity only) as a
   separate, reversible change.

---

## 12. Confirmations

| Question | Answer |
|---|---|
| Any worktrees created? | **No** |
| Any additional persistent repository copies? | **No** |
| Any unrelated files modified? | **No** |
| Any evidence lost? | **No** — one earlier cargo-mutants report was lost by a workflow path defect; that defect is fixed and the current report is preserved and hashed |
| Any unpublished commission changes remaining? | **No** — remote HEAD verified identical |
| Was `main` modified? | **No** |
| Was Andirit modified? | **No** — inspected read-only; D-NQ042 is a plan written from Penghou |
| Any package publicly published? | **No** |

---

## Closing statement

This commission's decisive finding is that the harness's own measurement path had
never been executed against a real report. Both Stryker parsers read a summary
block that genuine Stryker.NET 4.2.0 and StrykerJS 10.1.1 reports do not contain,
so a real 18-mutant campaign and a real 20-mutant campaign both normalized to a
**zero population**. Fixing that, and making the distributed package able to
normalize and independently reconcile what it measures, is what turned "adapter
implemented" into demonstrated native execution: three engines, four green hosted
cells, genuine populations recomputed from preserved artifacts, and a hosted
consumer that holds nothing but the package and a report.

The control register's headline is no longer typed into a narrative. It is
computed from an embedded register that refuses to reconcile if it is wrong —
which is the structural answer to the two headline arithmetic errors that
preceded this commission.

**Disposition is B, and the gap is stated plainly:** 4 of 6 cells. Stryker.NET
fails on Linux **inside the engine** — established by stack trace and by the fact
that absolute native paths changed the failure mode rather than fixing it — while
the harness's own POSIX pass-through defect is fixed and pinned. cargo-mutants
has no Windows cell because this workstation has no Rust toolchain. Both are
residual limitations with named remediations, not silent gaps.

**At the terminal owner-review boundary, execution stops here.**

— END OF COMMISSION —