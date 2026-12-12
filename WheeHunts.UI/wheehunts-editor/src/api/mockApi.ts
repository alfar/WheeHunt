import { ApiError } from './ApiError'
import type {
  Api, Block, Blueprint, BlueprintSummary, Connection, CurrentUser, Hunt, HuntSummary, Plan, PlanRef, Scene, Session, SetupBlock, ValidationIssue,
} from './types'

/** A grey 2x2 sprite-friendly picture (coloured quarters) shown for an uploaded image the mock does not know. */
export const placeholderImage = `data:image/svg+xml,${encodeURIComponent(
  '<svg xmlns="http://www.w3.org/2000/svg" width="200" height="200"><rect width="100" height="100" fill="#ef4444"/><rect x="100" width="100" height="100" fill="#3b82f6"/><rect y="100" width="100" height="100" fill="#eab308"/><rect x="100" y="100" width="100" height="100" fill="#22c55e"/></svg>',
)}`

export interface MockApiOptions {
  user?: CurrentUser | null
  blueprints?: Blueprint[]
  hunts?: Hunt[]
  /** Milliseconds each call takes, so "saving..." is visible in stories. */
  delay?: number
  /** Makes saving blocks fail with a content error on the first block, like the real validator would. */
  failBlocks?: boolean
}

/** The condition types the server knows (RuleParser), so the mock can refuse an unknown one like the real server does. */
const knownConditions = [
  'all', 'any', 'not', 'state', 'hasItem', 'characterAttribute', 'previousScene', 'characterAt', 'isCharacter', 'dateWindow', 'elapsed', 'secretPresented',
]

const id = () => crypto.randomUUID()
const now = () => new Date().toISOString()
const token = () => id().replaceAll('-', '').slice(0, 22)

export const sampleUser: CurrentUser = { userId: 'u1', email: 'parent@example.com', displayName: 'Sample Parent', isPlatformAdmin: false }

function sampleScenes(): Scene[] {
  const scene = (title: string, text: string, medium: Scene['medium'] = 'Virtual'): Scene => ({
    id: id(),
    title,
    description: null,
    medium,
    place: null,
    blocks: [{ id: `text-${id().slice(0, 8)}`, type: 'text', config: { text, style: 'body' } }],
    setupBlocks: [],
  })
  return [
    scene('The garden gate', 'Welcome, adventurers! Find the red bucket.'),
    scene('The shed', 'Look under the third flowerpot.', 'Hybrid'),
    scene('The kitchen drawer', ''),
  ]
}

export function sampleBlueprint(): Blueprint {
  const scenes = sampleScenes()
  return {
    id: id(),
    kind: 'blueprint',
    title: 'Summer treasure hunt',
    description: 'A short hunt for a sunny afternoon.',
    language: 'da',
    startSceneId: scenes[0].id,
    scenes,
    connections: [],
    characters: [],
    items: [],
    rules: {},
    entrySceneId: null,
    exitSceneId: null,
    createdAt: now(),
    updatedAt: now(),
  }
}

/** A built-in recipe: a public blueprint of one physical scene that belongs to someone else, so it can be added but not changed. */
export function sampleRecipe(): Blueprint {
  const scene: Scene = {
    id: id(), title: 'Padlocked box', description: null, medium: 'Physical', place: null, blocks: [],
    setupBlocks: [{ id: 'build', section: 'setup', type: 'text', config: { text: 'Put the next clue in the box and set the lock.' } }],
  }
  return {
    id: id(), kind: 'blueprint', title: 'Padlocked box', description: 'A box with a combination lock. The code from an earlier step opens it.', language: null, // the real ones come once per language
    startSceneId: scene.id, scenes: [scene], connections: [], characters: [], items: [], rules: {}, entrySceneId: scene.id, exitSceneId: scene.id,
    isPublic: true, mine: false,
    recipe: { ageMin: 5, ageMax: 14, prepMinutes: 10, materials: [{ id: 'padlock-3-digit', quantity: 1, optional: false }, { id: 'paper', quantity: 1, optional: true }], tools: ['printer'], yields: 'code-word', reusable: true },
    createdAt: now(), updatedAt: now(),
  }
}

export function sampleHunt(): Hunt {
  const scenes = sampleScenes()
  return {
    id: id(),
    kind: 'hunt',
    title: 'Summer treasure hunt',
    description: 'A short hunt for a sunny afternoon.',
    language: 'da',
    startSceneId: scenes[0].id,
    scenes,
    connections: [],
    characters: [],
    items: [],
    rules: {},
    entryPoints: cards(scenes),
    startToken: token(),
    maxActiveSessions: 5,
    createdAt: now(),
    updatedAt: now(),
  }
}

/** A card for every scene; cards that exist keep their token, as on the server. */
function cards(scenes: Scene[], existing: Hunt['entryPoints'] = []): Hunt['entryPoints'] {
  return scenes.map((s) => {
    const card = existing.find((e) => e.sceneId === s.id)
    return card ? { ...card, sceneTitle: s.title } : { id: id(), sceneId: s.id, sceneTitle: s.title, token: token(), code: id().replaceAll('-', '').slice(0, 8).toUpperCase() }
  })
}

/** Every block of a scene, containers included. */
const flatten = (blocks: Block[]): Block[] => blocks.flatMap((b) => [b, ...Object.values(b.children ?? {}).flatMap(flatten)])

/** What a hunt still has to fill in: an image block with no picture, a code word with no answer. Like the server's `Missing`. */
function todo(hunt: Hunt): ValidationIssue[] {
  const issues: ValidationIssue[] = []
  for (const scene of hunt.scenes) {
    for (const block of flatten(scene.blocks)) {
      const image = block.config.image as { kind?: string; mediaId?: string; url?: string } | undefined
      const empty = image?.kind === 'none' || (image?.kind === 'asset' && !image.mediaId) || (image?.kind === 'url' && !image.url)
      if ((block.type === 'image' || block.type === 'hint-card') && image && empty) {
        issues.push({ severity: 'warning', code: 'hunt.field.missing', subject: block.id, parameters: { scene: scene.id, field: 'image' } })
      }
      if (block.type === 'code-word' && !String(block.config.answer ?? '').trim()) {
        issues.push({ severity: 'warning', code: 'hunt.field.missing', subject: block.id, parameters: { scene: scene.id, field: 'answer' } })
      }
    }
  }
  return issues
}

/** An in-memory server for Storybook and quick experiments. Behaves like the real one, minus validation depth. */
export function createMockApi(options: MockApiOptions = {}): Api {
  const { delay = 400, failBlocks = false } = options
  let user = options.user === undefined ? sampleUser : options.user
  const plans = new Map<string, Plan>(
    [...(options.blueprints ?? [sampleBlueprint(), sampleRecipe()]), ...(options.hunts ?? [])].map((p) => [p.id, p]),
  )
  const sessions: Session[] = []
  const uploads = new Map<string, string>()

  const wait = () => new Promise((resolve) => setTimeout(resolve, delay))
  const notFound = () => new ApiError(404, null, 'Not found')
  /** A hunt is not found under /blueprints, nor a blueprint under /hunts, like on the server. */
  const plan = (ref: PlanRef) => {
    const p = plans.get(ref.id)
    if (!p || p.kind !== ref.kind) throw notFound()
    return p
  }
  const hunt = (hid: string) => plan({ kind: 'hunt', id: hid }) as Hunt
  const scene = (ref: PlanRef, sid: string) => plan(ref).scenes.find((s) => s.id === sid) ?? (() => { throw notFound() })()
  const touch = (p: Plan) => {
    p.updatedAt = now()
    if (p.kind === 'hunt') p.entryPoints = cards(p.scenes, p.entryPoints)
    return structuredClone(p)
  }

  return {
    async me() { await wait(); return user },
    async login() { await wait(); user = sampleUser },
    async register(email, displayName) { await wait(); user = { ...sampleUser, email, displayName } },
    async logout() { await wait(); user = null },

    async listBlueprints() {
      await wait()
      return [...plans.values()].filter((p): p is Blueprint => p.kind === 'blueprint').map<BlueprintSummary>((b) => ({
        id: b.id, title: b.title, description: b.description, language: b.language, sceneCount: b.scenes.length, updatedAt: b.updatedAt,
        isPublic: b.isPublic ?? false, mine: b.mine ?? true, recipe: b.recipe ?? null,
      }))
    },
    async listMaterials() {
      await wait()
      return [
        { id: 'paper', kind: 'material', name: 'Paper' },
        { id: 'padlock-3-digit', kind: 'material', name: 'Padlock, 3 digits' },
        { id: 'printer', kind: 'tool', name: 'Printer' },
      ]
    },
    async createBlueprint(input) {
      await wait()
      const b: Blueprint = {
        id: id(), kind: 'blueprint', ...input, startSceneId: null, scenes: [], connections: [], characters: [], items: [], rules: {},
        entrySceneId: null, exitSceneId: null, createdAt: now(), updatedAt: now(),
      }
      plans.set(b.id, b)
      return structuredClone(b)
    },
    async listHunts() {
      await wait()
      return [...plans.values()].filter((p): p is Hunt => p.kind === 'hunt').map<HuntSummary>((h) => ({
        id: h.id,
        title: h.title,
        sceneCount: h.scenes.length,
        entryPointCount: h.entryPoints.length,
        activeSessionCount: sessions.filter((s) => s.huntId === h.id && s.status === 'Active').length,
        updatedAt: h.updatedAt,
      }))
    },
    async createHunt(input) {
      await wait()
      const { blueprintId, ...details } = input
      const source = blueprintId ? (plan({ kind: 'blueprint', id: blueprintId }) as Blueprint) : null
      // A copy: the scenes get new ids and nothing links back to the blueprint.
      const scenes = source ? structuredClone(source.scenes).map((s) => ({ ...s, id: id() })) : []
      const h: Hunt = {
        id: id(), kind: 'hunt', ...details, startSceneId: scenes[0]?.id ?? null, scenes, connections: [],
        characters: structuredClone(source?.characters ?? []), items: structuredClone(source?.items ?? []), rules: structuredClone(source?.rules ?? {}),
        entryPoints: cards(scenes), startToken: token(), maxActiveSessions: 5, createdAt: now(), updatedAt: now(),
      }
      plans.set(h.id, h)
      return structuredClone(h)
    },
    async getHunt(hid) { await wait(); return structuredClone(hunt(hid)) },
    async getBlueprint(bid) { await wait(); return structuredClone(plan({ kind: 'blueprint', id: bid }) as Blueprint) },

    async updatePlan(ref, input) { await wait(); return touch(Object.assign(plan(ref), input)) },
    async deletePlan(ref) {
      await wait()
      plan(ref)
      plans.delete(ref.id)
      if (ref.kind === 'hunt') sessions.splice(0, sessions.length, ...sessions.filter((s) => s.huntId !== ref.id))
    },
    async setStartScene(ref, sid) { await wait(); const p = plan(ref); p.startSceneId = sid; return touch(p) },
    async setCharacters(ref, characters) {
      await wait()
      const ids = characters.map((c) => c.id)
      const dup = ids.findIndex((x, i) => ids.indexOf(x) !== i)
      if (dup >= 0) throw new ApiError(400, 'rules.duplicate-id', `Character id '${ids[dup]}' is used twice.`, { path: `$[${dup}].id` })
      const p = plan(ref)
      p.characters = structuredClone(characters)
      return touch(p)
    },
    async connect(ref, from, to, enforced) {
      await wait()
      const p = plan(ref)
      scene(ref, from)
      scene(ref, to)
      if (from === to) throw new ApiError(400, 'connection.self', 'A scene cannot connect to itself.')
      if (p.connections.some((c) => c.fromSceneId === from && c.toSceneId === to)) {
        throw new ApiError(400, 'connection.duplicate', 'These scenes are already connected in that direction.')
      }
      const c: Connection = { id: id(), fromSceneId: from, toSceneId: to, enforced, unlockWhen: null }
      p.connections.push(c)
      touch(p)
      return structuredClone(c)
    },
    async disconnect(ref, cid) {
      await wait()
      const p = plan(ref)
      p.connections = p.connections.filter((c) => c.id !== cid)
      touch(p)
    },
    async updateConnection(ref, cid, settings) {
      await wait()
      const p = plan(ref)
      const c = p.connections.find((x) => x.id === cid) ?? (() => { throw notFound() })()
      if (settings.unlockWhen && !settings.enforced) {
        throw new ApiError(400, 'connection.unlock.not-enforced', 'Only an enforced connection can have an unlock condition.')
      }
      const type = settings.unlockWhen?.type
      if (settings.unlockWhen && !knownConditions.includes(String(type))) {
        throw new ApiError(400, type === undefined ? 'rules.missing-property' : 'rules.unknown-type', `Unknown condition type '${String(type)}'.`, { path: '$.unlockWhen.type' })
      }
      c.enforced = settings.enforced
      c.unlockWhen = settings.unlockWhen ? structuredClone(settings.unlockWhen) : null
      touch(p)
      return structuredClone(c)
    },
    async validatePlan(ref) {
      await wait()
      // The real validator also judges locks and items; the mock finds scenes nobody can reach and, for a hunt, what is still to do.
      const p = plan(ref)
      const gated = new Set(p.connections.filter((c) => c.enforced).map((c) => c.toSceneId))
      const reached = new Set(p.scenes.filter((s) => !gated.has(s.id) || s.id === p.startSceneId).map((s) => s.id))
      for (let grew = true; grew;) {
        grew = false
        for (const c of p.connections) if (reached.has(c.fromSceneId) && !reached.has(c.toSceneId)) { reached.add(c.toSceneId); grew = true }
      }
      const issues: ValidationIssue[] = p.scenes.filter((s) => !reached.has(s.id)).map((s) => ({ severity: 'warning', code: 'scene.unreachable', subject: s.id }))
      return p.kind === 'hunt' ? [...issues, ...todo(p)] : issues
    },
    async setRules(ref, rules) {
      await wait()
      // The real server checks every rule; the mock only catches the mistake the stories use.
      const bad = (rules.interactions ?? []).findIndex((i) => typeof i.on?.type !== 'string')
      if (bad >= 0) throw new ApiError(400, 'rules.missing-property', 'This property is required.', { path: `$.interactions[${bad}].on.type` })
      const p = plan(ref)
      p.rules = structuredClone(rules)
      return touch(p)
    },
    async setItems(ref, items) {
      await wait()
      const ids = items.map((i) => i.id)
      const dup = ids.findIndex((x, i) => ids.indexOf(x) !== i)
      if (dup >= 0) throw new ApiError(400, 'rules.duplicate-id', `Item id '${ids[dup]}' is used twice.`, { path: `$[${dup}].id` })
      const p = plan(ref)
      p.items = structuredClone(items)
      return touch(p)
    },

    async addScene(ref, input) {
      await wait()
      const p = plan(ref)
      const s: Scene = { id: id(), ...input, blocks: [], setupBlocks: [] }
      p.scenes.push(s)
      p.startSceneId ??= s.id
      touch(p)
      return structuredClone(s)
    },
    async updateScene(ref, sid, input) { await wait(); const s = Object.assign(scene(ref, sid), input); touch(plan(ref)); return structuredClone(s) },
    async removeScene(ref, sid) {
      await wait()
      const p = plan(ref)
      p.scenes = p.scenes.filter((s) => s.id !== sid)
      if (p.startSceneId === sid) p.startSceneId = p.scenes[0]?.id ?? null
      touch(p)
    },
    async setSetupBlocks(ref, sid, blocks: SetupBlock[]) {
      await wait()
      const s = scene(ref, sid)
      s.setupBlocks = structuredClone(blocks)
      touch(plan(ref))
      return structuredClone(s)
    },
    async uploadImage(file) {
      await wait()
      // A story has no Media: remember the file in the browser so the preview shows what was picked.
      const mediaId = id()
      uploads.set(mediaId, URL.createObjectURL(file))
      return { id: mediaId, width: 0, height: 0, thumb: uploads.get(mediaId)!, display: uploads.get(mediaId)! }
    },
    mediaUrl: (mediaId) => uploads.get(mediaId) ?? placeholderImage,
    async setBlocks(ref, sid, blocks: Block[]) {
      await wait()
      if (failBlocks && blocks.length > 0) {
        throw new ApiError(400, 'rules.invalid-value', 'The text must not be empty (mock error).', { path: '$[0].text' })
      }
      const s = scene(ref, sid)
      s.blocks = structuredClone(blocks)
      touch(plan(ref))
      return structuredClone(s)
    },

    async syncEntryPoints(hid) {
      await wait()
      const h = hunt(hid)
      h.entryPoints = cards(h.scenes, h.entryPoints)
      return structuredClone(h)
    },
    async regenerateStartToken(hid) {
      await wait()
      const h = hunt(hid)
      h.startToken = token()
      return touch(h) as Hunt
    },
    async setMaxActiveSessions(hid, max) {
      await wait()
      if (!Number.isInteger(max) || max < 1 || max > 50) {
        throw new ApiError(400, 'hunt.sessions.max', 'The number of games at once must be from 1 to 50.', { min: 1, max: 50 })
      }
      const h = hunt(hid)
      h.maxActiveSessions = max
      return touch(h) as Hunt
    },
    async liftScenes(hid, input) {
      await wait()
      const h = hunt(hid)
      const chosen = h.scenes.filter((s) => input.sceneIds.includes(s.id))
      if (chosen.length === 0) throw new ApiError(400, 'blueprint.lift.empty', 'Choose at least one scene.', {})
      const ids = new Set(chosen.map((s) => s.id))
      // The mock is rough: a rule that names a scene which stays behind is reported, the rest comes along.
      const interactions = h.rules.interactions ?? []
      const outside = (rule: unknown) => h.scenes.some((s) => !ids.has(s.id) && JSON.stringify(rule).includes(s.id))
      const leftOut = interactions.filter(outside).map((r) => ({ kind: 'rule', id: r.id, reason: 'outside' }))
      const b: Blueprint = {
        id: id(), kind: 'blueprint', title: input.title, description: input.description, language: h.language,
        startSceneId: null, scenes: structuredClone(chosen), connections: structuredClone(h.connections.filter((c) => ids.has(c.fromSceneId) && ids.has(c.toSceneId))),
        characters: structuredClone(h.characters), items: structuredClone(h.items),
        rules: { ...structuredClone(h.rules), interactions: structuredClone(interactions.filter((r) => !outside(r))) },
        entrySceneId: null, exitSceneId: null, createdAt: now(), updatedAt: now(),
      }
      b.startSceneId = b.scenes[0].id
      plans.set(b.id, b)
      return { blueprint: structuredClone(b), leftOut }
    },
    async addBlueprint(hid, bid) {
      await wait()
      const h = hunt(hid)
      const b = plan({ kind: 'blueprint', id: bid }) as Blueprint
      const map: Record<string, string> = {}
      const copies = structuredClone(b.scenes).map((s) => {
        map[s.id] = id()
        return { ...s, id: map[s.id] }
      })
      h.scenes.push(...copies)
      h.connections.push(...structuredClone(b.connections).map((c) => ({ ...c, id: id(), fromSceneId: map[c.fromSceneId], toSceneId: map[c.toSceneId] })))
      h.characters.push(...structuredClone(b.characters).filter((c) => !h.characters.some((x) => x.id === c.id)))
      h.items.push(...structuredClone(b.items).filter((i) => !h.items.some((x) => x.id === i.id)))
      h.startSceneId ??= copies[0]?.id ?? null
      touch(h)
      return {
        hunt: structuredClone(h), scenes: map,
        entrySceneId: b.entrySceneId ? map[b.entrySceneId] ?? null : null,
        exitSceneId: b.exitSceneId ? map[b.exitSceneId] ?? null : null,
      }
    },
    async listSessions(hid) { await wait(); return structuredClone(sessions.filter((s) => s.huntId === hid)) },
    async startSession(hid) {
      await wait()
      hunt(hid)
      const s: Session = {
        id: id(), huntId: hid, joinCode: Math.random().toString(36).slice(2, 8).toUpperCase(), status: 'Active', deviceCount: 0, createdAt: now(), endedAt: null,
      }
      sessions.unshift(s)
      return structuredClone(s)
    },
    async endSession(sid) {
      await wait()
      const s = sessions.find((x) => x.id === sid)
      if (s) { s.status = 'Ended'; s.endedAt = now() }
    },
  }
}
