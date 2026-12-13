# Rollback and recovery

## Migration (forward)
1. Add `.config/dotnet-tools.json` pinning `penghou.mutationharness.tool`.
2. Add `mutation-qualification.json` policy for the chosen component.
3. Add the Stryker.NET configuration delta for the bounded scope.
4. Add the reusable workflow call.
5. Merge. Nothing existing changes.

## Rollback
Remove those four additions. Specifically:
- delete `.config/dotnet-tools.json` (or remove the harness entry),
- delete the policy file,
- restore the previous Stryker configuration (git revert of step 3),
- delete the workflow file.

## Recovery after a failed campaign
- The evidence artifact contains the raw report, the normalized record, the
  reconciliation output and the sealed manifest. Nothing needs re-running to
  diagnose the failure.
- Re-run is idempotent: tool restoration and normalization are deterministic;
  engine outputs differ only in embedded timestamps and paths, never in the
  population.

## Non-goals
- No Andirit runtime package depends on the harness.
- No Andirit public API changes.
- No Andirit repository state is modified by this reference package.
