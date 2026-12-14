# D-PB019b: Trusted-publisher binding — why editing the policy did not work

**Date:** 2026-12-14
**Registry state:** unchanged. `penghou.mutationharness.tool` is not listed.
Nothing has been published.

---

## Attempts

| Run | Outcome |
|---|---|
| `49230267571` | HTTP 401, workflow mismatch (policy `Penghou` expects `publish.yml`) |
| `49284787092` | identical |
| `49286604687` | identical, after the propagation window |

The owner reported **editing** the existing `Penghou` policy rather than creating
a new one.

## Why editing cannot work

Microsoft's Trusted Publishing documentation is explicit that a policy is bound
to the **exact workflow filename**, and the documented failure mode for a renamed
workflow is "breaks publishing until the policy is updated" — where "updated"
means a policy naming the new file. The filename is part of the policy's
identity, not an editable field of an existing policy.

Three identical failures across a propagation window are consistent with that:
the binding never changed.

## Correct remediation

Create a **new** trusted-publishing policy on nuget.org:

| Field | Value |
|---|---|
| Repository Owner | `jenolaszlo-sketch` |
| Repository | `penghou` |
| Workflow File | `mutation-harness-publish.yml` |
| Environment | `nuget` |
| Package Owner | the same nuget.org account the `NUGET_USER` secret names |

The existing `Penghou` policy (bound to `publish.yml`) must be **left intact** —
the product-package publication workflow still depends on it.

## Alternative that unblocks without further nuget.org action

Route the harness publication through the existing `publish.yml` workflow so the
current policy matches immediately. Cost: it merges two publication paths with
different packages, versions and gates into a single workflow — the reason the
separate, manually gated harness path was created in the first place.

## Continuation

Once either is done, re-dispatching the same workflow with the same parameters
completes the bounded publication. The owner authorization for this exact
commit, version and artifact set stands; the release assets were verified by
hash on the hosted runner in every attempt.