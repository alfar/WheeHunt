import { ApiError } from './ApiError'
import type { Api, Block, Blueprint, BlueprintSummary, CurrentUser, Hunt, HuntSummary, Scene, Session, SetupBlock } from './types'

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

  const wait = () => new Promise((resolve) => setTimeout(resolve, delay))
  const notFound = () => new ApiError(404, null, 'Not found')
  const blueprint = (bid: string) => blueprints.get(bid) ?? (() => { throw notFound() })()
  const scene = (bid: string, sid: string) => blueprint(bid).scenes.find((s) => s.id === sid) ?? (() => { throw notFound() })()
  const hunt = (hid: string) => hunts.get(hid) ?? (() => { throw notFound() })()
  const touch = (b: Blueprint) => { b.updatedAt = now(); return structuredClone(b) }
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
      const b: Blueprint = { id: id(), ...input, startSceneId: null, scenes: [], connections: [], characters: [], items: [], createdAt: now(), updatedAt: now() }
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
    async uploadImage(file) {
      await wait()
      // A story has no Media: remember the file in the browser so the preview shows what was picked.
      const mediaId = id()
      uploads.set(mediaId, URL.createObjectURL(file))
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
      const h: Hunt = { id: id(), blueprintId: bid, name: name || b.title, entryPoints: cards(b), createdAt: now(), updatedAt: now() }
      hunts.set(h.id, h)
      return structuredClone(h)
    },
    async getHunt(hid) { await wait(); return structuredClone(hunt(hid)) },
    async deleteHunt(hid) { await wait(); hunts.delete(hid) },
    async syncEntryPoints(hid) {
      await wait()
      const h = hunt(hid)
      h.entryPoints = cards(blueprint(h.blueprintId), h.entryPoints)
      return structuredClone(h)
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
