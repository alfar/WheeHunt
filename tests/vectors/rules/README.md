# Rules test vectors

Shared between the C# engine (xUnit, `RuleVectorTests`) and, later, the TypeScript fake engine (Vitest),
so the two cannot drift apart (design document, section 4.1). Each file is `{ "vectors": [ ... ] }`.

A vector has `name`, `ruleSet` (see `RuleParser.ParseRuleSet`), an optional `state`
(see `SessionStateJson`), and one of two shapes:

**handle** (default): `event` is a session event (`type`, `now`, optional `character`, ...). `expect` may hold:

| Key | Meaning |
|---|---|
| `fired` | ids of Interactions that ran, in order (exact list) |
| `blocked` | ids whose trigger matched but whose conditions failed, in order (exact list) |
| `values` | state values that must equal these (subset) |
| `holdings` | `{ holder: { item: count } }`; a count of 0 means "none" (subset) |
| `characterScenes`, `previousScenes` | subset |
| `reveals` | exact list of `{ kind, content?, seconds?, character? }` |
| `warnings` | number of warnings |

**inspect**: `"kind": "inspect"`, plus `character` and `now`. `expect.interactions` maps an Interaction id to
`{ "passed": bool, "failed": [kinds of the failed checks, in order] }`.

State value keys: `hunt/name`, `scene/<id>/name`, `character/<id>/name`, `item/<id>/name`, `puzzle/<id>/name`.
Holder keys: `character/<id>`, `scene/<id>`. Cooldown timestamps are ISO 8601 in the "O" format.
