# Domain Docs

How the engineering skills should consume this repo's domain documentation when exploring the codebase.

This repo has one glossary, and it is part of the spec: [spec/spec.md](../../spec/spec.md), section 0.1. There is no `GLOSSARY.md`, because a second copy could drift from the spec, and the spec wins over everything else (see CLAUDE.md).

## Before exploring, read these

- **Section 0 of `spec/spec.md`**: the glossary (0.1), the entities (0.2) and the rules that are always true (0.3).
- **`docs/adr/`**: read ADRs that touch the area you're about to work in.

If a skill would create `GLOSSARY.md` or `GLOSSARY-MAP.md`, it edits section 0.1 of the spec instead. A change to the spec is its own commit, made after the author agrees, and a change to what the app does goes in the spec's decision log.

## File structure

Single-context repo:

```
/
├── spec/spec.md        ← glossary in section 0.1
├── docs/adr/           ← one file per decision, see its README.md
└── src/
```

## Use the glossary's vocabulary

When your output names a domain concept (in an issue title, a refactor proposal, a hypothesis, a test name), use the term as defined in section 0.1. Don't drift to synonyms the glossary says to avoid, such as "meal" for a dish or a slot in code and in the spec.

If the concept you need isn't in the glossary yet, that's a signal: either you're inventing language the project doesn't use (reconsider) or there's a real gap (note it for `/domain-modeling`).

## Flag ADR conflicts

If your output contradicts an existing ADR, surface it explicitly rather than silently overriding:

> _Contradicts ADR 7 (Aspire locally, Compose in production), but worth reopening because…_
