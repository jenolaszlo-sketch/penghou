# D-MD035: TERMINAL REPORT — PENGHOU-MUTATION-DISTRIBUTION-01

**Commission:** PENGHOU-MUTATION-DISTRIBUTION-01
**Predecessor:** `commission/penghou-mutation-native-qualification-01` @ `579d1ec`
**Canonical main after integration:** `108334dc09510c29e701056da6e2048c8bfbff53`
**Date:** 2026-12-13
**Gate:** terminal owner-review boundary.

---

## 1. Terminal disposition

## **DISPOSITION B — DISTRIBUTION QUALIFIED WITH EXPLICIT LIMITATIONS**

Distribution is established and usable: a consumer holding only the NuGet package
can normalize, independently reconcile, evaluate policy, seal and verify evidence
for every engine in the supported matrix, on both hosted platforms, with genuine
native execution behind every cell.

## 2. Gate register

| Gate | Outcome |
|---|---|
| G-MD01 Predecessor admission | **PASS** — every claim reconstructed or recalibrated |
| G-MD02 Independent witness completeness | **PASS** — shipped witnesses for all three engines, qualified against genuine artifacts |
| G-MD03 Native matrix integrity | **PASS for the five qualified cells** — all genuinely executed and reconciled; the sixth is explicitly unsupported |
| G-MD04 Reproducibility | **PASS** — locked restoration, pin register, documented upgrade process, semantic reproducibility verified across platforms |
| G-MD05 Metrics correctness | **PASS** — explicit denominators, strict metric treats uncovered as undetected, independent recomputation, negative controls |
| G-MD06 CLI distribution | **PASS** — packed tool independently consumed and exercised on Windows and Linux |
| G-MD07 Reusable CI | **PARTIAL** — implemented and invoked from an independent consumer context with the failure path demonstrated; the green path is not yet reproduced (RL-02/RL-03) |
| G-MD08 Product isolation | **PASS** — no product change outside `eng/` and `.github/workflows/` |
| G-MD09 Downstream adoption readiness | **PASS** — Andirit reference package complete and actionable, Andirit untouched |
| G-MD10 Publication readiness | **PASS** — unpublished qualified candidate, manifests, gated publication workflow |
| G-MD11 Canonical preservation | **PASS** — main `108334dc` verified identical on the remote by ref query |
| G-MD12 Operational stewardship | **PASS** — hosted-first execution; 0 bytes reclaimed with justification recorded |

No gate was averaged into a favourable overall result.

## 3. Answers to the charter's closing questions

1. **Predecessor independently reconstructed?** Yes — branch, HEAD, evidence
   hashes, populations, control headline and suite counts all re-derived.
2. **Which predecessor limitations were closed?** R-01 closed as externally
   blocked (characterised); R-02 closed and qualified (cargo-mutants Windows);
   R-03 closed (cargo witness shipped); R-04 closed (reusable workflow built);
   R-05 closed (lockfile committed, `npm ci`); plus the published CLI stub gap
   and the production cargo parser defect.
3. **Which remain?** RL-01 (engine-side Linux cell), RL-02/RL-03 (reusable
   workflow green path), RL-04–RL-06.
4. **Genuine defects discovered?** Twelve, all fixed and pinned by tests: two
   zero-population parsers, the control-run identification defect, the CLI stub
   commands, `--version` misuse, Node 20 vs engine requirement, cargo artifact
   path, working-directory selection, runner-temp glob, workflow push filter, an
   unusable SDK pin, plus the cargo parser's nonexistent summary keys.
5. **Independent witness per engine?** Yes — three engines, three shipped
   witnesses, none reusing the production normalizer.
6. **Final qualified matrix?** Stryker.NET 4.2.0 × Windows; StrykerJS 10.1.1 ×
   Windows and Ubuntu; cargo-mutants 25.0.0 × Windows and Ubuntu.
7. **Stryker.NET Linux?** No — unsupported, engine-side, characterised and
   protected against misreporting.
8. **cargo-mutants Windows?** Yes — qualified with a genuine 22-mutant campaign
   identical in population to Linux.
9. **Dependency restoration reproducible?** Yes — `npm ci`, `dotnet tool
   restore`, `cargo install --locked`, pinned SDK/Node/actions.
10. **Metric denominators explicit and reconciled?** Yes — DKR, native score and
    strict effectiveness each recomputed from the population, with explicit
    zero-denominator handling.
11. **Can uncovered mutants disappear from headline reporting?** No — the strict
    metric counts them as undetected, and reconciliation fails if any population
    member is unclassified.
12. **Controls mechanically enforced?** 14 of 14 (derived).
13. **Executable witnesses?** 52 registered, resolved against the test assembly.
14. **Packed tool independently consumed on both platforms?** Yes — hosted
    Windows and Linux consumer jobs, green.
15. **Reusable CI exercised from an independent consumer context?** Yes,
    including the failure path; the green path is not yet reproduced (RL-02).
16. **Can unsupported or incomplete evidence produce a successful
    qualification?** No — exits 1/2/4 and fail-closed parsing cover each shape,
    all exercised by negative controls.
17. **Downstream configuration required?** Engine, version, scope, report paths,
    thresholds, classification policy, evidence output, required witnesses,
    platform restriction — all in the reference package.
18. **Responsibilities eliminated downstream?** Parsing, classification,
    reconciliation, witnesses, evidence manifests, control registers, policy
    evaluation.
19. **Agent instructions consolidated or removed?** None removed; the taxonomy
    is recorded and the Andirit delta is specified.
20. **Andirit ready for bounded operational adoption?** Yes, subject to owner
    authorisation of Stage 1.
21. **Downstream repositories modified?** No.
22. **Penghou product APIs affected?** No.
23. **Canonical integration completed and independently verified?** Yes —
    `108334dc`, local == remote == merge commit.
24. **Exact unpublished release candidate version?** `0.1.0-preview.5`.
25. **Package artifact hashes?** D-MD033 (commission build) and D-MD030
    (canonical build), SHA-256 and SHA-512.
26. **Trusted publication prepared without standing credentials?** The gated
    publication workflow and OIDC assumption are in place; the workflow is
    deliberately unwritten pending authorisation.
27. **Public publication performed?** No.
28. **Local resources consumed?** Builds and tests only; every native campaign
    ran hosted.
29. **Cleanup performed / bytes reclaimed?** None justified; 0 bytes reclaimed,
    with the retention reasoning recorded.
30. **Decisions remaining with the owner?** §4.
31. **Recommended next commission?** `PENGHOU-MUTATION-PUBLICATION-01` — after
    the owner resolves RL-02, or in parallel if the owner accepts the reusable
    workflow as a follow-up scope item.

## 4. Owner decisions required

1. Approve the supported matrix boundary (Stryker.NET Linux unsupported) or
   authorise further upstream investigation.
2. Decide whether to commission RL-02 (reusable workflow green path) before
   publication, or accept Disposition B's scope as-is.
3. Authorise Andirit Stage 1 operational smoke qualification.
4. Authorise `PENGHOU-MUTATION-PUBLICATION-01` when ready.

## 5. Confirmations

| Question | Answer |
|---|---|
| Published history rewritten? | No |
| Predecessor evidence overwritten or deleted? | No |
| Repository protections weakened? | No |
| Unrelated product changes? | No |
| Mutation infrastructure mixed with resource-mutation authorization? | No |
| Harness dependencies added to product packages? | No |
| Unsupported reports silently excluded? | No |
| Synthetic fixtures substituted for genuine execution? | No |
| Matrix cells manufactured through skips or permissive exits? | No |
| Downstream repositories modified? | No |
| Public package or tag created? | No |
| All substantive changes preserved remotely? | Yes — verified by ref query |

## Closing statement

The measure of this commission is whether another repository can consume this
infrastructure and get trustworthy measurement without rebuilding the assurance
machinery. That is now demonstrated: a held package, three engines, five
qualified hosted cells, shipped independent witnesses, a quantified
policy/evidence contract, and a reusable CI workflow that fails honestly.

Two findings are worth more than the green cells. First, the harness's own
measurement path had never been executed against a real report — all three
production parsers read summary blocks the genuine engines do not emit, so real
campaigns normalized to zero populations. Second, distinguishing an engine-side
failure from a harness defect required evidence rather than assertion, and the
evidence put Stryker.NET-on-Linux upstream while confirming the harness's own
path defect separately.

— END OF COMMISSION —