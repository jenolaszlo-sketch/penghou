# Cross-Store Knowledge Projection

**Status:** Idea  
**Priority:** Unscheduled  
**Implementation commitment:** None

## Context

Penghou is accumulating multiple stores and artifact types with different responsibilities:

- Hongxian for durable evidence and history
- Cangjie / LatticeDBSharp for working memory
- MinigrafSharp for graph-oriented storage and relationships
- repository artifacts such as ADRs, specifications, implementation plans, reviews, evidence, roadmaps and research
- future runtime and delegation state from Zhinu, Qingniao, Hufu and related components

These stores should retain their existing ownership boundaries.

As the number of repositories and artifacts grows, however, agents need a way to retrieve knowledge across those boundaries without requiring direct knowledge of every underlying store.

## Idea

Introduce a derived, rebuildable knowledge projection across Penghou artifacts and stores.

The projection is not authoritative.

Authoritative systems remain responsible for their own facts. The knowledge projection provides a searchable representation optimized for agent retrieval.

Conceptually:

```text
Authoritative stores and artifacts
        |
        v
Knowledge projection
        |
        v
Search / graph / retrieval
        |
        v
MCP or equivalent interface
        |
        v
Agents / Marang
```

## Design principles

### 1. Derived, not authoritative

The projection must be rebuildable from its sources.

An agent finding information in the projection should be able to trace it back to the authoritative source.

The projection must never silently become the system of record.

### 2. Preserve provenance

Every projected fact or memory should retain enough information to identify its origin.

Possible metadata includes:

- source repository
- source artifact
- source location or identifier
- producing component
- timestamp
- evidence grade or confidence where applicable
- projection version

Retrieval should make provenance available to the consuming agent.

### 3. Supersede rather than overwrite

Knowledge changes.

When a decision, assumption or fact is replaced, the previous representation should normally remain available but be marked as superseded.

Example:

```text
Decision A
   |
   +-- superseded by --> Decision B
```

Current retrieval should prefer Decision B.

Historical or forensic queries should still be able to discover Decision A and understand why it was replaced.

Deletion should be an explicit operation rather than the normal mechanism for updating knowledge.

### 4. Separate current truth from historical knowledge

The projection should distinguish between:

- current
- superseded
- historical
- tentative
- rejected
- unresolved

An older artifact remaining searchable must not cause an agent to treat it as current truth.

### 5. Graph-aware retrieval

Some questions are relationship questions rather than similarity searches.

Examples:

- Which decision superseded this ADR?
- Which blocker prevents this milestone?
- Which evidence supports this claim?
- Which implementation plan implements this specification?
- Which component owns this responsibility?
- Which review rejected or accepted this evidence?

The projection should therefore support relationships between knowledge objects in addition to ordinary text retrieval.

### 6. Hybrid retrieval

Useful retrieval may eventually combine:

- exact/lexical search
- structured metadata
- graph traversal
- semantic/vector retrieval

No single retrieval mechanism should be assumed to be sufficient.

Vector embeddings should remain optional where simpler retrieval produces adequate results.

### 7. Authority remains external

Knowledge visibility and retrieval authorization should not depend solely on the projection database.

Hufu, or the appropriate authority layer, should determine whether an agent is allowed to retrieve the underlying information.

The projection may participate in enforcement, but it must not redefine authority ownership.

### 8. Agent-generated memory is a claim

If an LLM summarizes a conversation, artifact or collection of evidence into a memory, that memory is derived information.

It should retain references to its sources.

For important decisions and evidence, the generated memory should never replace the original artifact.

## Possible knowledge objects

The projection could eventually contain representations of:

- ADRs
- specifications
- implementation plans
- evidence
- independent reviews
- milestones
- work items
- blockers
- decisions
- research findings
- runtime evidence
- delegation outcomes
- authority decisions
- agent-generated summaries

This list is illustrative, not prescriptive.

## Example queries

The projection should eventually make questions like these easy:

> What decision replaced the original Gagamba authority model?

> What currently blocks WP04?

> Where was ownership of delegation-attempt to provider-operation binding decided?

> Which evidence supports the current Linux sandbox claim?

> Which ADRs and implementation plans are related to Biscuit delegation?

> What assumptions about this component have been superseded?

> Which current decisions depend on this research result?

## Non-goals

This idea does not propose:

- replacing Hongxian
- replacing Cangjie
- replacing MinigrafSharp
- consolidating all Penghou storage into one database
- allowing agents unrestricted access to every store
- adopting CortexDB or any other specific product
- implementing another memory database simply because one exists

## Inspiration

This idea was prompted by examining systems that combine agent memory, graph relationships, retrieval, provenance and supersession.

The useful ideas are architectural:

- supersession chains
- provenance-aware retrieval
- graph-assisted recall
- derived cross-store search

They can be implemented using existing Penghou components where appropriate.

## Possible future experiment

Before introducing a new subsystem, test the idea using a small number of repositories.

For example:

1. Select three Penghou repositories.
2. Project ADRs, evidence, reviews, plans and roadmap items.
3. Preserve provenance and supersession relationships.
4. Expose retrieval through a simple interface.
5. Define 10 to 20 cross-repository questions.
6. Measure whether retrieval reliably finds the authoritative artifacts.
7. Determine whether existing components are sufficient before introducing additional infrastructure.

## Open questions

- Which component should own the projection?
- Is MinigrafSharp sufficient for the graph side of the model?
- Should Cangjie own retrieval semantics or only working memory?
- How should Hongxian events become projection inputs?
- What should constitute a stable knowledge-object identity?
- How should supersession be represented across repositories?
- How should Hufu authorization be applied to projected information?
- How should projection freshness be exposed to agents?
- When should generated memories be persisted versus regenerated?
- How should contradictory sources be represented?

## Decision boundary

Do not implement this merely because the idea has been documented.

Revisit it when cross-repository knowledge retrieval becomes a measurable problem or when existing memory stores begin requiring duplicated indexing logic.