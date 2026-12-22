# WheeHunts - Design Document

Status: draft v0.3 (2026-12-09). Supersedes v0.1, which modelled a hunt as a linear graph of steps with unlock keys. Three years of existing hunts (2021-2024) showed that was too narrow; see section 3 and the worked examples in Appendix A.

**v0.3 is the hunt-first change** (decided 2026-12-09, built in the milestones listed under phase 7a in section 11). Casual use is one hunt, built and played once, so the author now edits a **Hunt** directly, and a **Blueprint** is a reusable fragment lifted from a hunt. Image slots are gone: an empty image is simply "still to do". Joining is one scan of a QR code. Sections 3.1, 3.6, 3.7, 4.2, 6, 7.2, 9 and 11 describe the new model; text elsewhere that still speaks of a Hunt as a realisation of a Blueprint, of slots, or of joining before entering a scene is superseded. Where a part is not built yet, it says **(planned)**.

## 1. Vision

WheeHunts helps parents create treasure hunts that mix **real-world physical activity** with small **online puzzles**. It is a digital coordinator and physical-activity designer, **not another phone game**. The phone is a key, a clue holder and a validator. The fun is in finding, unlocking, assembling and exploring: small padlocks beat typing four digits into a box.

Primary audience: parents. Event organisers and professional creators are out of scope for now; the data model should not mention them.

Guiding principles:

- The physical experience is central. Padlocks, hidden objects, printed inlays, chessboards, shadows and jigsaw pieces are first-class concepts, not decoration.
- Work with things parents already own. Selling kits is not a priority.
- Support all ambition levels without intimidating the basic user: ready-made hunt, combine blueprints, design your own, and (eventually) build your own mechanics. A simple hunt must stay simple.
- Adults play alongside children and act as the referee. There is no live parent dashboard or remote control. Help for the parent comes as a **run book** (section 7.5).
- AI is optional assistance. Its output is ordinary editable content, and the core never depends on it.
- A useful product matters more than maximum commercial potential.
- Players are anonymous. No personal data about children is collected.

## 2. Scope

### In scope for v1
- Author accounts (email, display name and password; see section 4), private blueprints, copy-as-template.
- The core model of section 3: Scenes, Connections, Items, Characters, Puzzles, State, and Interactions as declarative JSON rules, evaluated on the server.
- Shared Sessions: several phones join one play-through and see the same State. Characters are plain labels with content variants (no abilities system yet).
- Secrets: QR entry, code word, fragmented QR.
- Puzzle type registry (built in).
- Material catalogue and physical recipes (file-based).
- Generated documents: printable QR cards and fragment sheets, **setup manual**, **run book**, reset checklist.
- Danish UI first, i18n from day one.

### Deferred
- Visual rule editor (rules are written as JSON/YAML at first; blueprints and the linear editor carry them).
- Character abilities and a full world simulation like the 2024 dungeon (the model allows it; the first release need not expose it).
- Real-time push (start with polling; see section 4).
- Difficulty and duration estimator (reserve fields only).
- AI assistance.
- Public gallery, publishing, licensing, remix permissions.
- Third-party puzzle types (design the contract for it now, do not expose it).
- Billing and plans. Until then, at most an external "pay what you think it's worth" link; the app handles no payments.
- GPS verification (opt-in, not stored, if ever).

## 3. Core domain model

### 3.1 Hunt, Blueprint, Session (hunt-first, decided 2026-12-09)

Both Hunt and Blueprint are a **Plan**: scenes, connections, roles, items, State and rules (everything in 3.2). They differ in what they are for.

| Level | What it is | Holds | Shareable? |
|---|---|---|---|
| **Hunt** | The game the author builds and plays at home. This is what you normally edit. | A Plan, plus entry points (the QR cards), photos, the values of Secrets (such as the padlock code), setup progress. May be saved unfinished. | No. Private to the parent. |
| **Blueprint** | A reusable fragment: some scenes with the items, roles and rules they need. Lifted from a hunt, or built and edited on its own. | A Plan, never checked for completeness (an image block may be empty). No private photos. | Yes, later (section 9). |
| **Session** | One play-through of a Hunt. | A snapshot of the hunt, shared State, device tokens, progress. No personal data. | No. |

Consequences:
- **Lift and add, always by copy.** *Lifting* a selection of scenes from a hunt makes a Blueprint (private photos are cleared; scenes, the connections between them, the items and roles they use, and the rules that mention only them are kept; rules that point outside the selection are dropped and reported). *Adding* a Blueprint to a hunt copies it in with every id made unique and the rules rewritten to match, so the same Blueprint can be added more than once. Added scenes arrive unconnected, and the author connects them. Nothing links a hunt back to its Blueprint, except lineage (3.2), which a hunt records only when it starts from a Blueprint (it was empty when the Blueprint arrived); later additions are not tracked. A suffix (`key` becomes `key-2`) is given to any block, item, role, rule or hunt-level state id that the hunt already uses, so two copies never share a hunt flag or an item; the default role `team` is never renamed. Lifting also leaves out each scene's place (the name of a room in a home). Both are built: the domain in `PlanFragments.Select`/`LiftSelection.ToBlueprint` and `Plan.AddFragment`, the API as `POST /api/hunts/{id}/lift` and `POST /api/hunts/{id}/blueprints`, and the editor as the Share dialog (lift picks scenes from a checklist) and the Blueprints dialog (add, and merge into a scene), plus a "start from" choice when making a hunt.

**Editor layout (decided 2026-12-13).** One full-width screen for hunts and blueprints alike: a top bar, a tree on the left (the plan as root, then Scenes, Characters, Items, Rules and Connections), the scene map always in the centre, and a panel on the right that shows whatever is selected and is closed when nothing is. The root shows the hunt or blueprint settings. Characters, items, rules and connections are edited in that panel (it may widen for rules); they have no view in the centre. Scene layout stays automatic. A scene's start state is a button ("make this the start scene"), not a toggle. Scenes that are not connected are not an error: players may visit them at any time, and the map shows them as "free to visit". Issue dots on tree nodes and map cards come from the validator; the panel lists what is wrong with the selected object. The top bar has **Check** (the to-do list), **Play** (hunts only: start code and its limit, games, and a Printables tab with every printable as a card you click; the old print index page is gone), **Share** (a hunt: lift scenes into a blueprint; a blueprint: make it public or private and set its details, with a lock or globe on the button) and a **Blueprints** button next to "New scene" (add a blueprint as new scenes, or merge one scene into the selected scene). A scene's content is edited on its own page with its own tree (blocks, setup sections), a phone preview and a panel; the "show only when" condition reads as a sentence and opens the condition editor when clicked. Mock-ups: `docs/mockups/hunt-editor.html` and `docs/mockups/scene-editor.html`.
- **Incomplete is allowed, and listed.** A hunt can be saved with an empty image block or a code word that has no answer yet. The Hunt validator lists every such field as something still to do, and a game cannot be started from the QR code while the list is not empty. A Blueprint never complains.
- Several Sessions can run on one Hunt, with a reset between them. The reset checklist belongs to the Hunt.
- Secrets get their values on the Hunt, so a parent can randomise codes per Hunt.
- Validation happens on one validator with two modes (3.6): the logic checks run for both kinds, the completeness checks for hunts only.
- A Hunt that began as a copy of a Blueprint is no longer tied to it: editing the hunt never changes the Blueprint, and the other way round.

### 3.2 Blueprint entities

| Concept | Description |
|---|---|
| **Scene** | A location or situation in the story. Has a `medium`: `virtual` (a page on the phone), `physical` (a real-world setup, unobserved by the system) or `hybrid`. May have a real-world place. A scene can be tiny (a resource node that says "you got 2 logs" or "come back in 87 seconds"). |
| **Connection** | A traversable link between Scenes. In the real world it means "scanning B's QR right after A is allowed". Enforcement is optional per Connection (the 2024 "wrong way" lock). A physical Scene's outgoing Connections are guarded by a Secret. |
| **Item** | Something a Character can possess. May have a physical twin (a real key or card). |
| **Character** | A role a player can take. Has State (including an inventory of Items). Characters can have content variants per Scene. Switching Character needs no login. |
| **Puzzle** | A challenge with an outcome (a list of Effects). An instance of a puzzle type from the registry (section 5). A Puzzle can have preconditions, so what the old model called a prop (a locked door, an altar that needs an item) is just a Puzzle. |
| **State** | A named, typed piece of state, attachable to Hunt-level, Scene, Item, Character or Puzzle. Declared in the Blueprint (name, type, default); its values live in the Session. |
| **Interaction** | An action that changes the world: Trigger + Conditions + Effects (3.3). |
| **Entry point** | A QR code or URL that targets a **Scene** (a unique, unguessable token, never a sequential ID). One Scene can have several; a QR on a physical object still targets a Scene. |
| **Secret** | A value players get from the physical world and present to the system. See 3.4. |
| **Clue** | Content that points the players onward. Has a **delivery channel** (screen, printed, audio, object) and **assets** (image, PDF, audio file). |
| **Physical thing** | The spec of something the parent prepares: material, instructions, start state, the Secret it yields, printables, tools, prep time, reset steps. No State, Triggers or Effects: the system cannot observe it. In the model it is a Scene's **setup blocks** (7.2). See section 7. |
| **Template** | A Blueprint is the template: a fragment with some fields left empty. There are no separate Slots; an empty field is reported by the Hunt validator once the fragment is in a hunt. See section 6. |
| **Lineage** | Provenance on every copy: `sourceBlueprintId`, `sourceAuthorId`, copy chain, nullable `license`. |

Reserved metadata on Scenes and Puzzles (all optional): `assumedKnowledge` ("must recognise this melody", "can read chess notation"), difficulty knobs, time estimates. The piano/"Never Gonna Give You Up" miscalculation is the motivating case.

### 3.3 Interactions: triggers, conditions, effects

An Interaction is declarative JSON stored as `jsonb` and **evaluated on the server**. The player app only ever receives the resolved view of a Scene (what is visible and what actions are available), never the rules or the answers.

**Triggers:** scene opened; puzzle solved; item used on a Puzzle or Scene; code entered; a time event.

**Conditions** (combinable with and/or/not):
- a State has a value; an Item is held (by the current Character, or lying at this Scene)
- a Character attribute matches
- the previous Scene was X (arrival via a Connection)
- a Character is at a Scene (`characterAt`: a named role, or with no role any *other* role; the Scene defaults to the current one). With `current: true` the role must also be the acting one, and with no role named it means "I am at that Scene"
- the acting Character is a given role (`isCharacter`), for example to show a block to one role only
- a date window (`not-before`, `not-after`), or time since an earlier event (cooldown)
- a Secret has been presented

**Effects:**
- set or change State
- grant, consume, move or create an Item
- move a Character
- reveal content (text, image, letter fragment, a QR shown on screen for N seconds, free text for the outside world, ciphertext for the next puzzle)
- start a cooldown

Simple hunts never see this. A linear hunt is a chain of Scenes and Connections, and the editor generates one State flag per step and the matching Interactions. Blueprints carry their rules the same way.

### 3.4 Secrets: how the physical world talks to the system

The system only learns something when players present a Secret. All the 2021-2024 "technical confirmations" fit these forms:

| Form | What the players do | Notes |
|---|---|---|
| **QR entry** | Scan a QR that is the Entry point of the next Scene | The QR *is* the proof. The most common form. |
| **Code word / number** | Type it into a Puzzle | Normalised for case, whitespace and diacritics; Danish letters handled explicitly. Padlock combinations and derived passwords (for example from a micro-computer) are code words. |
| **QR fragments** | Assemble printed jigsaw pieces (one per location) into a QR and scan it | The platform splits one QR into N error-tolerant parts and generates the sheets. Always offer a typed fallback code. |
| **Combination** | Scan a QR, then enter a code word in that Scene; or hold several parts | "Has all N parts" is a State condition. |
| **Collected letters** | Gather one letter per Scene, then type the word they form | Generalises "collect N parts" (the calendar's 24 letters, the SNACK step). |

A Secret is defined once. The physical side produces it, the virtual side consumes it, and its value is set on the Hunt. Changing a lock code in one place updates the answer and the manuals.

### 3.5 Physical Scenes are unobserved

A physical Scene (the piano, the padlocked CD cover, the Lego shadows) cannot report anything. The flow is therefore one continuous path: virtual Scene -> clue -> physical Scene -> Secret -> next virtual Scene, and the only observation points are the Secret presentations. The same path becomes the order of the run book.

Clues can be delivered by something physical: print, an audio recording on a CD, a hint on the side of a cover. The author attaches the assets and chooses the channel; the manuals list what has to be produced.

### 3.6 Validation

- **Plan validator (built, hunt-first milestone 1):** one validator for both kinds. The **logic checks** run for hunts and blueprints: for the linear and generated subset, check every Scene reachable, no dead ends, every Secret has a producer and a consumer, every merge satisfiable. For free-form rules the validator can only warn: reachability in general needs a state-space search. Do a bounded search where the state space is small.
- **Completeness checks, hunts only:** every block type says which of its required fields are empty (`Missing`: the image of an `image` block or a `hint-card` that has an image slot, the answer of a `code-word`, the message of a `morse-lamp`), and each empty field is one `hunt.field.missing` issue naming the block, scene and field, so the editor can jump to it. When several roles can be picked at the start, the start scene must hold a `character-picker` block (`hunt.start.no-role-picker`). Starting a game from the QR code is refused while there are any. Still to come: every Secret has a value; every Entry point printed and verified; the setup manual fully ticked.
- **"Why is this locked?" inspector:** an author/debug view that shows which Conditions failed in a given Session state. Also available in Storybook.

### 3.7 Play: Hunts, Sessions and what a phone sees (decided in phase 3)

- **A Scene's layout is an ordered list of content blocks, and a block is a puzzle-type instance.** `text` and `image` are display types (section 5), `code-word` is an interactive one. There is no separate "static content" concept: a text block is a display puzzle that shows its text. A block may carry a `visibleWhen` condition (the same conditions as rules). Block ids are unique across the Blueprint and double as puzzle ids in rules and State (`puzzle/<id>/solved`). Scene titles, descriptions and places are for authors only; players see blocks.
  **Containers** (decided in foundation M2): a block of a layout type (`box` with areas `default` and `output`, `columns` with `left` and `right`) holds more blocks in `children`, grouped by area: `{ "id": "c", "type": "columns", "config": {}, "children": { "left": [ ... ], "right": [ ... ] } }`. Nesting is at most 6 levels (a top-level block is level 1; `BlockParser.MaxDepth`, mirrored by `maxDepth` in the editor), columns do not nest in columns, and the 50-block limit counts the blocks inside containers. Ids stay unique across the whole Blueprint, children included. A hidden container hides everything inside it, and a puzzle inside one cannot be answered while it is hidden (the answer is the same as for a block that is not there). `box` has a `style` (`plain`, `card`, `machine`); `machine` is the grey box with the slit from the 2021 pages, so that theme is a box style for now, not yet a Blueprint-wide theme. **Box output (decided after M5):** the `output` area holds what the box hands out. The server sends it like any area, with the blocks that fail `visibleWhen` left out, so an area with nothing visible arrives empty; the player draws it only when it is not empty, and the style decides where: a paper strip hanging out of the slit for `machine`, a block below the content after a dashed tear line for `plain` and `card`. A visible block that shows nothing by itself (an empty `inventory`) still counts as content; the server does not prune such boxes. `divider` is a plain line.
- **Items and status blocks (decided in foundation M3).** A Blueprint defines its items (`ItemDefinition`: id, name, description, icon; at most 100) and sets them with `PUT /items`. The icon is a `MediaReference`, so it can be a public image, an address, a sprite cell, or empty until the author picks a photo of the real object (in a hunt, a private photo). Rules keep referring to items by id and may use ids that are not defined: such an item shows its id as its name. Item ids may use letters of any language (rules already use "nøgle"). The Session snapshot carries the definitions, so editing them never changes a game in progress. The player screen has no fixed chrome: who you are, the role picker, what you carry and what lies in the scene are ordinary display blocks (`current-character`, `character-picker`, `inventory`, `room-items`) that the plan places and can hide with `visibleWhen`. They show the game for the phone that asks, built on the server from the Session (a phone never sees another Character's inventory). **Where items start:** an item definition has an optional `start` list of places, each `{ "scene": "<id>", "count": n }` (the floor of that scene) or `{ "character": "<id>", "count": n }` (that role's inventory; `team` when the plan has no roles), at most 20 per item and each place at most once. `PUT /items` rejects a place that is not a scene or role of the plan, removing a scene or replacing the roles drops the places that no longer exist, and a new Session applies the places to its starting state. Rules can still hand items out with `createItem` and `grantItem`. **Swapping roles:** a phone that already plays a role may only take a role that is in the same scene, because every role keeps its own location and taking one elsewhere would move the phone. A role that has not been anywhere yet counts as being in the start scene (the same rule that lets any role enter it freely). The server refuses it with `play.character.elsewhere`, and the `character-picker` block lists only the roles that can be swapped to. A phone with no role yet may take the roles that do not start in a scene and are in the start scene (see "one scan to play" below). **Where roles start:** a role may have a `startScene`; it is placed there when the Session starts (without firing `sceneOpened` rules) and cannot be picked at the start, because a phone with no role may only take roles without a start scene (`play.character.elsewhere` otherwise). `PUT /characters` rejects a start scene that is not a scene of the plan, and removing a scene makes the roles that started in it start nowhere. A phone starts as the one role it can pick when there is exactly one. When there is none to pick (no roles, or every role starts in a scene) it plays the **default role**, the implicit `team` ("Holdet"), until it swaps to a real role through a `character-picker` in a scene it has opened: the default role is placed like any role, so the picker lists the roles that start in that scene. The default role can carry items, so a team can share an inventory; because every phone on it shares that inventory and nobody can go back to it, a phone that swaps out of it puts everything the team carried on the floor of the team's scene first (for every phone still on it too), and the new role starts from its own inventory. The default role is never offered as a choice and nobody can go back to it; `team` is reserved and cannot be the id of a role, and items may start with `team` only while it exists. `PlayerView.characters` is the list of roles a phone with no role may pick. A new scene starts empty. Nothing is left outside the blocks: a phone with no role yet sees the start scene, and its `character-picker` block asks who to be (the block shows a plain "who do you want to be?" with large buttons while the phone has no role, and "change role" afterwards).
- **Items live in Holders.** An inventory belongs to a Character or to a Scene (items lying on its floor), and the engine already treats both the same. Players *take* and *drop* items between the two and *use* them on a Scene or puzzle (which fires `itemUsed` rules). A Blueprint that wants a shared inventory declares a single Character such as "the team". A Blueprint with no Characters gets that implicit team Character automatically.
- **Hunt** = the Plan the author builds and plays (3.1). It holds one entry point (a 128-bit random token) per Scene, and its own start token (below). Tokens belong to the Hunt, not to a play-through, so printed cards survive a reset. Syncing adds cards for new Scenes and never changes an existing token.
- **Session** = one play-through. It pins a snapshot of the Hunt when it starts, so editing the hunt never changes a game in progress. It has a six-character join code. Everything players do runs on the server through the rules engine against the shared State.
- **One scan to play (decided 2026-12-09, built: `Session.Arrive`, `Session.ChooseCharacter(device, id, now)`, `Hunt.StartFromCode`, `POST /api/play/start` and `/api/play/join`, the QR codes in the editor and the `?s=` / `?j=` flow in the player).** There are two hunt-level QR codes, and each lands the phone in the hunt's start scene with no separate join step. **New session** (one per hunt, printed once, e.g. at the start): scanning it creates a Session and puts the phone in the start scene; it is the right choice for a hunt played by one phone or one family at a time. **Join** (one per running Session, shown on screen by the parent as today): scanning it joins that Session and puts the phone in the start scene. In a hunt with several roles the start scene holds a `character-picker` block, so a late joiner chooses a role there; a phone with no role yet sees the start scene (and that picker, which lists the roles it may take) without having entered it, and enters it as the role it chooses, which runs the rules of that scene opening. **A role that has moved to another scene is not on offer in the start scene** and cannot be chosen there (`play.character.elsewhere`): it has to be brought back to the start scene first, where it can be handed over to another phone. **A role that has not been anywhere yet counts as being in the start scene**, so a phone standing in the start scene can swap to it; that is how one player hands a role over and takes a third, new one. Not every scene has a picker, so finding a role in another scene and bringing it back is part of the game. Taking a role that has not been anywhere enters the start scene as that role. The exceptions are the shared default role and a hunt's only pickable role: a phone is given those rather than choosing them, so a late phone is with the team wherever it is, and the start scene does not open a second time. Scene cards (`?c=`) are still the way to move between scenes during a game and need a game: a phone with no session that scans one is told to scan the start or join code. The typed join code stays as a fallback. The author decides which of the two codes to print for the kind of hunt it is. **Scanning the start code again:** a phone with no game starts a new one; a phone that already has a game and scans the start code of the *same* hunt is asked whether to continue or start a new game (`POST /api/play/start/match` answers only yes or no, needs the phone's device token and starts nothing, so a code cannot be used to learn which hunt it belongs to); a code for another hunt just starts a new game. A join code always replaces the phone's game, without asking. A start code replaced in the editor no longer matches, so a phone scanning the new one starts fresh. The start card prints only the QR: the start token is a long secret with no typed fallback.
- **Limits on anonymous starts (built: `Hunt.MaxActiveSessions`, `play.start.limit`, `IdleSessionSweeper`).** Anyone holding the *new session* code can create a game, so a Hunt has a cap on active Sessions (default 5), the start endpoint is rate limited like join, and a Session that has been idle for a set time (default 12 hours) ends itself, which also covers the clean-up of old Sessions. Starting is refused with a stable code while the hunt is unfinished (3.6). The author's own test run from the editor is not blocked by the unfinished list.
- **Phones** receive a random device token when they join or start (sent as `Authorization: Device <token>`); only its hash is stored. A phone plays a Character; phones playing the same Character share an inventory. Nothing personal is stored.
- **Reveals are kept in a journal in the Session**, so every phone can see them and a collected letter is still there later. A reveal is seen by the Character who caused it unless the rule names another.
- **Sync:** a phone polls `GET /api/play/session`. The ETag is a hash of the response body, so it stays correct for things that change with the clock (cooldowns, date windows). Writes use the Session `version` as an optimistic concurrency token; the server replays a losing action on the fresh state, so phones never see a conflict unless the game is genuinely contended.
- **Locked connections (decided in foundation M4).** A Scene with at least one *enforced* Connection pointing at it can only be entered from a Scene that has a Connection to it; any other way in is refused with `play.scene.not-reachable`. An enforced Connection may carry `unlockWhen`, a condition in the rules language (needs `enforced`, saved with the connection and read back with the plan); while it does not hold, the way is refused with `play.scene.locked`, and the phone is told only that, never the rule. Always open: the Scene the Character is already in, the game's start Scene for a Character that has not been anywhere, and any Scene nothing enforced points at. Rules that move a Character (`moveCharacter`) are not checked, and neither is a role that starts in a Scene. Each Character has its own position, so one role cannot use the way another has opened. The Connections are part of the Session snapshot, so editing them never changes a game in progress (a game from before this has none and is not gated). `Session.InspectScene` answers open, not reachable or locked, with an explanation of the failed checks for the author ("why is this locked?"); the explanation is never sent to a phone. Turning enforcement off drops the condition.
- **Validators (decided in foundation M4).** `BlueprintValidator` (since hunt-first milestone 1 it is `PlanValidator`, which also serves hunts; see 3.6) reports: no scenes or no start scene; a gated Scene that no always-open Scene can lead to (`scene.unreachable`); an enforced connection whose condition nothing in the plan can ever make true (`connection.lock.unsatisfiable`: a state no rule sets to that value, an item nothing creates, grants, moves or starts with, a puzzle that does not exist, and `all`/`any` of those); and an item used by rules or a lock that is not defined (`item.unknown`). It only warns about what it is sure of, since rules can do almost anything; a state that rules add to (`changeState`) or any condition it cannot judge counts as possible. The server sends stable codes and ids and the editor words them in both languages. The slot check (`hunt.slot.missing`) is gone with slots; its place is taken by the completeness checks of 3.6.
- **Not done yet:** a scheduler for time events and throttling of repeated wrong answers on one phone. (Old Sessions are cleaned up: an idle one ends itself.)

## 4. Architecture

- **Backend:** .NET 10, ASP.NET Core Web API, EF Core. Database: PostgreSQL (Npgsql). `jsonb` for Blueprint content (rules, puzzle config) and Session State. Blob/file storage for images and audio (local disk, then object storage).
- **Bounded contexts:** author accounts and sign-in live in a separate **Access** context (`Access.Domain`, `Access.Infrastructure`, `Access.Api`) with its own database schema and migrations, mounted into the single `WheeHunts.Api` host. The contexts share nothing but the signed-in user's id (a GUID claim). A separate host project is not needed while there are only two contexts; if a third appears, moving `Program.cs` into a `Host.Api` project is a small change. Sign-in is email + password with a cookie; email verification and password reset need an email sender and are not built yet.
- **Session state and sync:** Session State is server-side. Phones poll with an ETag/last-modified header (the approach the 2024 game used) and write with optimistic concurrency (a version number per Session). SignalR push can come later without changing the model.
- **Frontend (React + TypeScript), two apps in one repo:**
  - **Author app:** simple mode (slots + checklist) and advanced mode (scene graph canvas, puzzle forms, rule JSON editor).
  - **Player app:** minimal mobile page, small bundle, no login.
  - A small **parent view** (setup manual and run book) built on the same API.
- **Printables and documents:** server-side PDF generation (QR cards, fragment sheets, setup manual, run book, reset checklist).
- **Catalogue:** JSON files in the repo (`/catalogue/materials`, later `/catalogue/alphabets`), loaded and validated at startup. A materials file is an array of materials. Recipes are no longer files: they are public Blueprints in the database (7.2). No admin UI until the catalogue is large.
- **Hosting:** one small VM or App Service, cheap and simple, on a subdomain of whee.dk (for example hunts.whee.dk). MonsterASP with MSSQL was considered; Postgres is the decision, and the domain code stays provider-neutral so this can change.
- **i18n:** all UI strings and catalogue text keyed; Danish (`da`) is the default locale, English added later. Blueprint content is free text in any language. Internal model names are English; the Danish UI can use its own words.
- **Privacy:** players get an anonymous device token and a Session code only. Author accounts hold an email address (never shown to others), a display name (shown next to an author's blueprints) and a password hash. Aggregate anonymous events may be added later for estimation. No IPs tied to sessions in long-term logs.

### Repository layout (target)
The repo already has `WheeHunts.sln` and `WheeHunts.Domain`. The structure below is a target; folders can be moved as we scaffold.
```
/docs
/src
  /WheeHunts.Api          ASP.NET Core API
  /WheeHunts.Domain       Blueprint model, rules engine, Secret logic, validation
  /WheeHunts.Printing     QR + PDF generation
  /WheeHunts.UI/wheehunts-editor   React author app (built)
  /WheeHunts.UI/wheehunts-player   React player app (built)
  /web/puzzles            puzzle type packages (TS/JS), only once the two apps really share code
/catalogue
  /materials  /alphabets      (recipes and ready-made blueprints are public blueprints in the database, see 7.2)
/tests
/reference                your 2021-2024 hunts, kept out of the build
```

### 4.1 Tooling and testing (decided)

| Area | Choice |
|---|---|
| Backend | .NET 10, ASP.NET Core, EF Core with PostgreSQL |
| Backend tests | xUnit; domain and puzzle logic as plain unit tests; API and EF tests against a real Postgres (Testcontainers or a CI service container) |
| Frontend | React + TypeScript, Vite |
| Frontend tests | Storybook (primary), Vitest for logic, Storybook interaction tests (`play` functions) |
| Source control / CI | GitHub, GitHub Actions: `dotnet test`, TypeScript typecheck, Vitest, Storybook build |
| Local dev | local PostgreSQL (already running) or `docker compose`; connection strings and secrets via user-secrets or environment variables, never committed |

**Every puzzle must be playable in Storybook.** This shapes the puzzle type design:

- A puzzle's player component is a **pure view**: it receives `view` and an `onAttempt(input)` callback and holds no knowledge of the server.
- ~~Each puzzle type ships a small **fake engine** (TypeScript) that implements `begin`/`attempt` for Storybook.~~ **Decided against for now (phase 7):** a TypeScript copy of the engine is too much to build and keep in step just for Storybook. A block story renders the view from static fixture data, and an interactive block gets a canned attempt result (always wrong, always solved, offline). A whole game is tried against the real API. If a puzzle with several rounds (`sequence-memory`, `wire-cut`) turns out to be hard to review this way, revisit it for those types only.
- Stories expose the **difficulty knobs as controls**.
- The real engine is C# (server-side). To stop the two drifting apart, each puzzle type has **shared test vectors** (JSON: config, attempts, expected status/feedback/effects). xUnit runs them against the C# engine; Vitest would run them against a TypeScript fake engine, which is not built (see above), so only the C# side runs the vectors for now.
- The same goes for rules: Interaction test vectors run in both worlds so Storybook can show a Scene resolving against a given Session state.
- The author editor form and the printable companion (booklet/manual preview) also get stories.
- A "playground" story for each puzzle type can show the physical companion next to the online puzzle.

### 4.2 Media: images and files (context built; no other context uses it yet)

**Status:** `Media.Domain`, `Media.Infrastructure` and `Media.Api` exist with upload, `thumb` and `display` variants (always WebP, via SkiaSharp), public and private visibility, signed addresses and the sweep; see README "Media". In WheeHunts the `image` block, the `hint-card` block and the `image` setup block take a `mediaId`; saving refuses an image the plan may not use (a blueprint: public only; a hunt: public, or its owner's private ones; another author's private image and a missing one give the same error, so ids cannot be probed), the player view carries each image's address (signed for a private one), and the sweep asks the host which images are still referenced. Not done: `MediaId` on Recipe, Material and the author profile, Hunt photos (6b, the first private images), and an editor upload UI and image preview in the editor and the printed documents. Hosting is Windows (IIS); a move to Linux would need the SkiaSharp Linux native package.

Scenes, recipes, materials, characters, items, author avatars and (phase 6b) Hunt photos all need images. Instead of each context storing files itself, a third bounded context, **Media** (`Media.Domain`, `Media.Infrastructure`, `Media.Api`), owns every uploaded file. It follows the Access pattern: its own schema (`media`) and migration history, mounted into the `WheeHunts.Api` host, and it depends on nothing from WheeHunts. The contexts share only ids: the user GUID (owner) and an asset GUID.

**Decisions**

- **Other contexts store a `MediaId` (GUID), never a URL.** The URL is resolved at the edge (API response, printable). This lets storage move from local disk to object storage or a CDN without a data migration, and lets Media apply access rules per request.
- **Assets are immutable.** Replacing an image creates a new asset and the owner re-points its reference. Copy-as-template (section 9) can then share an asset between the original and the copy without either author being able to change or delete it under the other.
- **Visibility is `public` or `private`, and nothing finer.** `public` (Blueprint content, avatars): anyone may fetch. `private` (Hunt photos): served only to the owner (cookie) or to a request carrying a valid **signature**. Hunt photos are never `public`, which keeps the rule in section 9 that photos and places do not leak.
- **The referencing context grants access; Media only verifies it.** Who may see a Hunt photo depends on the Hunt and Session state, which Media does not know, and players are anonymous (no cookie). So when WheeHunts builds a player view, it asks Media for a short-lived signed URL (`IMediaService.GetUrlsAsync`; the signature is an HMAC over asset id, variant and expiry) for each image the player may see *right now*, and puts only that in the view. Media checks signature and expiry and knows nothing about Sessions, so the dependency stays WheeHunts to Media. The URL is minted only when the engine reveals the image, so a rescue-ladder photo cannot be fetched before its step. (This is for private images, that is Hunt photos. A Blueprint's images are public and its content is shareable anyway, so for those the phone is simply not told the address before the reveal, and the file is not secret.) Expiry is about an hour and rounded to the hour so the URL is stable within the window and the browser can cache it. A URL can be forwarded while valid; the impact is a spoiler photo, which we accept.
- **The sweep asks the host what is in use; there is no reference count.** Media does not track who uses an asset. A background sweep looks at assets older than 24 hours and asks the host, through `IMediaReferences` (declared in `Media.Domain`, implemented in `WheeHunts.Api`), which of them are still referenced; it deletes the rest, checking each one again just before deleting it. The host answers by searching the stored block JSON (a Scene's blocks and setup blocks, and the content copy a running Session plays), so a copied Blueprint or a game in progress keeps its images with no extra code, and no count can drift or miss an update path. (A claim count was designed first and dropped: images are referenced from JSON edited through many endpoints and copied into Sessions, and a save in WheeHunts and a claim in Media cannot be one transaction.) Without the sweep, abandoned uploads and replaced images would leak files. A new place that stores an image id must be added to the host's query, or its images will be swept.
- **Process on upload.** Validate the real content type (not just the extension or header) against an allow-list (JPEG, PNG, WebP; SVG is excluded because it can carry script), enforce a size limit, decode and **re-encode**, and **strip all metadata**. Phone photos carry GPS coordinates, which would break the privacy rule about children and homes. Generate the variants the UI needs (for example thumbnail and display size) so no page loads a full-size original.
- **Storage behind `IBlobStore`.** First implementation is local disk, keyed by asset id; object storage later. The database holds metadata only: id, owner, content type, size, content hash, visibility, dimensions, created. An asset row is never updated, only inserted and deleted.
- **Audio and PDFs** (section 3.2 mentions audio and PDF clue assets) use the same context later. Only images are in the first slice.

**API sketch**

| Endpoint | Who | Notes |
|---|---|---|
| `POST /api/media` | signed-in author | multipart upload; returns the asset id; rate and size limited |
| `GET /api/media/{id}/{variant}` | by visibility | `public`: anyone, long cache headers (immutable). `private`: the owner, or a request with a valid `exp` and `sig` query; `Cache-Control: private` |
| `DELETE /api/media/{id}` | owner | refused with 409 while the host reports the asset as referenced |

`GetUrlsAsync`, `FilterPublicAsync` and the sweep are internal calls (`IMediaService` in `Media.Domain`), not HTTP endpoints. A context that stores shareable content checks, through `FilterPublicAsync`, that every image it is given is public before it stores it, so a private image can never end up in content that others may copy.

**What this adds to other contexts**

- WheeHunts: a Scene has **no image field of its own**. An image is a block on the Scene: the existing display types `image` and `hint-card` (and the `image` setup block) take a **`MediaReference`** (see the end of this list): one value type that is an uploaded asset (`mediaId`), an external https address (`url`), one cell of a sprite sheet, or empty (`none`, still to be chosen). Recipes and Materials, and later Characters and Items, may get an optional `MediaId?`. **A Blueprint may only use public images; a Hunt may use public images and its owner's own private ones** (hunt-first, planned in the API layer: the host's image check depends on whether the plan is a Hunt or a Blueprint; until then it applies the public-only rule to both). A Blueprint is shareable and holds no personal photos, so lifting scenes from a hunt clears the private images (3.1). When blocks are saved, every image id must exist and be allowed for that kind of plan; whoever uploaded a public one does not matter, so a copy of a Blueprint keeps the original's images and a block can move between scenes. A missing image and a private one are refused with the same error (`blueprint.media.unavailable`), so ids cannot be probed. Uploads default to `private`, so the editor must upload Blueprint images with `visibility=public`. An image cannot be changed from private to public later (assets are immutable); upload it again.
- **Signing happens in the API layer, not the domain.** `BlockType.View` (the registry is `BlockTypes`; "puzzle" now only means a block with `Interactive == true`) stays pure and synchronous and puts the `mediaId` in the block content. The play endpoint then walks the player view, and replaces every `mediaId` with a `url` from `IMediaService.GetUrlAsync` (signed for private assets). Only blocks that pass `visibleWhen` are in the view, so a hidden block never gets a URL, and the player app needs no change because it already draws `url`.
- Access: optional avatar `MediaId?` on the author profile.
- **`MediaReference` (built, phase 7 / M1).** Every image in a block (and later in an item icon) is one JSON value with a `kind`: `{"kind":"asset","mediaId":"..."}`, `{"kind":"url","url":"https://..."}`, `{"kind":"sprite","sheet":<asset or url>,"columns":4,"rows":4,"index":5}` (cells numbered from the top left, row by row; the player draws it with CSS) or `{"kind":"none"}`, an image still to be chosen (this replaced the `slot` kind in hunt-first milestone 1). The `image` block has `image` + `alt` + `caption`; the hint card has `image` + `imageAlt`. The property name `mediaId` is reserved for references that point at an upload (also the sheet of a sprite), so the host's find-references code and its sweep query keep working for any new kind. The player view carries `image: { url | mediaId, sprite? }` (the host turns the `mediaId` into `url`), or `null` for an image that is still empty. Old `url`/`mediaId` blocks were not migrated: nothing had been released.
- **Images in a Hunt: no slots (hunt-first, decided 2026-12-09; slots were built in phase 7 and removed in milestone 1).** The first design let a Blueprint say "an image goes here, supplied by each Hunt" (a `slot` reference, a photo value per slot on the Hunt, copied into the Session). That is three concepts for something that is mostly used once. Now the author edits the Hunt directly, and a photo is just the image of a block.
  - *Hunt:* a block's `image` may be a private asset that the Hunt's owner uploaded (planned: the image check in the host accepts the owner's own private assets for a Hunt). An image that has not been chosen yet is `{"kind":"none"}`, and the Hunt validator lists it as to do (3.6). The author's `alt` text doubles as the prompt ("Photo of where the key is hidden").
  - *Blueprint:* may only hold public images or empty ones. Lifting scenes from a hunt clears every private `mediaId` in blocks, item icons and setup blocks (planned), so no photo of a home travels with a Blueprint (section 3.1), and the Blueprint then has empty image blocks for the next hunt to fill.
  - *Session:* the snapshot is the Hunt's content as it is when the game starts. The view carries a signed address for a private image, and the sweep finds the image in the snapshot. An empty image leaves the block without a picture (a hint card shows its text only), but a game cannot start from the QR code while the hunt has empty fields, so this only happens in the author's own test run. Changes after a Session has started do not reach it.
  - *Sweep:* the host's reference query searches the scenes, the item icons on `plans` (hunts and blueprints share the table) and the Session snapshots. The old `SlotsJson` column is gone.
  - *Parent's own views* (setup manual, run book, printables) show private photos through the owner's cookie, with no signature.
- Hunts (phase 6b): photo capture stores a `private` asset and the block of the Hunt holds the reference. A missing one is reported by the Hunt validator.
- Catalogue (JSON in the repo) has no uploaded files. Catalogue images, if any, ship as static files in the repo and are not Media assets.

**Tests** (heavy on the boundaries, as in section 4.1): who may upload, fetch, delete and attach an image to a block; a `private` asset is not readable by another author or an anonymous player without a signature; an unsigned request or a tampered signature returns 403, an expired URL is rejected, and a signature for one asset does not open another; an image appears in the player view only after the engine reveals it; a spoofed content type is rejected; an oversized file is rejected; metadata is stripped (a fixture with GPS EXIF comes out without it); a running game keeps its images after the author removes them from the Blueprint; the sweep removes only assets older than the limit that nothing refers to.

**Open questions**

- **Deleting a public image others use.** A public image that a Blueprint uses cannot be deleted by its uploader (409 while referenced), which also protects copies. It means one author's image can be pinned in storage by another's copy. Acceptable for now; a quota or a "retire" flag could come later.
- **How strongly are Blueprint images gated until their reveal?** Not strongly: they are public, so they skip signing. The phone is not told the address before the reveal, but the file has no expiry and can be fetched by anyone who learns the id, and once a Blueprint is published the ids of hidden images are visible in its block JSON. That is accepted for now, because the answers sit in the same JSON (`code-word` config) and never leave the server. The signing itself is sound (HMAC-SHA256 over asset id, size and expiry, constant-time compare), but an address is a bearer token: an `<img>` tag cannot send the device token, so it cannot be tied to one phone without Media knowing about Sessions. Options if it matters, cheapest first: (1) shorten `MediaUrlSigner.Window` from one hour to about ten minutes, so a leaked private address dies sooner, at the cost of a full view body every window instead of a 304 (private images only; do this when Hunt photos arrive); (2) add a third visibility, "shared but gated": usable in any Blueprint like a public image but fetchable only with a signature, which the host adds wherever it shows the image (player view, editor, gallery), at the cost of a new visibility and no more plain cacheable addresses; revisit this when Blueprints can be published and only if an image is itself a clue; (3) duplicate each image per copy so copies own private images, which does not work for published Blueprints because a gallery needs public images.
- Is the sweep a hosted background service in the API process, or a command run on a schedule? A hosted service is simpler while there is one host.
- The sweep checks every asset older than 24 hours on every run, with one text search over stored content per batch of 200. Fine while there are hundreds of images; if it becomes slow, remember which assets were seen as referenced and re-check them less often.
- Do players (anonymous) ever upload? Assumed no for now; only authors and parents upload.
- Signing key storage and rotation: user-secrets in dev, Key Vault in production; rotation must accept the previous key for one expiry window.
- Per-author storage quota: not in the first slice, but the owner and size fields make it easy to add.
- Maximum dimensions and the exact variant set: decide when the editor UI needs them.

## 5. Puzzle types (the module registry)

Existing JavaScript puzzles should fit into this contract with minimal rewrites. A puzzle type is a package declaring:

- `id`, `version`, `name` (localised), `description`.
- `configSchema` (JSON Schema): what the author sets.
- `editor`: a React form (optional; a schema-generated form is the default).
- `player`: a component that renders the puzzle and reports attempts.
- `begin(config, state) -> view` and `attempt(input, state) -> { status: wrong | progress | solved, feedback, view?, state, effects? }`, run on the **server**. Multi-round puzzles (wheel, Simon, minefield) keep their state in the Session.
- `companion(config) -> printable spec`: the booklet or manual generated from the same solution as the online part. Author and puzzle can never get out of sync.
- `needs`: materials it needs, plus `assumedKnowledge`, difficulty knobs (config fields tagged with a range) and optional time/age metadata.

Kinds: `display` types show something and report nothing (morse lamp, hint card, QR tile); `interaction` types accept attempts. The decoded result of a display puzzle becomes a Secret for the next Scene.

On `solved` the server returns the Puzzle's outcome Effects (reveal text/image/QR/letter, set State, grant Item). Nothing is leaked before that.

Design decision: puzzle types that must not leak answers (nearly all) use server validation. Purely cosmetic or non-secret ones may validate client-side; the type declares which. **Offline option (later):** for exact-answer puzzles the outcome can be sealed (encrypted with a key derived from the normalised answer), allowing a client-side check without exposing the answer. This does not work for tolerant checks such as colour distance.

**Third-party readiness:** keep the player component's inputs and outputs to JSON messages (`init(config)`, `result(attempt)`), so a later version can host a puzzle in a sandboxed iframe via `postMessage` or call a remote validation API. Do not build this now.

**Theme:** the 2021 pages share a grey "machine" with a slit from which the reward slides out. That becomes an opt-in Blueprint theme, not something each puzzle re-implements.

### 5.1 Inventory from the existing hunts (2021-2024)

| Source | Proposed puzzle type | What the player does | Knobs | Physical companion |
|---|---|---|---|---|
| 2021 helper1 | `morse-lamp` (display) | Decodes blinks, types the word elsewhere | message length, unit speed | morse chart |
| 2021 helper2 | `wheel-dial` | Rotates a dial to angles from a booklet; several rounds | rounds, angle step | booklet pages of number wheels |
| 2021 helper3 | `sequence-memory` | Repeats a growing sequence | length, pad count, speed | none |
| 2021 mette/first | `colour-match` | Mixes RGB to a target | tolerance, target | physical swatch or object |
| 2021 mette/second | `letter-grid` | Taps cells in order to spell a word | grid, word | chessboard state |
| 2021 mette/secret | `hint-card` | Reads a text hint | none | physical chessboard |
| 2021 mette/third | `qr-display` + `path-grid` | Taps to show a QR briefly; walks a safe path | grid size, path length | printed path |
| 2021 rune/first | `matching` | Connects items on the left to items on the right | pairs | pattern sheet |
| 2021 rune/second | `wire-cut` | Cuts wires per a manual | wires, manual version | **manual generated from the solution** |
| 2021 jul_gl | template `advent-calendar` | One small task per day, a letter each, a final word | tasks | none |
| 2021 jul_gl tasks | `cipher` family | Decodes morse, rot-n, index, binary, kanji numerals, runes, "Minecraft maths" | encoding, word | alphabet chart |
| 2022 folder 1/3 | `shuffle-buttons`, `drag-match`, `touch-path`, `slider-targets`, `latch-and-key` | Mini-games; randomised per load | lengths, counts | none |
| 2022 folder 1/3 (6a/6b) | `handover` (two Scenes) | "Download" on one device, "upload" on another | none | none (State is shared in the Session, fixing the single-browser limit) |
| 2022 folder 2 | Scenes `resource-node` + `crafting` | Scan nodes with cooldown; craft from collected items | recipes, cooldown | QR cards at locations |
| 2022 folder 4 | `hint-card` + `print-me` | Riddles that lead to places; a page that only prints | none | printout |
| 2023 | `glyph-cipher` over braille, Cistercian numerals, ars notaria, morse, lettermap | Decodes by eye, often on paper | alphabet, word | printed legend and booklet |
| 2023 | `cistercian-sum`, `colour-cube`, `colour-swap` | Compute, set or swap states to a target | size, target | booklet page |
| 2023 | `url-door` (later) | Builds a code in the address bar via the 404 page | code length | none |
| 2024 | World Scenes + Items + Interactions | Moves between locations, picks up, uses items | locations, items | QR cards at rooms |

What this means for the contract:

1. **Display vs interaction kinds** (above).
2. **Attempt protocol** with Session-held state.
3. **Every answer in the old pages was readable in the page source** (Simon sequence, target colour, wire pattern, the whole calendar answer list). That confirms the server-validation decision.
4. **Difficulty knobs** are config fields with a range; they feed the later estimator and give authors "easier / harder" controls.
5. **Companion generation** keeps physical and online parts in sync.
6. **Characters and per-Character content.** Several tasks give each child a different clue; two-track hunts (2023) have clues in each other's tracks.
7. **Locale-aware alphabets** as catalogue assets (`/catalogue/alphabets`): a table per locale (Danish has æ, ø, å; the original cipher code omitted w) plus a **glyph set** per script (braille, Cistercian, ars notaria, runes, morse) as images per character.
8. **Tolerant attempts** exist (colour distance), so sealed checks cannot cover everything.
9. **No-check pages** exist (braille, image maps): pure content, decoded on paper.

Porting notes: the pages are small, self-contained HTML with inline JS, so each can become a puzzle type with modest effort. Known bugs in the originals (a mistyped `Input` call in 2021 mette/second, a syntax error in the 2023 Cistercian page, silent failure in the 2023 Rubik page) are an argument for a shared, tested set. When ready-made blueprints are made from these hunts, replace the children's names, the real shop and the personal Minecraft coordinates with sample data.

## 6. Blueprints as templates (hunt-first, decided 2026-12-09)

There are no separate Templates and no Slots any more. A **Blueprint** (3.1) is the template: a fragment of scenes with the items, roles and rules they need, in which any field may be left empty.

- **Lift** a selection of scenes from a hunt to make a Blueprint, or build and edit a Blueprint on its own with the same editor as a hunt. **Add** one or more Blueprints to a hunt as you please; the same one may be added again. Adding copies the content in with every id made unique and the rules rewritten to match, and records lineage. No runtime dependency is left behind.
- **Merge** (2026-12-12) is the partial form of add: one scene of a Blueprint is merged into a scene you are working on, its blocks and setup blocks appended at the end of the respective lists (7.2). That makes a Blueprint useful as a fragment of a scene, not only of a hunt.
- A Blueprint may mark an optional **entry** and **exit** scene. After adding it the editor shows them as hints ("connect this scene to the rest") and does not connect anything by itself. A scene of the Blueprint becomes the hunt's start scene only when the hunt has none yet.
- Fields that vary per home are simply left empty in the Blueprint (an image, a code word's answer, a place label). Once the fragment is in a hunt, the Hunt validator lists them as the to-do list (3.6), so the author sees what is still needed for the hunt to work. There is no slot declaration with labels and types; the block's own text (an image's `alt`, a code word's `prompt`) is the prompt.
- Starting points that must all work: a ready-made Blueprint added to a blank hunt (a new hunt may start from one), building blocks added one after another, and a blank hunt.
- The editor's home is the scene map (see "Editor layout" in 3.1): a tree of the plan on the left, the map in the centre and a panel for the selected object on the right. The to-do list shows as issue dots on the tree and the map, and in a Check dialog. (Decided 2026-12-13; replaces "simple mode shows the to-do list and the scenes, the graph is the advanced view".)
- Sharing, publishing and a gallery of Blueprints are section 9.

## 7. Physical layer

### 7.1 Material catalogue
Each material has: id, `kind` (`material`, which is used up or placed, or `tool`, which the parent needs and keeps), localised name, tags, affordances (`holds-code`, `locks-container`, `can-be-arranged`, `encodes-word`, `printable-surface`, ...) and optional notes. Variants such as a 3-digit versus a 4-digit padlock are separate materials sharing a tag (`padlock`). A material is vocabulary, not content: recipes point at it by id, and discovery (7.3) matches on it.

### 7.2 Physical recipes
A recipe is a reusable physical puzzle idea with slots, for example "shadow letters: the word to spell". Physical things are free-form on purpose: the CD cover with a drilled hole and a padlock, Lego vehicles casting shadows onto letters, a USB stick and micro-computer that yields a password. The platform does not understand them; it holds:

- age range, required and optional materials (with quantities), required **tools** (printer, drill, glue), skills, prep time
- instructions and media (text, images, a diagram)
- **attachments** the parent downloads (print files, a micro-computer program)
- a **start state** ("locked with code {code}", "chessboard in this position")
- the **Secret** it produces (QR entry, code word, fragment, letter)
- consumed or reusable, and safety notes (drilling, small parts)
- reset steps and printables

**A recipe is just a public Blueprint (decided 2026-12-09, built in hunt-first milestone 8; generalised 2026-12-12).** A recipe is reusable content that is copied into your game with no link back, which is what a Blueprint is, so the two mechanisms merged, and there is no separate "recipe" concept any more: a recipe is a blueprint an author has published. It need not be physical, one scene or in several languages. Its name and summary are the Blueprint's title and description; for a physical one the instructions are the scene's setup blocks (`setup`, `runbook`, `reset`).
- **Public means readable, addable and mergeable by every author, changeable only by the owner.** Any author publishes or unpublishes their own blueprint (`PUT /api/blueprints/{id}/visibility`, `Blueprint.SetPublic`). Someone else's private blueprint is still a 404. A public blueprint can only use public images, so publishing never leaks a photo; scene titles, places and descriptions do become visible, which the editor says before it publishes. Unpublishing hides it again; copies already made are not affected. The built-in recipes are loaded as public rows by `db/recipe-blueprints.sql`, owned by whichever account runs it (a "recipes" account). This is the first piece of sharing (section 9).
- **Details are optional on any blueprint, and real fields, so discovery can filter on them.** Age range (`AgeMin`, `AgeMax`), prep minutes, `Reusable` and `Yields` are nullable columns on `plans`; the materials and tools it needs are rows in `blueprint_materials` (`MaterialId`, `Kind` material or tool, `Quantity`, `Optional`; indexed on `MaterialId` for the inventory search in 7.3). `PUT /api/blueprints/{id}/details` replaces them all; the kind comes from the catalogue and an unknown material id is refused.
- **Language is a field, not a bundle.** `Plan.Language` is one language per blueprint, like any other; `GET /api/blueprints?scope=mine|public&language=da` filters on it, and the editor lists the editor's language first with an "all languages" choice.
- **Merge a scene of a blueprint into a scene.** A blueprint can be a partial scene: `POST /api/hunts|blueprints/{id}/scenes/{sceneId}/merge` takes one scene of any readable blueprint (own or public) and appends its blocks and setup blocks at the end of the target scene's lists, so the author moves things around afterwards. Items, roles, state and rules come along with ids remapped as in `AddFragment`; rules that reach outside the chosen scene are left out and reported, as in lift. The target's title, place and description are untouched, and a rejected merge changes nothing.
- **Materials stay a separate catalogue** (`catalogue/materials`): vocabulary that Blueprints point at by id, used for the shopping list and inventory discovery (7.3), not content.
- **Printables are handout blocks, not a new concept.** A sheet the children hold (a Morse chart, a cipher wheel) is a public Blueprint whose scene has `handout` setup blocks; merging it appends them to your scene. The images are public Media assets, so they work in every environment.

**Setup blocks are for the parent only.** A Scene has two separate lists: `Blocks`, which players see, and `SetupBlocks`, which only feed the parent's documents. They are never mixed, so there is no per-block audience flag to forget; the player view is built from `Blocks` alone. A physical Scene normally has no `Blocks` at all, since players never see it (3.5); a hybrid Scene has both. Each setup block has a **section tag**:

| Section | Feeds | Typical content |
|---|---|---|
| `setup` | the setup manual (7.4) | build, print, drill, hide, photograph; safety notes |
| `runbook` | the run book (7.5) | what the kids do, the rescue ladder, when to step in |
| `reset` | the reset checklist (7.6) | how to put things back, what to restock |
| `handout` | the sheets for the children (companions document) | a Morse chart, a cipher sheet, a map to hand out; skipped by the setup, run book and reset documents |

Setup blocks are text and images, plus (since 2026-12-14) one handout-only type, **`qr-pieces`**, with no `visibleWhen` (there is no State to evaluate it against). Their ids need only be unique within the Scene, because they are not puzzles and never appear in rules or State. The documents themselves are built in phase 6.

**A handout is a page (decided 2026-12-20).** The author controls what goes together: a **`handout`** setup block (handout section, top level only, no settings and no title) holds blocks one under the other (`children.default`) and prints on a page of its own, running onto the next only when its content is too long; two handouts never share a page. The author adds a text block if they want a title. To put several things on one page, put them in the same handout and set parts off with a **`box`** block in the **`cut`** style (the player's box, with a new style: dashed border and a pair of scissors on it), which is allowed in the handout section only, in a handout or in a column. Nesting: a handout is never inside anything, columns never inside columns, a box never inside a box (through any depth). The top of the handout section holds handouts; blocks loose there (data from before this, such as `db/recipe-blueprints.sql`) are still accepted, and consecutive loose blocks print together as one page. The scene editor shows the picked handout (or a block on it) as an A4 sheet in the middle, drawn by the print code, in place of the phone preview; the grey line marks about where a long handout continues on a second page. Merging a blueprint scene copies its handouts like any setup block.

**`chess-diagram` and `cipher` are also hints in a virtual scene (decided 2026-12-20).** The two generated handouts that show something to read are player blocks as well (display types, no attempts), registered in `BlockTypes` next to their handout type, which still does the validation and the "still to do" check (`GeneratedHintBlock`), so the config is the same on a sheet and on a phone. The rule that answers never reach a phone shapes the cipher: the server writes the message in its code (`CipherEncoder`, a port of the editor's `encode.ts`; keep the tables in step) and the view carries only the written signs (`{ cipher, style, lines: [[[sign]]] }`, a sign being `text`, `braille` dots, `morse` code, `pigpen` index or `cistercian` digits), never the message, alphabet or keyword. The key chart stays on the printed sheet; a phone draws the message only, and a key-only sheet (`showMessage` off) gives a phone nothing. The board and the glyphs are drawn by the shared `wheehunts-blocks` package (`ChessBoard`, `CipherLines`, the glyphs), which the printed sheet uses too. The other generated handouts (`qr-pieces`, `coordinate-grid`, `letter-grid`) stay setup-only.

**Generated handouts (decided 2026-12-19).** More physical puzzles are handout-only setup block types, each drawn into a sheet from its config alone: no stored images, no new packages, and the sheet is drawn in the editor (SVG), like `qr-pieces`. They share a small registry (`IHandoutType` in `HandoutTypes.cs`: `Validate`, and `Missing` for the hunt's to-do list), so `SetupBlockParser` no longer special-cases each one. Planned, in this order: `chess-diagram`, `cipher` (braille, A1Z26, Caesar-style shift, ASCII, Freemason, Cistercian, Morse, with an editable per-language mapping), `coordinate-grid` (an M x N grid of text or image hints, addressed like battleship squares), `letter-grid` (letters plus a matching mask or cut-out sheet). Filler and decoys use a seed stored in the config, so a reprint looks the same.

**`chess-diagram` (done).** Config `{ pieces: [{ square, piece }], highlights: [square], limit, coordinates }` on a fixed 8 x 8 board, white at the bottom. The position need not be a legal game. With `limit` on the server refuses more than a starting set per colour (1 king, 1 queen, 2 rooks, 2 bishops, 2 knights, 8 pawns) and a pawn on the first or last rank; with it off anything goes. Highlighted squares are hatched so they print on a black-and-white printer. An empty board is `hunt.field.missing` (field `pieces`) on a hunt only. The pieces are the "Chess pieces vector" set on freesvg.org (SVG ID 37243, by OpenClipart), which is CC0 (public domain), so there is no attribution or notice to carry. The one sheet was split into single pieces and stored in `features/chess/pieceSvg.ts` (only six piece types per colour; the sheet's second knight is not used). The Cburnett set (BSD) was tried first and dropped for this one to avoid a licence notice.

**`cipher` (done, 2026-12-19).** Config `{ cipher, message, showMessage, showKey, alphabet, keyword?, shift?, base?, style?, table? }`. Ciphers: `braille`, `a1z26`, `shift` (the "a-to-k" Caesar-style code), `ascii` (decimal, hex or binary), `pigpen`, `cistercian`, `morse`. The author types the message as plain text; the sheet draws it in the code (`showMessage`) and/or prints the key chart (`showKey`), so a message and its key can be handed out separately. `alphabet` is the editable mapping: the letters in order. It numbers A1Z26, gives the rows of the shift cipher, the cell order of the pigpen figure and the letters of the braille and Morse charts. Defaults follow the hunt's language: Danish A1Z26 and shift have no w and end with æ, ø, å (28); the Danish **frimurerkode** (`style: grid`) is three 3 x 3 grids of 27 letters with no q and no w, and the international pigpen (`style: crosses`) is two grids and two crosses of 26; braille and Morse use a-z plus æ, ø, å. `table` replaces single braille dot patterns or Morse codes. The shift cipher writes the keyword first, then the alphabet turned `shift` places without the keyword's letters (`løbetur` + 10 gives `løbeturkmnopqsvxyzæåacdfghij`); a keyword may not repeat a letter. Cistercian numerals are numbers of one to four digits only. The Morse key has the table (letters, digits, signs, and "ch" for Danish) and a decoding tree of four levels (longer codes such as å are in the table only), as on spejderliv.dk/koder/morse. The server checks that the config can be drawn (alphabet, keyword, shift, table codes, and that every character of the message can be written); an empty message is `hunt.field.missing` on a hunt only. The parent's companions document gets one page with each message in clear text, its code and, for a shift, the alphabet used. The hard-coded Morse sheet is gone; the `morse-lamp` panel has a button that adds a Morse `cipher` block (key only) to the scene's handouts. A message may use letters of the alphabet, spaces and line breaks; digits too for Morse and braille (braille writes the number sign first), and digits and `.,:;!?-'` unchanged for the shift cipher. Unsupported: punctuation in Morse and braille messages (the chart lists it), and letters outside the alphabet.

**`coordinate-grid` (done, 2026-12-19).** Config `{ columns, rows, cells: { "D3": { text?, image? } }, chain: ["D3", "B7"] }`. A grid of up to 10 x 10 squares (columns A to J, rows from 1, A1 top left, as in battleships) where each square holds a short text (60 characters) and/or a picture, so a child told "D3" reads the hint on that square. The common use is a grid of small pictures of places in the house. `image` is a `MediaReference` (checked and kept alive like every other image: a blueprint may use public ones only, a hunt also the author's own). The optional `chain` is an order of squares in which each hint leads to the next: the sheet prints a small "→ B7" in each chained square (the last has none) and the parent's companions document lists the start square and the path. An empty grid (no text and no picture) is `hunt.field.missing` (`cells`) on a hunt only. Squares outside the grid, a repeated chain square and unknown keys in a cell are refused. Shrinking the grid in the editor drops the squares and chain entries outside it.

**`letter-grid` (done, 2026-12-19).** Config `{ word, columns, rows, letters, positions, mask }`. One word (the password for a text box) hidden in a grid of letters of up to 12 x 12, with a matching mask the same size. `letters` is the whole grid in reading order; `positions` are the squares of the word's letters, ascending, so the mask spells the word from the top left; `mask` is `cutout` (a dark sheet with a hole to cut at each letter) or `marked` (those squares marked; printed on a transparent sheet and laid over the letters, or on paper and held behind them against a light, printed side facing the letters, so the sheet is not mirrored). **Departure from the earlier plan:** the editor does not store a seed but the generated `letters` and `positions` (a "shuffle" button makes new ones), so a printed sheet never changes when the letter frequencies are tuned. Filler letters are drawn by the letter frequency of the hunt's language (`da`, otherwise English). The server checks that the word is letters only (at most 30), that `letters` has one letter per square, and that each position holds the matching letter of the word. An empty word is `hunt.field.missing` (`word`) on a hunt only. The parent's companions document lists the word of each letter grid.

**`button` (done, 2026-12-22).** An interactive block `{ label, text? }` pressed once. The only accepted input is `true` (anything else is `play.attempt.invalid`). Pressing it solves the block, so `puzzleSolved` fires for its id and `puzzle/<id>/solved` is set; a rule sets State from there, or a `visibleWhen` elsewhere reads the solved flag directly. A second press answers `already-solved` and fires nothing, which is why it is one-shot. A button that must fire more than once would need a `buttonPressed` trigger and an event that does not mark the block solved; not built. A later "reset a puzzle after N minutes" would clear `puzzle/<id>/solved` and `puzzle/<id>/state` and needs a way to check elapsed time without a scheduler (a stored timestamp checked on `sceneOpened` or `visibleWhen`), since nothing raises `timeEvent` yet. An empty `label` is `hunt.field.missing` (`label`) on a hunt only.

**`wire-manual` (done, 2026-12-20).** A handout-only block with the same config as `wire-cut`: `{ wires: [colour], cutOrder: [index] }` (2 to 8 wires from the six colours, each cut at most once; a wire not on the list is left alone). The sheet draws one entry: the wires in their colours top to bottom, each with its colour name and the step it is cut in (or a dash). The author adds several entries to a handout, only one matching the colours of the real puzzle, so the children must find the right entry to learn the order. It is separate from the text manual the companions document generates from a `wire-cut` block, which stays. An empty `cutOrder` is `hunt.field.missing` (`cutOrder`) on a hunt only.

**`drag-match` (done, 2026-12-22).** An interactive block `{ prompt?, pairs: [{ image, alt, target? }] }` of 2 to 12 pairs, from the 2022 "specimen" mini-game: drag each picture to its own area. `image` is a `MediaReference`; `target` (optional, also a reference) is the picture on the area, and without one the area shows the same picture faded. The answer stays on the server: the phone sends `{ piece, target }` and gets right or wrong. Pieces are numbered by their place in `pairs`, areas by that number turned by a secret amount (1 to n-1, from a hash of the pairs), so the ids never match; with no separate `target` picture the pairing is visible to anyone who looks, which is the puzzle. The Session keeps the placed pieces (`puzzle/<id>/state`, `{ placed: [...] }`). A wrong drop changes nothing and the piece snaps back; there is no reset. A placed piece dropped again answers `already-placed`. The last piece solves the block, so `puzzleSolved` fires as for any puzzle. The view lists every `piece` and every `target`, and a target carries the id of the piece on it once placed (a solved block shows all in place). The phone uses pointer events (touch and mouse), and a tap on a piece then on an area does the same as a drag, so it also works from a keyboard. The editor has a pair-list field (description, picture, optional area picture). Missing on a hunt only: `pairs[i].image`, `pairs[i].alt`, and `pairs[i].target` when present but empty.

**`backdrop` (done, 2026-12-22).** A layout block (one area, `default`; players' scenes only, not handouts) that puts a picture behind other blocks, for looks: `{ image, mode?, slice?, padding?, margin? }`. `image` is a `MediaReference` of kind `asset`, `url` or `none` (a sprite cell cannot be a background; `MediaReference.ValidateWhole`). `mode` is `cover` (default; scaled to fill and cropped), `tile` (repeated at the picture's own size) or `nine-slice`: `slice` gives the pixel widths `{ top, right, bottom, left }` (all four, 0 to 4000) that cut the picture into a 3 x 3 grid, drawn as a CSS border image with `fill` and `repeat`, so the corners keep their size, the sides repeat along the edges and the middle repeats in both directions. A slice with any other mode is refused. `padding` (space between the edge and the content) and `margin` (space around the block) are `{ top, right, bottom, left }` of 0 to 200 pixels; a side left out is 0, but with no padding at all the view sends 16 on every side. In a nine-slice the edge widths count towards the space around the content on top of the padding. The view always carries all four sides of each. Departures from a plain reading, to review: the corners are drawn at the picture's own pixel size (no scale option, so a high-resolution frame needs a `slice` in its own pixels and shows large), and the sides use `repeat`, not `round`, so a tile can be cut off at the far end. On a hunt only, an empty `image` and a `nine-slice` with no `slice` are to do (`image`, `slice`); until a slice is given the phone draws it as `cover`.

**Puzzles draw no box, and "Solved!" is optional (decided 2026-12-22).** The shared puzzle wrapper (`PuzzleCard`) and the `cipher` hint no longer draw a white card with a ring, shadow and padding, so a puzzle or a cipher reads like a text block and a `backdrop` (or a `box`) behind it gives the look; a puzzle wrapped in nothing sits flat on the page. Every interactive type (`code-word`, `sequence-memory`, `wire-cut`, `colour-match`, `button`, `drag-match`) takes an optional `showSolved` (true or false; anything else is refused), and the view always carries it. **Default off, which changes the earlier look:** a solved puzzle is still dimmed and inert, but says nothing unless `showSolved` is on, in which case the "Solved!" badge shows as before. The teal tint around a solved puzzle is gone either way.

**No "For you" pages on the sheets for the children (decided 2026-12-20).** The companions document prints only what the children get, plus the parent's page for each cut QR code (the assembled code and where the pieces go). The pages that listed the solution of each `cipher`, the word of each `letter-grid` and the chain of each `coordinate-grid` are gone (this replaces the parent's list of the chain start mentioned under `coordinate-grid`). Instead the handout block's settings have a button, "Add the solution to the run book", that appends the solution as a `text` block in the run book (`runbook`) section; it is disabled while that exact text is already there.

**Handouts are free-form (decided 2026-12-19).** The handout section is meant to hold anything that is useful on a sheet, not only the generated types: text, images, the generated blocks above and, planned, **layout blocks** such as `columns`, so text can sit beside a chess board. Layout blocks nest other handout blocks, so they follow the same rule as the rest of the section: parent-side data only, no `visibleWhen`, never in the player view. **Built (2026-12-19): `columns` only, in the handout section only.** A `SetupBlock` now has `Children` by area (`left`, `right`), stored as `children` in the same JSON shape as a player's container. `columns` may hold any other handout block (text, image, `qr-pieces`, `chess-diagram`, `cipher`) but not another `columns`; the blocks inside have the section of the columns block (the parser refuses a mismatch); `columns` in the setup, run book or reset sections is refused. Ids are unique across the whole scene including nested blocks, and the 100-block limit counts them. Merge renames nested ids like top-level ones, a `qr-pieces` inside columns still has its scene reference remapped, and the hunt's to-do and QR-piece checks look inside columns. The editor shows the nested blocks indented under their columns block, with "add to the left or right column" buttons on its panel; the handout prints them as two side-by-side columns. `box` and other layout blocks are not offered yet.

**Morse (decided 2026-12-19).** The hard-coded Morse sheet that prints whenever a hunt has a `morse-lamp` goes away. Morse becomes one of the ciphers of the `cipher` handout block, with the fuller chart (including a decoding tree, as on spejderliv.dk/koder/morse). The `morse-lamp` block's form gets a button that adds such a chart block to the scene's handouts, so the author chooses to hand it out and where.

**`qr-pieces` (decided 2026-12-14).** A `handout` block with the config `{ scene, pieces, parts }`: the QR code (scene card) of `scene` cut into `pieces` = 4 (2 x 2), 6 (3 x 2) or 9 (3 x 3) pieces, of which this block hands out `parts` (numbered row by row from the top left). It replaces the separate "fragmented QR" print option: the pieces print on the sheets for the children (companions document), and the parent gets one extra page per cut code with the assembled code, the typed code and where each piece is handed out. The server accepts any `scene` id or an empty one (an unfinished field, like an empty image), and refuses it in any other section or in a player's layout. A hunt lists an empty scene or no parts as to do (`hunt.field.missing`, so the code cannot start a game while unfinished), and warns when a piece of a cut scene is handed out by no handout block in the hunt (`qrpieces.part.unobtainable`, subject the cut scene) or the blocks cut one code into different numbers of pieces (`qrpieces.pieces.differ`). A blueprint is never checked for either. The scene reference is rewritten when scenes are lifted, added or merged (`RefKind.PiecesScene`); a scene that did not come along leaves the field empty, to choose again.

### 7.3 Inventory-driven discovery
Query: "I have a chessboard, three padlocks, a deck of cards and a printer". Result: recipes whose required materials and tools are a subset of the inventory, ranked by how many of the user's items they use. Plain filtering to start. AI is not required.

### 7.4 Setup manual
Used before the hunt, possibly over several evenings. Ordered by the **physical work**, not the game flow: print everything at once, do the drilling and gluing, then hide things along a sensible walking route.

- Tasks are **derived** from the model, not authored separately: a physical thing gives "build and place" tasks, an Entry point gives "print the QR and verify it", a Clue that needs a photo gives "photograph the hiding place".
- Each task lists materials, tools, prep time, printables and attachments.
- **Photo capture:** "place the QR card, take a photo, attach it as the hint for step N". Setup creates content for earlier Scenes. The photo belongs to the Hunt.
- A verification list: "scan each QR once to check it resolves", in a mode that does not advance a real Session.
- It is a checklist with progress (ticked, photo uploaded), stored on the Hunt.

### 7.5 Run book
Used during the hunt, glanced at on a phone or paper. Ordered by the **game flow** (the same path as 3.5). Read-only and a lookup, not a tracker: "they are stuck at the piano, what do I say?"

For each Scene:
- what the kids should see and do, and the expected answer or Secret
- the **rescue ladder**: escalating hints (with the Hunt's photos), then the solution, then "what to hand over if they give up" (the card, the code, the QR)
- assumed knowledge, expected time, and the parent's cue for when to step in

Missing photos are flagged, and the hint stays as text until the photo exists. The run book can include a simple spoiler flow diagram so the parent sees how the online parts fit between the physical ones.

### 7.6 Reset
Between Sessions on the same Hunt: how to return every physical thing to its start state, and what to restock. Belongs to the Hunt, and is the last section of the run book and a printable checklist.

## 8. AI (later, optional)

- Brainstorming, clue writing, puzzle suggestions given the user's materials, and difficulty critique.
- Output is written into normal editable fields. Provenance flag optional.
- Core features must work with the AI layer removed.
- Use only an approved provider; author content may be sent to it, so keep personal data out of prompts and tell the user what is sent.

## 9. Sharing and lineage

Phase 1: private Blueprints and copy-as-template (since hunt-first: lift scenes from a hunt, add a Blueprint to a hunt, both by copy; see 3.1 and 6). From day one store lineage (`sourceBlueprintId`, `sourceAuthorId`, copy chain) and a nullable `license`. Hunts are never shared, which keeps photos and places private, and lifting clears private photos for the same reason. **Publishing is built (2026-12-12):** any author can make one of their Blueprints public and take it back (7.2); everyone can list, read, add and merge a public one. Still to do: sharing with named users, a gallery with search and a publisher's name on each entry (today nothing says who published one), moderation and a way to report one, and lineage shown to the reader. Later: sharing with named users, a public gallery with moderation, remix and commercial-use permissions (Creative Commons is one candidate). Legal and commercial questions are deferred until they become relevant.

## 10. Estimator (reserved, deferred)

Reserve nullable fields: puzzle `typicalMinutes`, `ageRange`, `difficulty`, `assumedKnowledge`; Scene `authorMinutes`; Connection `travelMinutes`. No logic in v1. Later options: author-rated values summed along the longest path, refined by anonymous play timings, optionally critiqued by AI.

## 11. Development phases

1. **Foundation:** solution skeleton (build on the existing `WheeHunts.Domain`), Blueprint model, author auth (email), Blueprint/Scene/Connection CRUD, i18n scaffolding (da default).
2. **Rules engine:** State, Conditions, Effects, Interactions, evaluation on the server, shared test vectors, the "why is this locked?" inspector. Heavy on tests.
3. **Session and player core:** Hunt and Session entities, Entry point tokens, device tokens, scene rendering, shared State with polling and optimistic concurrency.
4. **First puzzle types:** code word, hint card with image, then port `morse-lamp`, `sequence-memory`, `wire-cut` (with generated manual) and `colour-match`. Add `not-before` and cooldown conditions and the letter-fragment effect.
   *Done, with these decisions:* the conditions and the letter effect already existed from phase 2. All puzzle instances are **author-fixed** (the sequence, wire order and target colour are config); a "randomise for me" button belongs to the editor later. The **wire-cut manual (`companion`) is deferred** to phase 6 (Documents), so `wire-cut` has no companion yet. Multi-round state (`sequence-memory` round, `wire-cut` cuts) lives in the Session under `puzzle/<id>/state` and a mistake resets it. `morse-lamp` sends only blink timings, never the message; `colour-match` answers only "wrong" on a miss, so the colour cannot be found by trial. **Update (dogfood):** `colour-match` has an opt-in `showTarget` (default off). When on, the view carries `targetImage`, a one-pixel PNG data URI of the target (never the colour code), and the player splits the colour field: target on one half, the current mix on the other, because a printed colour never matches a screen. This keeps the value out of the payload and page source but is not secrecy (a pixel can be read), so use it for "match what you see", not for "find it in the real world".
5. **Catalogue:** material file format, loader and validator, first ~10 recipes (now public blueprints, 7.2).
   *Done, with these decisions (revised by hunt-first milestone 8, see 7.2):* the catalogue is **only about the physical side**; online puzzles stay puzzle types. **A recipe is copied, not referenced:** it is a public one-scene Blueprint, and adding it to a hunt copies it (`AddFragment`), so the author edits it like any other content, later recipe changes never reach existing hunts, and no versioning is needed. Its instructions live in the scene's **`SetupBlocks`**, a second block list separate from the player-facing `Blocks`, so parent content can never reach a phone. Each setup block carries a **section tag** (`setup`, `runbook`, `reset` or, since 2026-12-12, `handout`) saying which document it feeds. Setup blocks are text and images only, with no `visibleWhen`, and their ids only need to be unique within the Scene. **Materials are not recipes:** they are the vocabulary a recipe points at (`kind` is `material` or `tool`), kept for the shopping list and for inventory discovery in phase 10; they stay JSON files, validated at startup (an invalid file stops the host). The first ten recipes were **drafts written from the examples in this document, not ported from the author's own hunts**, and need a pass by someone who has run them; they are loaded by `db/recipe-blueprints.sql`. **Not in this phase:** recipe parameters (`{lock_code}`, now just empty fields, section 6) and ready-made blueprints (phase 9), `alphabets` (a printable table is just an image or text block in a recipe; the data for online ciphers belongs to those puzzle types), and the documents themselves (phase 6).
6. **Documents:** QR cards, fragmented QR, setup manual (with photo capture), run book, reset checklist.
   *First slice done, with these decisions:*
   - **Print-styled HTML in the editor, no server-side PDF.** Separate routes (`#/hunts/:id/print/...`) without the editor's navigation; the browser prints them (A4, 100% scale). Sizes are in mm so a printed code is the size we say it is, and a **print test page** (QR in three sizes, a 5 cm ruler) lets the parent check printer and phone first. The documents are derived in the editor from the plan and the hunt; the API stores nothing new for them.
   - **Fragmented QR = one QR cut into pieces.** The entry point's own QR (error correction M) is cut at module borders into 4, 6 or 9 pieces, drawn apart with dashed cut lines and shuffled; piece numbers sit outside the cut line, so a piece carries no label. A separate page for the parent shows the assembled code, the piece map and the typed code. Nothing is stored about the code itself. *(Since 2026-12-14 the scene and pieces are chosen in a `qr-pieces` handout block, not when printing; see 7.2.)* A missing piece may or may not still scan (that depends on the piece and the error correction), so the sheet tells the parent to test it and to hand over the typed code.
   - **Typed fallback code.** Every entry point has a short `code` (8 characters, no 0/O/1/I/L, printed ABCD-EFGH), unique within its Hunt. `POST /api/play/open` accepts the token or the code; the code only resolves inside the hunt of the phone's own game. Existing cards got a code in the migration.
   - **Companions** are generated from the solution: a cutting manual per `wire-cut` (rules in a shuffled order that together fix the cut order) and a Morse chart when a `morse-lamp` exists. Cipher tables wait for a `glyph-cipher` puzzle type.
   - **Run book** follows the connections from the start scene (breadth first, then unconnected scenes). It shows what the children see, the answers (so it is parent-only) and the scene's `runbook` setup blocks. The **setup manual** is Print, Build (setup blocks), Place the cards, Check. The **reset checklist** is a general part plus each scene's `reset` blocks.
   - **Not in this slice (6b):** photo capture and image storage, ticking progress stored on the Hunt, Hunt places and Secret values, the missing-photo flag in the run book, a real walking route for placing things, and a scan-check mode that does not need a test game. Boxes are ticked on paper.
7. **Scene graph editor:** simple mode first, then advanced canvas; Blueprint and Hunt validation.
   *First slice done, with these decisions:*
   - **Two separate apps** in `WheeHunts.UI`: the editor (desktop only) and the player (phone only). **Update (dogfood):** real sharing appeared (the editor previews blocks as the phone draws them), so the block components now live in a third folder, `WheeHunts.UI/wheehunts-blocks`: source only, no build and no `node_modules`; each app compiles it through a Vite alias, a TypeScript `paths` entry and a Tailwind `@source` (see its README). The blocks are pure views with their own Danish/English words; stories and example data stay in the player. Apart from this package the API is the only thing they have in common. In development the player runs on port 5174 and listens on the network, so a phone can open it.
   - **Editor stack:** Vite, React, TypeScript, Tailwind and our own small components. A tiny hash router and hand-written API types that match the C# contracts (generating them from OpenAPI is a later step). All strings are keyed, Danish default and English second.
   - **Saving:** a local draft that **autosaves** after a short pause, plus an explicit **Save** button and a saved / unsaved / saving / failed indicator. **Last write wins**; there is no conflict handling and no undo/redo. Server errors name the path (`$[1].text`) and show on the block they belong to.
   - **Scope left out on purpose:** rules (never shown in this slice), connections (scenes are discovered freely, as if no Connection is enforced), the canvas, validation, setup blocks and the recipe picker, and block forms other than `text`. The editor has plans, a scene list (in creation order; the start scene is marked), a scene page with its text blocks, and a hunt page (cards, games, join code). When the canvas comes, scene positions are stored in a small `layout` jsonb column on Scene, not in `Blocks`.
   - **Player:** every block is a **pure view** (`block` + `onAttempt`), picked by puzzle type id; an unknown type shows a polite notice and the rest of the scene still works, so a newer plan never breaks an older phone. A phone polls `GET /api/play/session` every 3 seconds with the ETag (paused while the tab is hidden), and every action answers with the fresh view. The device token is kept in `localStorage`. Built so far: `text`, `image`, `hint-card`, `code-word`, `morse-lamp`; still missing: `sequence-memory`, `wire-cut`, `colour-match`, and showing `qr` reveals as images.
   - **Joining by QR (see 3.7, "One scan to play"):** the join QR links to `<player>/?j=<join code>` and joins automatically, landing in the start scene (a wrong code or ended game falls back to the join screen with the code filled in); the hunt's start QR links to `<player>/?s=<start token>` and starts a new game (a refusal falls back to the join screen with the reason). A scene card links to `<player>/?c=<token>`; before the phone has joined, the card opens right after joining. **At most one QR is on screen, and only after the author asks** ("Show QR code" per running game), because a phone camera picks the wrong one when there are two. The editor needs the player's address (for the link); in development it is an editable field remembered in the browser, and it must be configuration once hosted.
   **7a. Hunt-first (decided 2026-12-09, built in milestones 1 to 8).** Make the Hunt the thing you edit and a Blueprint a reusable fragment (3.1, 3.6, 3.7, 4.2, 6). Milestones, each reviewed before the next:
   1. *Domain unification* (done): `Plan` base with `Hunt` and `Blueprint`, the `none` image kind instead of slots, `Missing()` per block type, `PlanValidator`, snapshot from the hunt. The API only compiles against it; the endpoints and the migration are milestone 4.
   2. *Fragments:* lift and add by copy, id remapping, left-out report, private images cleared, lineage.
   3. *Entry:* hunt start token, start and join both open the start scene, session cap, idle expiry, role-less landing in the start scene.
   4. *API and migration:* content endpoints shared by hunts and blueprints, lift, add, start, validation, the kind-aware image check, localisation, and one migration that drops the old tables (dev data is thrown away: nothing was released).
   5. *Editor (done):* edit a hunt, to-do panel, lift (a checklist of scenes, not a selection on the graph), blueprint list and add with connect hints, "new hunt from a blueprint", QR section (start and join), start card in the printables.
   6. *Player (done):* the `?s=` flow, one-scan landing, role choice as a block, and the continue-or-new choice when the same hunt's start code is scanned again.
   7. *Docs (done):* README and CLAUDE.md follow the code.
   8b. *Publishing, details and merge (done, 2026-12-12):* recipes stop being a concept (7.2). Any author publishes a Blueprint; details are optional columns plus `blueprint_materials` on every Blueprint (the `RecipeJson` column is converted by the `BlueprintDetails` migration); the list filters by language; one scene of a readable Blueprint merges into a scene; setup blocks gain the `handout` section, printed in the sheets for the children. Editor: publish and details on the blueprint page, a merge panel on the scene page, the add list's "published by others".
   8. *Recipes as Blueprints (done):* the merge described in 7.2. Public blueprints (`IsPublic`, loaded by `db/recipe-blueprints.sql`), the `recipe` metadata column, the recipe endpoints and catalogue recipe files removed, and the editor lists recipes (with age, prep time and materials) next to your own blueprints.
8. **Dogfood:** run one of your own hunts with your children. Record what hurt.
9. **Ready-made blueprints:** content, not a new mechanism. The first complete, multi-scene public Blueprints (candidates: the 2021 advent calendar, the 2022 crafting world), one row per language, loaded like the recipes (`db/`) and added with the lift-and-add model of 7a. (The editor's add list now groups them as "published by others", with a language filter, so nothing stands in the way.)
10. **Discovery:** inventory-based recipe search.
11. **AI assist** (optional).
12. **Sharing and lineage UI, then SaaS and billing.**

Benchmark for v1: it should be able to reproduce one of your own earlier hunts end to end (suggested: 2023 for the two-track structure and the physical booklet, then the 2022 crafting world as a stress test of the rules engine).

## 12. Risks and open questions

- **Rules engine scope creep.** A general engine could swallow the project before the first simple hunt works. Mitigation: ship the small condition/effect set in 3.3, build the linear generator first, and keep the 2024-style world as a stretch benchmark.
- **Complexity for ordinary parents.** Rules are hidden behind blueprints and the linear editor. Every simple feature must be buildable without seeing rules.
- **Debuggability.** Free-form rules can be mysterious; the "why is this locked?" inspector is part of phase 2, not an extra.
- **Unsolvable hunts.** The validator can only check the simple subset reliably; free-form rules produce warnings.
- **Physical steps are unobserved.** Difficulty miscalculation (the piano melody) is caught by the run book's rescue ladder and assumed-knowledge notes, not by the system.
- **Fragmented QR robustness:** lost or misplaced pieces break the hunt. Always offer a typed fallback code, and make fragments error-tolerant so partial scans fail clearly.
- **Answer leakage:** keep all answers server-side; audit each puzzle type's validation mode.
- **Outdoor connectivity:** the player app needs a signal. Decide later whether to add offline support (PWA), possibly just for cached current-Scene content.
- **Print accuracy:** QR size and contrast must hold up on home printers. Provide print-size guidance and a test page.
- **Catalogue effort:** the quality of the product depends on the recipe catalogue. Start small, grow from real hunts.
- **Minors' data:** the "collect nothing" rule must be enforced in logging too.
- **Decided:** PostgreSQL; declarative JSON rules (visual editor later); shared Sessions with minimal Characters in v1; monetisation ignored, at most an external pay-what-you-want link; the name WheeHunts is kept; host on a whee.dk subdomain.
- **Open, deferred:** hosting region, and who legally operates the service (you as a private person or a registered business). That decides who is responsible for the terms, the privacy policy and any payments, so check it with the responsible adviser before real money or other people's accounts are involved.

## Appendix A. Worked examples

### A.1 A 2021-style linear hunt (the simple case)
Scenes: S1 (virtual, the start page), S2 (physical: the chessboard in the hall), S3 (virtual: the wire-cut page), S4 (physical: padlocked box), S5 (virtual: finish).
- S1 -> clue (printed riddle) -> S2. S2 yields the Secret *code word* "JULEAND" (from the board state).
- S3 is entered via a **QR entry** found in the box under the board; the `wire-cut` Puzzle has a printed manual (companion). Solved -> Effect: reveal a QR on screen for 3 seconds (Entry point of S4's clue) and set State `wires_done`.
- S4: a padlock whose code is the Secret `lock_code` (Hunt value 4817). Opening it yields the Entry point of S5.
- The editor generated one State flag per step and the Interactions between them; the author only filled Slots. Setup manual: print 3 QR cards, drill nothing, hide 2 cards, set the lock to 4817, photograph the hall for step 1. Run book: S2 rescue ladder = "look at the white king", then the move list, then hand over the card.

### A.2 The 2022 crafting world (open, no required order)
Scenes: 17 tiny virtual `resource-node` Scenes, each with an Entry point on a QR card at a real place, plus a `crafting` Scene.
- Each node: Trigger scene opened; Condition `now - lastSeen > 120s`; Effect grant Item (`log`, `iron`, ...); Effect set `lastSeen`. Otherwise show the "come back in N seconds" view.
- Crafting is a Puzzle type with a recipe table in config; its outcome Effects set `cake_crafted`. No Connections are enforced.
- State is in the Session, so a team of several phones shares one inventory (the 2022 version kept it in one browser).

### A.3 The 2024 dungeon (stretch benchmark)
Scenes are rooms with real places and Entry points. Connections encode adjacency; enforcement is on ("wrong way"). Characters (priest, thief, berserker) each have attributes. Interactions: pay the guard (spend coin, set flag), throw rope (thief only), bless water (priest only), attack the dragon (needs the shaman smoke flag), and a passage that blocks if another Character is in it. All fit Conditions and Effects in 3.3; the abilities and cross-Character conditions are the parts deferred from v1.

### A.4 A physical Scene: the padlocked CD cover
Scene `cd_cover` (physical). Recipe: printed inlay with hints on the sides and the back track list, a drilled hole through the case, a padlock. Needs: printer, drill, padlock, CD case. Start state: locked with `{lock_code}`. The Secret it yields: the padlock opens the case, which holds a CD with an audio recording telling where the next QR is (Clue, delivery channel `audio`, asset `recording.mp3`). Setup manual: print the inlay, drill (safety note), burn the CD, set the lock, hide, photograph. Run book: ladder = hint on the side, the track-list clue, the lock code; assumed knowledge: none. Reset: relock, put the CD back.
