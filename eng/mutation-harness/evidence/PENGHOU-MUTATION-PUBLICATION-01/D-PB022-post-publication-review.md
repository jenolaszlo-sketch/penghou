# D-PB022: Post-publication independent review and cleanup

**Date:** 2026-12-14

---

## 1. Post-publication review

Performed once the package was publicly consumable.

| Area | Finding | Disposition |
|---|---|---|
| Publication integrity | published bytes differ from the qualified bytes by one entry (`.signature.p7s`, the nuget.org author signature); all 57 payload entries byte-identical | **resolved** — the documented registry transformation; both hashes recorded in D-PB021 |
| Publish-job reconciliation | the registry-wait step's 200-second budget is shorter than real nuget.org indexing latency | **resolved** — recorded as a tuning defect; the authoritative check is the registry's own flat-container index, which this commission queries directly |
| Immutable-collision guard | re-dispatching the same version now fails qualification by design | **accepted** — this is the guard working as intended; the public-consumption proof therefore runs in the qualification workflow rather than by re-publishing |
| Reusable-workflow qualification | unchanged — qualified on success, policy-rejection and execution-failure paths | **sound** |
| Witness independence | witnesses parse raw artifacts and recompute; production normalizer not reused | **sound** |
| Measurement correctness | strict effectiveness counts uncovered mutants as undetected; denominators explicit; cargo-mutants coverage limitation stated | **sound** |
| Documentation accuracy | `docs/MUTATION-HARNESS.md` now names `publish.yml` as the canonical publication entry point and documents all three stages | **sound** |
| Independence of the reviewer | still the same agent within the same session | **limitation stated**, unchanged |

## 2. Cleanup performed

Commission-owned duplicates and superseded local fixtures were removed. Each was
verified disposable: byte-identical copies of artifacts already preserved, and a
superseded candidate consumer superseded by the public-consumption proof.

| Item | Size |
|---|---|
| duplicate hash-flow fixture | 1 431.8 KB |
| duplicate hash-check fixture | 2 863.5 KB |
| scratch script | 0.5 KB |
| superseded candidate consumer | 78.0 KB |
| **Total reclaimed** | **4 373.8 KB (4 478 804 bytes)** |

Retained as evidence: the qualified artifacts built for the publication run,
the published package bytes, the public-consumer proof, and the evidence
package feeds.

No source change, unique evidence, existing repository, user-owned data or
unknown artifact was removed. No toolchain was removed.