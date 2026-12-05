import { ApiError } from './ApiError'
import type { Api, Block, Blueprint, BlueprintSummary, Connection, CurrentUser, Hunt, HuntSummary, Scene, Session, SetupBlock } from './types'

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

export const sampleUser: CurrentUser = { userId: 'u1', email: 'parent@example.com', displayName: 'Sample Parent', isPlatformAdmin: false }

export function sampleBlueprint(): Blueprint {
  const scene = (title: string, text: string, medium: Scene['medium'] = 'Virtual'): Scene => ({
    id: id(),
    title,
    description: null,
    medium,
    place: null,
    blocks: [{ id: `text-${id().slice(0, 8)}`, type: 'text', config: { text, style: 'body' } }],
    setupBlocks: [],
  })
  const scenes = [
    scene('The garden gate', 'Welcome, adventurers! Find the red bucket.'),
    scene('The shed', 'Look under the third flowerpot.', 'Hybrid'),
    scene('The kitchen drawer', ''),
  ]
  return {
    id: id(),
    title: 'Summer treasure hunt',
    description: 'A short hunt for a sunny afternoon.',
    language: 'da',
    startSceneId: scenes[0].id,
    scenes,
    connections: [],
    characters: [],
    items: [],
    rules: {},
    createdAt: now(),
    updatedAt: now(),
  }
}

/** An in-memory server for Storybook and quick experiments. Behaves like the real one, minus validation depth. */
export function createMockApi(options: MockApiOptions = {}): Api {
  const { delay = 400, failBlocks = false } = options
  let user = options.user === undefined ? sampleUser : options.user
  const blueprints = new Map((options.blueprints ?? [sampleBlueprint()]).map((b) => [b.id, b]))
  const hunts = new Map((options.hunts ?? []).map((h) => [h.id, h]))
  const sessions: Session[] = []
  const uploads = new Map<string, string>()
  const privateUploads = new Set<string>()
  const photos = new Map<string, string>() // `${huntId}/${slot}` -> media id

  const wait = () => new Promise((resolve) => setTimeout(resolve, delay))
  const notFound = () => new ApiError(404, null, 'Not found')
  const blueprint = (bid: string) => blueprints.get(bid) ?? (() => { throw notFound() })()
  const scene = (bid: string, sid: string) => blueprint(bid).scenes.find((s) => s.id === sid) ?? (() => { throw notFound() })()
  const hunt = (hid: string) => hunts.get(hid) ?? (() => { throw notFound() })()
  const touch = (b: Blueprint) => { b.updatedAt = now(); return structuredClone(b) }
  /** The slots of a plan: every `{ kind: 'slot', slot }` in a scene's blocks or an item's icon. */
  const slotsOf = (b: Blueprint): string[] => {
    const found = new Set<string>()
    const walk = (node: unknown) => {
      if (Array.isArray(node)) node.forEach(walk)
      else if (node && typeof node === 'object') {
        const o = node as Record<string, unknown>
        if (o.kind === 'slot' && typeof o.slot === 'string') found.add(o.slot)
        Object.values(o).forEach(walk)
      }
    }
    walk(b.scenes.map((s) => s.blocks))
    walk(b.items)
    return [...found].sort()
  }
  /** Brings a hunt's slots and issues up to date with its plan and its photos. */
  const withSlots = (h: Hunt): Hunt => {
    h.slots = slotsOf(blueprint(h.blueprintId)).map((slot) => ({ slot, mediaId: photos.get(`${h.id}/${slot}`) ?? null }))
    h.issues = h.slots.filter((s) => s.mediaId === null).map((s) => ({ severity: 'warning', code: 'hunt.slot.missing', subject: s.slot }))
    return h
  }
  const cards = (b: Blueprint, existing: Hunt['entryPoints'] = []) =>
    b.scenes.map((s) => existing.find((e) => e.sceneId === s.id) ?? { id: id(), sceneId: s.id, sceneTitle: s.title, token: id().replaceAll('-', ''), code: id().replaceAll('-', '').slice(0, 8).toUpperCase() })

  return {
    async me() { await wait(); return user },
    async login() { await wait(); user = sampleUser },
    async register(email, displayName) { await wait(); user = { ...sampleUser, email, displayName } },
    async logout() { await wait(); user = null },

    async listBlueprints() {
      await wait()
      return [...blueprints.values()].map<BlueprintSummary>((b) => ({
        id: b.id, title: b.title, description: b.description, language: b.language, sceneCount: b.scenes.length, updatedAt: b.updatedAt,
      }))
    },
    async createBlueprint(input) {
      await wait()
      const b: Blueprint = { id: id(), ...input, startSceneId: null, scenes: [], connections: [], characters: [], items: [], rules: {}, createdAt: now(), updatedAt: now() }
      blueprints.set(b.id, b)
      return structuredClone(b)
    },
    async getBlueprint(bid) { await wait(); return structuredClone(blueprint(bid)) },
    async updateBlueprint(bid, input) { await wait(); return touch(Object.assign(blueprint(bid), input)) },
    async deleteBlueprint(bid) {
      await wait()
      if ([...hunts.values()].some((h) => h.blueprintId === bid)) {
        throw new ApiError(409, 'blueprint.in-use', 'This blueprint has hunts. Delete the hunts first.')
      }
      blueprints.delete(bid)
    },
    async setStartScene(bid, sid) { await wait(); const b = blueprint(bid); b.startSceneId = sid; return touch(b) },
    async setCharacters(bid, characters) {
      await wait()
      const ids = characters.map((c) => c.id)
      const dup = ids.findIndex((x, i) => ids.indexOf(x) !== i)
      if (dup >= 0) throw new ApiError(400, 'rules.duplicate-id', `Character id '${ids[dup]}' is used twice.`, { path: `$[${dup}].id` })
      const b = blueprint(bid)
      b.characters = structuredClone(characters)
      return touch(b)
    },
    async connect(bid, from, to, enforced) {
      await wait()
      const b = blueprint(bid)
      scene(bid, from)
      scene(bid, to)
      if (from === to) throw new ApiError(400, 'connection.self', 'A scene cannot connect to itself.')
      if (b.connections.some((c) => c.fromSceneId === from && c.toSceneId === to)) {
        throw new ApiError(400, 'connection.duplicate', 'These scenes are already connected in that direction.')
      }
      const c: Connection = { id: id(), fromSceneId: from, toSceneId: to, enforced, unlockWhen: null }
      b.connections.push(c)
      touch(b)
      return structuredClone(c)
    },
    async disconnect(bid, cid) {
      await wait()
      const b = blueprint(bid)
      b.connections = b.connections.filter((c) => c.id !== cid)
      touch(b)
    },
    async updateConnection(bid, cid, settings) {
      await wait()
      const b = blueprint(bid)
      const c = b.connections.find((x) => x.id === cid) ?? (() => { throw notFound() })()
      if (settings.unlockWhen && !settings.enforced) {
        throw new ApiError(400, 'connection.unlock.not-enforced', 'Only an enforced connection can have an unlock condition.')
      }
      const type = settings.unlockWhen?.type
      if (settings.unlockWhen && !knownConditions.includes(String(type))) {
        throw new ApiError(400, type === undefined ? 'rules.missing-property' : 'rules.unknown-type', `Unknown condition type '${String(type)}'.`, { path: '$.unlockWhen.type' })
      }
      c.enforced = settings.enforced
      c.unlockWhen = settings.unlockWhen ? structuredClone(settings.unlockWhen) : null
      touch(b)
      return structuredClone(c)
    },
    async validateBlueprint(bid) {
      await wait()
      // The real validator also judges locks and items; the mock only finds scenes nobody can reach.
      const b = blueprint(bid)
      const gated = new Set(b.connections.filter((c) => c.enforced).map((c) => c.toSceneId))
      const reached = new Set(b.scenes.filter((s) => !gated.has(s.id) || s.id === b.startSceneId).map((s) => s.id))
      for (let grew = true; grew;) {
        grew = false
        for (const c of b.connections) if (reached.has(c.fromSceneId) && !reached.has(c.toSceneId)) { reached.add(c.toSceneId); grew = true }
      }
      return b.scenes.filter((s) => !reached.has(s.id)).map((s) => ({ severity: 'warning' as const, code: 'scene.unreachable', subject: s.id }))
    },
    async setRules(bid, rules) {
      await wait()
      // The real server checks every rule; the mock only catches the mistake the stories use.
      const bad = (rules.interactions ?? []).findIndex((i) => typeof i.on?.type !== 'string')
      if (bad >= 0) throw new ApiError(400, 'rules.missing-property', 'This property is required.', { path: `$.interactions[${bad}].on.type` })
      const b = blueprint(bid)
      b.rules = structuredClone(rules)
      return touch(b)
    },
    async setItems(bid, items) {
      await wait()
      const ids = items.map((i) => i.id)
      const dup = ids.findIndex((x, i) => ids.indexOf(x) !== i)
      if (dup >= 0) throw new ApiError(400, 'rules.duplicate-id', `Item id '${ids[dup]}' is used twice.`, { path: `$[${dup}].id` })
      const b = blueprint(bid)
      b.items = structuredClone(items)
      return touch(b)
    },

    async addScene(bid, input) {
      await wait()
      const b = blueprint(bid)
      const s: Scene = { id: id(), ...input, blocks: [], setupBlocks: [] }
      b.scenes.push(s)
      b.startSceneId ??= s.id
      touch(b)
      return structuredClone(s)
    },
    async updateScene(bid, sid, input) { await wait(); const s = Object.assign(scene(bid, sid), input); touch(blueprint(bid)); return structuredClone(s) },
    async removeScene(bid, sid) {
      await wait()
      const b = blueprint(bid)
      b.scenes = b.scenes.filter((s) => s.id !== sid)
      if (b.startSceneId === sid) b.startSceneId = b.scenes[0]?.id ?? null
      touch(b)
    },
    async setSetupBlocks(bid, sid, blocks: SetupBlock[]) {
      await wait()
      const s = scene(bid, sid)
      s.setupBlocks = structuredClone(blocks)
      touch(blueprint(bid))
      return structuredClone(s)
    },
    async uploadImage(file, visibility) {
      await wait()
      // A story has no Media: remember the file in the browser so the preview shows what was picked.
      const mediaId = id()
      uploads.set(mediaId, URL.createObjectURL(file))
      if (visibility === 'private') privateUploads.add(mediaId)
      return { id: mediaId, width: 0, height: 0, thumb: uploads.get(mediaId)!, display: uploads.get(mediaId)! }
    },
    mediaUrl: (mediaId) => uploads.get(mediaId) ?? placeholderImage,
    async setBlocks(bid, sid, blocks: Block[]) {
      await wait()
      if (failBlocks && blocks.length > 0) {
        throw new ApiError(400, 'rules.invalid-value', 'The text must not be empty (mock error).', { path: '$[0].text' })
      }
      const s = scene(bid, sid)
      s.blocks = structuredClone(blocks)
      touch(blueprint(bid))
      return structuredClone(s)
    },

    async listHunts() {
      await wait()
      return [...hunts.values()].map<HuntSummary>((h) => ({ id: h.id, blueprintId: h.blueprintId, name: h.name, entryPointCount: h.entryPoints.length, updatedAt: h.updatedAt }))
    },
    async createHunt(bid, name) {
      await wait()
      const b = blueprint(bid)
      const h: Hunt = { id: id(), blueprintId: bid, name: name || b.title, entryPoints: cards(b), slots: [], issues: [], createdAt: now(), updatedAt: now() }
      hunts.set(h.id, h)
      return structuredClone(withSlots(h))
    },
    async getHunt(hid) { await wait(); return structuredClone(withSlots(hunt(hid))) },
    async deleteHunt(hid) { await wait(); hunts.delete(hid) },
    async syncEntryPoints(hid) {
      await wait()
      const h = hunt(hid)
      h.entryPoints = cards(blueprint(h.blueprintId), h.entryPoints)
      return structuredClone(withSlots(h))
    },
    async setHuntSlotPhoto(hid, slot, mediaId) {
      await wait()
      const h = hunt(hid)
      if (!slotsOf(blueprint(h.blueprintId)).includes(slot)) throw new ApiError(404, 'hunt.slot.unknown', 'The plan has no picture slot with that name.')
      if (!privateUploads.has(mediaId)) throw new ApiError(400, 'hunt.slot.photo-unavailable', 'That photo does not exist or is not yours.')
      photos.set(`${hid}/${slot}`, mediaId)
      return structuredClone(withSlots(h))
    },
    async clearHuntSlotPhoto(hid, slot) {
      await wait()
      const h = hunt(hid)
      if (!slotsOf(blueprint(h.blueprintId)).includes(slot)) throw new ApiError(404, 'hunt.slot.unknown', 'The plan has no picture slot with that name.')
      photos.delete(`${hid}/${slot}`)
      return structuredClone(withSlots(h))
    },
    async listSessions(hid) { await wait(); return structuredClone(sessions.filter((s) => s.huntId === hid)) },
    async startSession(hid) {
      await wait()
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
