# D-PB019: Publication blocker — NuGet trusted-publisher workflow mismatch

**Date:** 2026-12-14
**Status:** BLOCKED — owner action required, outside the repository
**Registry state:** unchanged. `penghou.mutationharness.tool` is **not listed**
(404 from the flat-container index). No package was published.

---

## What was attempted

The authorized publication was dispatched with the exact canonical commit, the
exact version, the owner authorization identifier and a recorded reason:

```
workflow: .github/workflows/mutation-harness-publish.yml
ref:      0.1.0-preview.6 (tag -> 80955115cf7eda448b1c837f6afb6c3c54c0bc0e)
commit:   80955115cf7eda448b1c837f6afb6c3c54c0bc0e
version:  0.1.0-preview.6
approval: PENGHOU-MUTATION-PUBLICATION-01/OWNER-AUTH-2026-12-14
run:      49230267571
```

## What succeeded

| Stage | Result |
|---|---|
| Verify release candidate — checkout, exact commit identity, pack with the net8.0 pin, package identity/version check, package-only consumer verification | **PASS** |
| Publish job — checkout, artifact download, **locate and re-verify the package bytes against the recorded SHA-256 hashes** | **PASS** |
| Require NuGet OIDC identity configuration | **PASS** |
| Push the package | **not reached** |
| Push the symbol package | **not reached** |
| Reconcile registry state | **not reached** |

The published bytes would have been exactly the qualified candidate: the
re-verification step hashed the downloaded artifacts and compared them to the
hashes recorded by the verify job before anything was pushed.

## The blocker

```
NuGet login (OIDC to a temporary API key)
X Token exchange failed (HTTP 401) at https://www.nuget.org/api/v2/token.
  Make sure you are using the username of the policy creator, not the policy
  owner: Workflow mismatch for policy 'Penghou':
  expected 'publish.yml', actual 'mutation-harness-publish.yml'
```

The NuGet.org trusted-publisher policy named **`Penghou`** for this repository
is bound to the workflow file **`publish.yml`** — the product-package
publication workflow. The harness publication runs in
`mutation-harness-publish.yml`, so NuGet rejects the OIDC token exchange.

This is a **nuget.org account policy**, not a repository setting. It cannot be
changed from here: it is configured on nuget.org by the account owner.

## Required owner action (one of two)

1. **Preferred — add a trusted publisher** on nuget.org for this repository
   bound to the workflow `mutation-harness-publish.yml` (environment `nuget`),
   and record the policy name in the commission evidence; **or**
2. Reuse the existing `Penghou` policy by routing the harness publication
   through `publish.yml`, which would mean merging two publication paths with
   different packages, versions and gates into one workflow.

Option 1 keeps the harness's deliberately separate, manually gated publication
path, and matches how the repository already separates product and eng/ tooling.

## What this is not

- Not a packaging defect: the candidate artifact was built, identity-checked and
  hash-verified on the hosted runner.
- Not a credentials defect: `NUGET_USER` is defined and the OIDC identity
  configuration check passed; the token exchange failed on **policy binding**.
- Not a partial publication: nothing was pushed, so there is nothing to reconcile
  or retract, and the registry is unchanged.

## Continuation is deterministic

Once the trusted-publisher policy is corrected, re-dispatching the same
workflow with the same parameters completes the bounded publication. No
re-authorization is needed: the owner authorization for this exact commit,
version and artifact set still stands and is recorded in this evidence.