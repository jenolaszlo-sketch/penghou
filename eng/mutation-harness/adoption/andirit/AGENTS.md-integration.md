# Minimal AGENTS.md integration for Andirit

Add to Andirit's `AGENTS.md` under a new heading. Nothing existing is removed,
and no workstation-level rule is restated: agents read the shared tooling
instead of re-deriving the assurance methodology.

## Mutation qualification tooling

1. The harness is restored with `dotnet tool restore` and invoked as `mh`.
   Do not rebuild it, vendor it, or reimplement its reconciliation.
2. Before claiming anything about test effectiveness, run
   `mh normalize` + `mh reconcile` against the native report and require ZERO
   findings. A published engine score alone is never a qualification claim.
3. Treat engine thresholds as campaign outcomes, not infrastructure failures.
   A population that fails the policy is a qualification FAILURE and must be
   reported as such.
4. Never weaken a test, an assertion, a configuration or an ignore-pattern to
   make a mutant die. Correct the implementation or record the defect.
5. Evidence is preserved even when qualification fails; never discard it.
6. Uncovered mutants are undetected mutants. Do not exclude them from a metric
   to improve a number.
