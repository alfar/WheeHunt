import { useContext, useMemo, useState, type ReactNode } from 'react'
import { HandoutSelection } from './handoutSelection'
import { ScissorsIcon } from '@heroicons/react/24/outline'
import { useApi } from '../../api/ApiContext'
import type { MediaReference, MediaSource, Scene, SetupBlock, SetupSection } from '../../api/types'
import { useT, type MessageKey } from '../../i18n/I18n'
import { startLink } from '../../playerUrl'
import { cardLink, cardOf, companionsOf, formatCode, gameOrder, kidsSee, solutionOf, wireManual } from './derive'
import { Paper, type PrintData } from './Paper'
import { ChessBoard } from 'wheehunts-blocks'
import { flattenSetup, handoutPages } from '../scene/setupTree'
import { CipherHandout } from '../ciphers/CipherSheet'
import { plainMessage } from '../ciphers/encode'
import { readCipher, shiftedAlphabet } from '../ciphers/tables'
import { readDiagram } from '../chess/position'
import { CoordinateGridSheet } from '../grid/CoordinateGridSheet'
import { readGrid } from '../grid/model'
import { LetterGridHandout } from '../letters/LetterGridSheet'
import { readLetterGrid } from '../letters/model'
import { cutIntoPieces, PIECE_COUNTS, QrPiece, qrModules, QrSvg, shuffled, type PieceCount } from './qr'

// The printed documents. Every one is laid out for A4 with 10 mm of paper margin; sizes are in mm.

const sceneTitle = (scene: Scene, untitled: string) => scene.title || untitled

function Box() {
  return <span aria-hidden className="mr-2 inline-block h-4 w-4 shrink-0 rounded-sm border-2 border-slate-700 align-[-3px]" />
}

function Check({ children }: { children: ReactNode }) {
  return <li className="flex items-start break-inside-avoid py-1"><Box /><span>{children}</span></li>
}

function H2({ children }: { children: ReactNode }) {
  return <h2 className="mt-6 mb-2 break-after-avoid border-b border-slate-300 pb-1 text-lg font-semibold">{children}</h2>
}

function Warning({ children }: { children: ReactNode }) {
  return <p role="alert" className="rounded-md border border-amber-300 bg-amber-50 p-3 text-sm text-amber-900 print:hidden">{children}</p>
}

/** A parent-only block: text, images, the generated sheets and columns and boxes of them. An unknown kind is skipped, not guessed at. */
export function SetupBlockView({ block, data }: { block: SetupBlock; data?: PrintData }) {
  const selection = useContext(HandoutSelection)
  const body = <SetupBlockBody block={block} data={data} />
  if (!selection) return body
  const selected = selection.selectedId === block.id
  // The innermost block under the pointer is the one picked, so a click does not also pick the block that holds it.
  return (
    <div
      onClick={(e) => { e.stopPropagation(); selection.onSelect(block.id) }}
      className={`cursor-pointer rounded-sm ${selected ? 'outline outline-2 outline-offset-2 outline-teal-500' : 'hover:outline hover:outline-1 hover:outline-offset-2 hover:outline-teal-300'}`}
    >
      {body}
    </div>
  )
}

/** What a box looks like on a handout. `cut` is dashed with a pair of scissors on the border, for a part to cut out. */
function HandoutBox({ block, data }: { block: SetupBlock; data?: PrintData }) {
  const style = block.config.style
  const title = typeof block.config.title === 'string' ? block.config.title : ''
  const look = style === 'cut' ? 'border-2 border-dashed border-slate-500 p-[5mm]'
    : style === 'card' ? 'border border-slate-400 p-[4mm]'
      : style === 'machine' ? 'border border-slate-500 bg-slate-200 p-[4mm]'
        : ''
  return (
    <div className={`relative break-inside-avoid rounded-md ${look}`}>
      {style === 'cut' && <ScissorsIcon aria-hidden className="absolute -top-[3.2mm] left-[8mm] size-[6mm] -rotate-90 bg-white text-slate-600" />}
      {title && <p className="mb-1 font-semibold">{title}</p>}
      <div className="flex flex-col gap-3">
        {(block.children?.default ?? []).map((child) => <SetupBlockView key={child.id} block={child} data={data} />)}
      </div>
    </div>
  )
}

function SetupBlockBody({ block, data }: { block: SetupBlock; data?: PrintData }) {
  const api = useApi()
  const t = useT()
  const c = block.config
  // Two columns side by side, each with its blocks one under the other. Only the sheets for the children have them.
  if (block.type === 'columns') {
    return (
      <div className="grid grid-cols-2 items-start gap-[6mm] break-inside-avoid">
        {(['left', 'right'] as const).map((area) => (
          <div key={area} className="flex min-w-0 flex-col gap-3">
            {(block.children?.[area] ?? []).map((child) => <SetupBlockView key={child.id} block={child} data={data} />)}
          </div>
        ))}
      </div>
    )
  }
  if (block.type === 'box') return <HandoutBox block={block} data={data} />
  // The pieces of a QR code need the plan (the scene's card), which the setup documents do not have.
  if (block.type === 'qr-pieces') {
    return data ? <PiecesHandout data={data} block={block} /> : <p className="border border-dashed border-slate-400 p-3 text-sm text-slate-500">{t('handout.preview.qr')}</p>
  }
  if (block.type === 'cipher') return <CipherHandout config={c} />
  if (block.type === 'coordinate-grid') return <CoordinateGridSheet config={c} />
  if (block.type === 'letter-grid') return <LetterGridHandout config={c} />
  if (block.type === 'chess-diagram') {
    const d = readDiagram(c)
    return <ChessBoard pieces={d.pieces} highlights={d.highlights} coordinates={d.coordinates} className="w-[100mm] break-inside-avoid" />
  }
  if (block.type === 'text' && typeof c.text === 'string') return <p className="whitespace-pre-line">{c.text}</p>
  if (block.type === 'image') {
    const image = c.image as MediaReference | undefined
    const alt = typeof c.alt === 'string' ? c.alt : ''
    const sourceUrl = (s: MediaSource) => (s.kind === 'asset' ? (s.mediaId ? api.mediaUrl(s.mediaId, 'display') : null) : s.url || null)
    // An empty picture (still to do) has nothing to print.
    if (!image || image.kind === 'none') return null
    const url = image.kind === 'sprite' ? sourceUrl(image.sheet) : sourceUrl(image)
    if (!url) return null
    return (
      <figure className="break-inside-avoid">
        {image.kind === 'sprite'
          ? (
              <div
                role="img"
                aria-label={alt}
                className="h-[40mm] w-[40mm]"
                style={{
                  backgroundImage: `url("${url}")`,
                  backgroundSize: `${image.columns * 100}% ${image.rows * 100}%`,
                  backgroundPosition: `${image.columns > 1 ? ((image.index % image.columns) / (image.columns - 1)) * 100 : 0}% ${image.rows > 1 ? (Math.floor(image.index / image.columns) / (image.rows - 1)) * 100 : 0}%`,
                  backgroundRepeat: 'no-repeat',
                }}
              />
            )
          : <img src={url} alt={alt} className="max-h-[80mm] max-w-full" />}
        {typeof c.caption === 'string' && <figcaption className="text-sm text-slate-600">{c.caption}</figcaption>}
      </figure>
    )
  }
  return null
}

const blocksOf = (scene: Scene, section: SetupSection) => scene.setupBlocks.filter((b) => b.section === section)

// ---- QR cards ----

export function CardsDocument({ data }: { data: PrintData }) {
  const t = useT()
  const [hideNames, setHideNames] = useState(false)
  const scenes = gameOrder(data.hunt)
  const cards = scenes.flatMap((scene) => {
    const card = cardOf(data.hunt, scene.id)
    return card ? [{ scene, card, link: cardLink(data.playerUrl, card.token) }] : []
  })

  return (
    <Paper
      huntId={data.hunt.id}
      toolbar={<label className="flex items-center gap-2 text-sm"><input type="checkbox" checked={hideNames} onChange={(e) => setHideNames(e.target.checked)} />{t('print.cards.hideNames')}</label>}
    >
      {cards.length === 0 && <p>{t('print.noCards')}</p>}
      {cards.some((c) => !c.link) && <Warning>{t('print.playerUrlInvalid')}</Warning>}
      <div className="flex flex-wrap">
        {cards.map(({ scene, card, link }) => (
          <section key={card.id} className="flex w-[63mm] break-inside-avoid flex-col items-center gap-1 border border-dashed border-slate-500 p-[4mm] text-center">
            {link && <QrSvg value={link} level="M" mm={48} title={sceneTitle(scene, t('print.sceneUntitled'))} />}
            <p className="text-xs">{t('print.cards.fallback')}</p>
            <p className="font-mono text-lg font-bold tracking-widest">{formatCode(card.code)}</p>
            {!hideNames && <p className="text-xs text-slate-500">{sceneTitle(scene, t('print.sceneUntitled'))}</p>}
          </section>
        ))}
      </div>
    </Paper>
  )
}

/** The card that starts a new game: an A6 card with the hunt's name and the start QR (one scan, no typed code). */
export function StartDocument({ data }: { data: PrintData }) {
  const t = useT()
  const link = startLink(data.playerUrl, data.hunt.startToken)
  return (
    <Paper huntId={data.hunt.id}>
      {!link && <Warning>{t('print.playerUrlInvalid')}</Warning>}
      {link && (
        <section className="flex h-[148mm] w-[105mm] break-inside-avoid flex-col items-center justify-center gap-4 border border-dashed border-slate-500 p-[8mm] text-center">
          <h1 className="text-2xl font-bold">{data.hunt.title}</h1>
          <QrSvg value={link} level="M" mm={70} title={data.hunt.title} />
          <p className="text-base">{t('print.start.scan')}</p>
        </section>
      )}
    </Paper>
  )
}

// ---- The QR code of a scene, cut into pieces ----

/** The width of the whole assembled code on paper. Big enough to scan, small enough for a sheet of pieces. */
const ASSEMBLED_MM = 90

interface PiecesConfig { scene: string; pieces: PieceCount; parts: number[] }

/** What a `qr-pieces` handout block says, or null when it is not finished (no scene, or no pieces to hand out). */
function piecesOf(block: SetupBlock): PiecesConfig | null {
  const c = block.config
  const pieces = (PIECE_COUNTS as readonly number[]).includes(c.pieces as number) ? (c.pieces as PieceCount) : null
  if (block.type !== 'qr-pieces' || typeof c.scene !== 'string' || c.scene === '' || !pieces || !Array.isArray(c.parts)) return null
  return { scene: c.scene, pieces, parts: (c.parts as number[]).filter((p) => p >= 1 && p <= pieces) }
}

/** The pieces one handout block hands out, drawn apart with dashed cut lines and shuffled; the number sits outside the cut line. */
function PiecesHandout({ data, block }: { data: PrintData; block: SetupBlock }) {
  const t = useT()
  const config = piecesOf(block)
  const scene = data.hunt.scenes.find((s) => s.id === config?.scene)
  const card = scene ? cardOf(data.hunt, scene.id) : undefined
  const link = card ? cardLink(data.playerUrl, card.token) : null
  // The code is cut at its own module borders, so the count of modules has to come from the code itself.
  const modules = useMemo(() => (link ? qrModules(link, 'M') : 0), [link])
  const handed = useMemo(
    () => shuffled(config && modules ? cutIntoPieces(modules, config.pieces).filter((p) => config.parts.includes(p.number)) : [], `${card?.token ?? ''}${block.id}`),
    [config, modules, card?.token, block.id],
  )

  if (!config || !scene || !card) return null
  if (!link) return <Warning>{t('print.playerUrlInvalid')}</Warning>
  return (
    <div className="flex flex-wrap gap-x-[10mm] gap-y-[8mm]">
      {handed.map((piece) => (
        <figure key={piece.number} className="flex break-inside-avoid flex-col items-start gap-1">
          <div className="border border-dashed border-slate-600">
            <QrPiece value={link} level="M" modules={modules} piece={piece} mmPerModule={ASSEMBLED_MM / modules} />
          </div>
          <figcaption className="text-xs text-slate-500">{t('print.fragments.piece', { n: piece.number })}</figcaption>
        </figure>
      ))}
    </div>
  )
}

/** For the parent: what each message in code says, which code it is in and, for a shift, the alphabet it uses. */
function CiphersForYou({ ciphers }: { ciphers: { scene: Scene; block: SetupBlock }[] }) {
  const t = useT()
  const untitled = t('print.sceneUntitled')
  return (
    <section className="mt-6 break-before-page">
      <h2 className="text-lg font-semibold">{t('print.companions.ciphers')}</h2>
      <dl className="mt-3 flex flex-col gap-3">
        {ciphers.map(({ scene, block }) => {
          const c = readCipher(block.config)
          return (
            <div key={block.id} className="break-inside-avoid border-b border-slate-300 pb-2">
              <dt className="text-sm text-slate-600">{sceneTitle(scene, untitled)}: {t(`cipher.type.${c.cipher}` as MessageKey)}</dt>
              <dd className="whitespace-pre-line text-lg font-semibold">{plainMessage(c) || t('print.companions.ciphers.empty')}</dd>
              {c.cipher === 'shift' && (
                <dd className="font-mono text-sm">{c.alphabet.toUpperCase()}<br />{shiftedAlphabet(c.alphabet, c.keyword, c.shift).toUpperCase()}</dd>
              )}
            </div>
          )
        })}
      </dl>
    </section>
  )
}

/** For the parent: the word each letter grid hides, which is the password for the text box. */
function WordsForYou({ grids }: { grids: { scene: Scene; block: SetupBlock }[] }) {
  const t = useT()
  const untitled = t('print.sceneUntitled')
  return (
    <section className="mt-6 break-before-page">
      <h2 className="text-lg font-semibold">{t('print.companions.words')}</h2>
      <dl className="mt-3 flex flex-col gap-3">
        {grids.map(({ scene, block }) => (
          <div key={block.id} className="break-inside-avoid border-b border-slate-300 pb-2">
            <dt className="text-sm text-slate-600">{sceneTitle(scene, untitled)}</dt>
            <dd className="text-lg font-semibold">{readLetterGrid(block.config).word || t('print.companions.words.empty')}</dd>
          </div>
        ))}
      </dl>
    </section>
  )
}

/** For the parent: where each chained grid starts and the path the hints take. */
function GridsForYou({ grids }: { grids: { scene: Scene; block: SetupBlock }[] }) {
  const t = useT()
  const untitled = t('print.sceneUntitled')
  return (
    <section className="mt-6 break-before-page">
      <h2 className="text-lg font-semibold">{t('print.companions.grids')}</h2>
      <dl className="mt-3 flex flex-col gap-3">
        {grids.map(({ scene, block }) => {
          const { chain } = readGrid(block.config)
          return (
            <div key={block.id} className="break-inside-avoid border-b border-slate-300 pb-2">
              <dt className="text-sm text-slate-600">{sceneTitle(scene, untitled)}: {t('print.companions.grids.start')}</dt>
              <dd className="text-lg font-semibold">{chain[0]}</dd>
              <dd className="font-mono text-sm">{chain.join(' → ')}</dd>
            </div>
          )
        })}
      </dl>
    </section>
  )
}

/** For the parent: the assembled code of a scene, its typed code, and where each piece is handed out. */
function PiecesForYou({ data, sceneId, pieces }: { data: PrintData; sceneId: string; pieces: PieceCount }) {
  const t = useT()
  const untitled = t('print.sceneUntitled')
  const scene = data.hunt.scenes.find((s) => s.id === sceneId)
  const card = scene ? cardOf(data.hunt, sceneId) : undefined
  const link = card ? cardLink(data.playerUrl, card.token) : null
  const modules = useMemo(() => (link ? qrModules(link, 'M') : 0), [link])
  if (!scene || !card || !link) return null

  // Where each piece is handed out: the scenes whose handouts include it.
  const places = data.hunt.scenes.flatMap((s) => s.setupBlocks.flatMap((b) => {
    const c = piecesOf(b)
    return c && c.scene === sceneId ? [{ scene: s, parts: c.parts }] : []
  }))

  return (
    <section className="mt-6 break-before-page">
      <h2 className="text-lg font-semibold">{t('print.forYou')}: {t('print.fragments.assembled')}</h2>
      <p className="mt-1 text-sm text-slate-600">{sceneTitle(scene, untitled)}</p>
      <div className="mt-4 inline-block border border-slate-300"><QrSvg value={link} level="M" mm={ASSEMBLED_MM} /></div>
      <p className="mt-3 text-sm">{t('print.fragments.fallback')}: <span className="font-mono text-lg font-bold tracking-widest">{formatCode(card.code)}</span></p>
      <h3 className="mt-5 font-semibold">{t('print.fragments.map')}</h3>
      <ul className="mt-1 text-sm">
        {cutIntoPieces(modules, pieces).map((p) => {
          const where = places.filter((x) => x.parts.includes(p.number)).map((x) => sceneTitle(x.scene, untitled))
          return (
            <li key={p.number}>
              {t('print.fragments.mapRow', { n: p.number, row: p.row, column: p.column })}
              {' - '}
              {where.length > 0 ? t('print.fragments.where', { scene: where.join(', ') }) : t('print.fragments.nowhere')}
            </li>
          )
        })}
      </ul>
      <p className="mt-4 max-w-prose text-sm">{t('print.fragments.hide')}</p>
      <p className="mt-2 max-w-prose text-sm">{t('print.fragments.lost')}</p>
    </section>
  )
}

// ---- Print test ----

const TEST_SIZES_MM = [20, 30, 40]

export function TestDocument({ data }: { data: PrintData }) {
  const t = useT()
  const valid = cardLink(data.playerUrl, 'test') !== null
  return (
    <Paper huntId={data.hunt.id}>
      <h1 className="text-xl font-bold">{t('print.doc.test')}</h1>
      <ul className="mt-3 list-disc pl-5 text-sm">
        <li>{t('print.test.guide1')}</li>
        <li>{t('print.test.guide2')}</li>
        <li>{t('print.test.guide3')}</li>
      </ul>
      {!valid && <div className="mt-4"><Warning>{t('print.playerUrlInvalid')}</Warning></div>}
      {valid && (
        <div className="mt-6 flex flex-wrap items-end gap-8">
          {TEST_SIZES_MM.map((mm) => (
            <figure key={mm} className="flex flex-col items-center gap-1">
              <QrSvg value={data.playerUrl.trim()} level="M" mm={mm} />
              <figcaption className="text-xs">{t('print.test.size', { mm })}</figcaption>
            </figure>
          ))}
        </div>
      )}
      <div className="mt-8">
        <div className="h-3 w-[50mm] border-x-2 border-b-2 border-slate-900" />
        <p className="mt-1 text-xs">{t('print.test.ruler')}</p>
      </div>
    </Paper>
  )
}

// ---- Setup manual ----

export function SetupDocument({ data }: { data: PrintData }) {
  const t = useT()
  const untitled = t('print.sceneUntitled')
  const scenes = gameOrder(data.hunt)
  const companions = companionsOf(data.hunt, scenes)
  const hasCompanions = companions.wireCuts.length > 0 || companions.handouts.length > 0
  const building = scenes.filter((s) => blocksOf(s, 'setup').length > 0)

  return (
    <Paper huntId={data.hunt.id}>
      <h1 className="text-2xl font-bold">{t('print.setup.title', { name: data.hunt.title })}</h1>
      <p className="mt-1 text-sm text-slate-500">{t('print.setup.note')}</p>

      <H2>1. {t('print.setup.print')}</H2>
      <ul>
        <Check>{t('print.setup.printTest')}</Check>
        <Check>{t('print.setup.printCards', { count: data.hunt.entryPoints.length })}</Check>
        {hasCompanions && <Check>{t('print.setup.printCompanions')}</Check>}
      </ul>

      <H2>2. {t('print.setup.build')}</H2>
      {building.length === 0 && <p className="text-sm text-slate-600">{t('print.setup.noBuild')}</p>}
      {building.map((scene) => (
        <section key={scene.id} className="mb-3">
          <h3 className="font-semibold">{sceneTitle(scene, untitled)}</h3>
          <ul className="mt-1">
            {blocksOf(scene, 'setup').map((b) => <Check key={b.id}><SetupBlockView block={b} /></Check>)}
          </ul>
        </section>
      ))}

      <H2>3. {t('print.setup.place')}</H2>
      <ul>
        {scenes.flatMap((scene) => {
          const card = cardOf(data.hunt, scene.id)
          if (!card) return []
          const params = { scene: sceneTitle(scene, untitled), code: formatCode(card.code), place: scene.place ?? '' }
          return [<Check key={scene.id}>{scene.place ? t('print.setup.placeCardAt', params) : t('print.setup.placeCard', params)}</Check>]
        })}
      </ul>

      <H2>4. {t('print.setup.verify')}</H2>
      <p className="mb-2 max-w-prose text-sm">{t('print.setup.verifyHelp')}</p>
      <ul>
        {scenes.map((scene) => <Check key={scene.id}>{t('print.setup.verifyCard', { scene: sceneTitle(scene, untitled) })}</Check>)}
      </ul>
    </Paper>
  )
}

// ---- Run book ----

export function RunbookDocument({ data }: { data: PrintData }) {
  const t = useT()
  const untitled = t('print.sceneUntitled')
  const scenes = gameOrder(data.hunt)

  return (
    <Paper huntId={data.hunt.id}>
      <h1 className="text-2xl font-bold">{t('print.runbook.title', { name: data.hunt.title })}</h1>
      <p className="mt-1 text-sm font-medium text-red-700">{t('print.runbook.note')}</p>

      <H2>{t('print.runbook.flow')}</H2>
      <ol className="flex flex-wrap items-center gap-x-2 gap-y-1 text-sm">
        {scenes.map((s, i) => (
          <li key={s.id} className="flex items-center gap-2">
            {i > 0 && <span aria-hidden>→</span>}
            <span className="rounded bg-slate-100 px-2 py-0.5">{i + 1}. {sceneTitle(s, untitled)}</span>
          </li>
        ))}
      </ol>

      {scenes.map((scene, i) => {
        const card = cardOf(data.hunt, scene.id)
        const seen = scene.blocks.flatMap((b) => { const s = kidsSee(b); return s ? [{ id: b.id, text: s }] : [] })
        const answers = scene.blocks.flatMap((b) => { const s = solutionOf(b, t); return s ? [{ id: b.id, ...s }] : [] })
        const help = blocksOf(scene, 'runbook')
        return (
          <section key={scene.id} className="mt-6 break-inside-avoid-page">
            <h2 className="flex flex-wrap items-baseline justify-between gap-2 border-b border-slate-300 pb-1 text-lg font-semibold">
              <span>{i + 1}. {sceneTitle(scene, untitled)}</span>
              <span className="text-sm font-normal text-slate-500">
                {t(`print.medium.${scene.medium}`)}{scene.place ? `, ${scene.place}` : ''}{card ? `, ${t('print.runbook.card', { code: formatCode(card.code) })}` : ''}
              </span>
            </h2>
            {scene.description && <p className="mt-2 whitespace-pre-line text-sm text-slate-700">{scene.description}</p>}
            {seen.length > 0 && (
              <>
                <h3 className="mt-3 text-sm font-semibold text-slate-600">{t('print.runbook.kidsSee')}</h3>
                <ul className="list-disc pl-5 text-sm">{seen.map((s) => <li key={s.id} className="whitespace-pre-line">{s.text}</li>)}</ul>
              </>
            )}
            {answers.length > 0 && (
              <>
                <h3 className="mt-3 text-sm font-semibold text-slate-600">{t('print.runbook.solutions')}</h3>
                <dl className="text-sm">
                  {answers.map((a) => <div key={a.id} className="flex gap-2"><dt className="text-slate-600">{a.label}:</dt><dd className="font-mono font-semibold">{a.value}</dd></div>)}
                </dl>
              </>
            )}
            {help.length > 0 ? (
              <>
                <h3 className="mt-3 text-sm font-semibold text-slate-600">{t('print.runbook.help')}</h3>
                <div className="flex flex-col gap-2 text-sm">{help.map((b) => <SetupBlockView key={b.id} block={b} />)}</div>
              </>
            ) : (
              seen.length === 0 && answers.length === 0 && <p className="mt-2 text-sm text-slate-500">{t('print.runbook.nothing')}</p>
            )}
          </section>
        )
      })}
    </Paper>
  )
}

// ---- Reset checklist ----

export function ResetDocument({ data }: { data: PrintData }) {
  const t = useT()
  const untitled = t('print.sceneUntitled')
  const scenes = gameOrder(data.hunt)

  return (
    <Paper huntId={data.hunt.id}>
      <h1 className="text-2xl font-bold">{t('print.reset.title', { name: data.hunt.title })}</h1>

      <H2>{t('print.reset.general')}</H2>
      <ul>
        <Check>{t('print.reset.endGame')}</Check>
        <Check>{t('print.reset.newGame')}</Check>
      </ul>
      <p className="mt-1 text-sm text-slate-600">{t('print.reset.cards')}</p>

      <H2>{t('print.reset.scenes')}</H2>
      {scenes.map((scene) => {
        const steps = blocksOf(scene, 'reset')
        return (
          <section key={scene.id} className="mb-3 break-inside-avoid">
            <h3 className="font-semibold">{sceneTitle(scene, untitled)}</h3>
            <ul className="mt-1">
              {scene.place && <Check>{t('print.reset.cardBack', { place: scene.place })}</Check>}
              {steps.map((b) => <Check key={b.id}><SetupBlockView block={b} /></Check>)}
            </ul>
            {steps.length === 0 && !scene.place && <p className="text-sm text-slate-500">{t('print.reset.nothing')}</p>}
          </section>
        )
      })}
    </Paper>
  )
}

// ---- Sheets for the children ----

export function CompanionsDocument({ data }: { data: PrintData }) {
  const t = useT()
  const untitled = t('print.sceneUntitled')
  const { wireCuts, handouts } = companionsOf(data.hunt, gameOrder(data.hunt))
  // The blocks inside a columns block count as well.
  const ciphers = handouts.flatMap(({ scene, blocks }) => flattenSetup(blocks).filter((b) => b.type === 'cipher').map((block) => ({ scene, block })))
  const grids = handouts.flatMap(({ scene, blocks }) => flattenSetup(blocks).filter((b) => b.type === 'coordinate-grid' && readGrid(b.config).chain.length > 0).map((block) => ({ scene, block })))
  const words = handouts.flatMap(({ scene, blocks }) => flattenSetup(blocks).filter((b) => b.type === 'letter-grid').map((block) => ({ scene, block })))
  // Each scene whose code is cut up, once, with the number of pieces of its first handout.
  const cutCodes = [...new Map(handouts.flatMap(({ blocks }) => flattenSetup(blocks).flatMap((b) => piecesOf(b) ?? [])).map((c) => [c.scene, c])).values()]
  const manuals = wireCuts.flatMap(({ scene, block }) => {
    const rules = wireManual(block, t)
    return rules ? [{ scene, block, rules }] : []
  })

  return (
    <Paper huntId={data.hunt.id}>
      <h1 className="text-2xl font-bold">{t('print.companions.title', { name: data.hunt.title })}</h1>
      {manuals.length === 0 && handouts.length === 0 && <p className="mt-4">{t('print.companions.none')}</p>}

      {manuals.map(({ scene, block, rules }) => (
        <section key={`${scene.id}/${block.id}`} className="mt-6 break-inside-avoid border border-dashed border-slate-500 p-[6mm]">
          <h2 className="text-lg font-semibold">{t('print.companions.wire')}</h2>
          <p className="text-xs text-slate-500 print:hidden">{t('print.companions.wireFor', { scene: sceneTitle(scene, untitled) })}</p>
          <ul className="mt-3 list-disc pl-5">{rules.map((r) => <li key={r} className="py-0.5">{r}</li>)}</ul>
        </section>
      ))}

      {/* Sheets the author made, in game order: every handout starts a new page, and only runs onto the next when it is long. It has no title of its own. */}
      {handouts.flatMap(({ scene, blocks }) => handoutPages(blocks).map((page) => (
        <section key={`${scene.id}/${page.key}`} className="mt-6 break-before-page">
          <p className="mb-2 text-xs text-slate-500 print:hidden">{t('print.companions.handoutFor', { scene: sceneTitle(scene, untitled) })}</p>
          <div className="flex flex-col gap-3">
            {page.blocks.map((block) => <SetupBlockView key={block.id} block={block} data={data} />)}
          </div>
        </section>
      )))}

      {/* The pieces are for the children; what the parent needs to assemble and check them is one page per code. */}
      {cutCodes.map(({ scene, pieces }) => <PiecesForYou key={scene} data={data} sceneId={scene} pieces={pieces} />)}

      {/* The messages in code are for the children; the parent gets what they say and how to read them, on one page. */}
      {ciphers.length > 0 && <CiphersForYou ciphers={ciphers} />}
      {grids.length > 0 && <GridsForYou grids={grids} />}
      {words.length > 0 && <WordsForYou grids={words} />}
    </Paper>
  )
}
