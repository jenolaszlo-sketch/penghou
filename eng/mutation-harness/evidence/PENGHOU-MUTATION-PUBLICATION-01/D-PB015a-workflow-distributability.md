# D-PB015a: Reusable workflow distributability assessment

**Date:** 2026-12-13

An important distinction that affects the publication gate, recorded here
rather than discovered after publication:

**GitHub does not permit a `workflow_call` workflow to be referenced across
repositories unless the calling repository is in the same organisation or the
workflow is in a public repository referenced by SHA.** Penghou is
`visibility: public`, and the reusable workflow
`.github/workflows/mutation-qualification-reusable.yml` is tracked on
canonical `main`.

Consequences:

1. A downstream repository (including Andirit) can call
   `jenolaszlo-sketch/penghou/.github/workflows/mutation-qualification-reusable.yml@<ref>`
   **provided it references a resolvable ref** (a branch, a tag, or a commit
   SHA).
2. Referring to it by branch name means the downstream qualification depends on
   a moving target — a change to Penghou's `main` silently changes Andirit's
   qualification contract. That is unacceptable for an assurance boundary.
3. **Therefore the downstream reference must be an immutable tag or commit
   SHA**, and that is exactly what the charter's "immutable release
   references" requirement is for.

**What is missing before downstream use:** a **git tag** on the canonical
commit, which does not currently exist for the harness. `v0.1.0-preview.1` in
this repository points at an unrelated historical commit and cannot be reused.

Creating a tag is a release act. It is deliberately **not** performed here: the
charter withholds release activation pending owner authorisation, and a tag is
the immutable reference the downstream adoption will depend on. It is listed
as the first item of the publication authorization request.