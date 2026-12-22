import { expect, fn, userEvent, within } from 'storybook/test'
import preview from '../../.storybook/preview'
import type { AttemptResult } from '../api/types'
import { BlockRenderer, PlayActionsContext } from 'wheehunts-blocks'
import {
  backdropBlock, boxBlock, characterPickerBlock, coins, columnsBlock, currentCharacterBlock, dividerBlock, inventoryBlock, roomItemsBlock, rope,
  spriteTorch, undefinedItem, codeWordBlock, colourMatchBlock, colourMatchWithTargetBlock, emptyImageBlock, hintCardBlock, imageBlock, morseLampBlock, sequenceMemoryBlock,
  spriteImageBlock, textBlock, unknownBlock, wireCutBlock, dragMatchBlock,
} from 'wheehunts-blocks/fixtures'

// One story per block type, drawn from static data. No server and no engine: an interactive block gets a canned
// answer you choose with the "nextResult" control, to see how the block reacts to each outcome.

const noAttempt = async () => null

// A function declaration, so the stories below can use it before the `answerWith` helper further down is defined.
function answerWithLater(status: AttemptResult['status']) {
  return async (): Promise<AttemptResult> => ({ status, feedback: status === 'wrong' ? 'wrong' : null })
}

const meta = preview.meta({
  title: 'Blocks',
  component: BlockRenderer,
  args: { onAttempt: noAttempt },
})

export const Body = meta.story({ args: { block: textBlock('Welcome, adventurers! Find the red container that carries water.') } })
export const Heading = meta.story({ args: { block: textBlock('The garden gate', 'heading') } })
export const Hint = meta.story({ args: { block: textBlock('Remember to look high and low.', 'hint') } })
export const Image = meta.story({ args: { block: imageBlock } })
/** One cell of a sprite sheet (here the bottom-right one), drawn with CSS. */
export const SpriteImage = meta.story({ args: { block: spriteImageBlock(3) } })
/** An image the author has not filled in yet: nothing is drawn, and the rest of the scene is unaffected. */
export const EmptyImage = meta.story({ args: { block: emptyImageBlock } })
export const HintCard = meta.story({ args: { block: hintCardBlock } })
export const MorseLamp = meta.story({ args: { block: morseLampBlock } })

/** A card around a few blocks, with a title. */
/** The corners keep their size, the edges repeat along the sides and the middle repeats both ways. */
export const BackdropNineSlice = meta.story({
  args: { block: backdropBlock('nine-slice', [textBlock('A frame that grows with what is inside it.', 'body', 'bd1'), hintCardBlock]) },
})
export const BackdropTile = meta.story({ args: { block: backdropBlock('tile', [textBlock('Tiled at its own size.', 'body', 'bd2')]) } })
export const BackdropCover = meta.story({ args: { block: backdropBlock('cover', [textBlock('Scaled to fill.', 'body', 'bd3')]) } })
/** The use it was made for: a frame behind a puzzle. */
export const BackdropBehindDragMatch = meta.story({
  args: { block: backdropBlock('nine-slice', [dragMatchBlock([1])], 'backdrop-2'), attemptChild: answerWithLater('wrong') },
})

export const BoxCard = meta.story({
  args: { block: boxBlock('card', 'In the shed', [textBlock('Two things are in here.', 'body', 'bt1'), hintCardBlock]) },
})
/** The grey machine with the slit the reward slides out of. */
export const BoxMachine = meta.story({
  args: { block: boxBlock('machine', null, [codeWordBlock()]), attemptChild: answerWithLater('wrong') },
})
/** A container inside a container, and a puzzle in the inner one that still reports its attempts. */
export const BoxInsideBox = meta.story({
  args: {
    block: boxBlock('card', 'Outer', [textBlock('Before', 'body', 'bt2'), boxBlock('plain', 'Inner', [codeWordBlock()], 'box-2')]),
    attemptChild: answerWithLater('wrong'),
  },
})
/** The slit hands out a receipt: a paper strip hanging out of the machine. */
export const MachineWithReceipt = meta.story({
  args: {
    block: boxBlock('machine', null, [codeWordBlock(true)], 'box-3', [textBlock('Receipt: one rusty key.', 'body', 'receipt-1')]),
  },
  play: async ({ canvasElement }) => {
    await expect(within(canvasElement).getByTestId('box-output')).toHaveTextContent('Receipt: one rusty key.')
  },
})
/** In the other styles the output sits below the content, after a dashed tear line. */
export const CardWithOutput = meta.story({
  args: { block: boxBlock('card', 'The vending box', [textBlock('Press the button.', 'body', 'bt3')], 'box-4', [textBlock('A coin drops out.', 'body', 'out-1')]) },
})
/** The server sends the output area empty while nothing in it is visible: no paper, no tear line. */
export const MachineOutputNotVisibleYet = meta.story({
  args: { block: boxBlock('machine', null, [codeWordBlock()], 'box-5', []), attemptChild: answerWithLater('wrong') },
  play: async ({ canvasElement }) => {
    await expect(within(canvasElement).queryByTestId('box-output')).not.toBeInTheDocument()
  },
})
/** Six levels, the deepest the server allows, on a phone-width column: each level costs padding. */
export const SixLevelsDeep = meta.story({
  decorators: [(Story) => <div style={{ width: 360 }}><Story /></div>],
  args: {
    block: boxBlock('card', 'One', [boxBlock('card', 'Two', [boxBlock('card', 'Three', [boxBlock('card', 'Four', [
      boxBlock('card', 'Five', [boxBlock('machine', null, [textBlock('Level six.', 'body', 'deep-t')], 'box-6', [textBlock('Receipt', 'body', 'deep-r')])], 'box-5'),
    ], 'box-4')], 'box-3')], 'box-2')], 'box-1'),
  },
})
export const EmptyBox = meta.story({ args: { block: boxBlock('plain', 'Nothing here yet', []) } })
/** Two columns on a wide screen; on a phone they stack, left first. */
export const Columns = meta.story({
  args: { block: columnsBlock([textBlock('Left side', 'heading', 'ct1'), textBlock('Some text.', 'body', 'ct2')], [imageBlock]) },
})
export const Divider = meta.story({ args: { block: dividerBlock } })

// --- status blocks: they show the game for this phone and report taps through the play actions ---

const tapped = { onDrop: fn(), onTake: fn(), onChooseCharacter: fn() }

export const CurrentCharacter = meta.story({ args: { block: currentCharacterBlock() } })
/** Before a role is chosen the block shows nothing. */
export const CurrentCharacterNotChosen = meta.story({ args: { block: currentCharacterBlock(null) } })
export const CharacterPicker = meta.story({ args: { block: characterPickerBlock() } })
/** With one role there is nothing to choose, so the block hides itself. */
export const CharacterPickerWithOneRole = meta.story({
  args: { block: characterPickerBlock('knight', [{ id: 'knight', name: 'The Knight' }]) },
})
/** A phone that plays the default role ("The team") sees it marked, next to the real roles that are in this scene. */
export const CharacterPickerForTheDefaultRole = meta.story({
  args: { block: characterPickerBlock('team', [{ id: 'team', name: 'The team' }, { id: 'thief', name: 'The Thief' }]) },
})
/** The default role and nobody else in the scene: nothing to swap to, so the block hides itself. */
export const CharacterPickerWithNoOneToSwapTo = meta.story({
  args: { block: characterPickerBlock('team', [{ id: 'team', name: 'The team' }]) },
})
/** An icon from a public asset, an icon from a sprite sheet and an item with no icon, plus a count and a description. */
export const Inventory = meta.story({ args: { block: inventoryBlock([rope, coins, spriteTorch]) } })
export const InventoryEmpty = meta.story({ args: { block: inventoryBlock([]) } })
/** The plan has no definition for this item: its id is its name and it has no picture. */
export const InventoryWithAnUndefinedItem = meta.story({ args: { block: inventoryBlock([undefinedItem]) } })
export const RoomItems = meta.story({ args: { block: roomItemsBlock() } })

/** Tapping Drop in the inventory and Take on the floor, and picking another role, are reported to the game. */
export const StatusBlocksReportTaps = meta.story({
  args: { block: boxBlock('plain', null, [inventoryBlock([rope]), roomItemsBlock([coins]), characterPickerBlock()]) },
  render: (args) => (
    <PlayActionsContext.Provider value={tapped}>
      <BlockRenderer {...args} />
    </PlayActionsContext.Provider>
  ),
  play: async ({ canvasElement }) => {
    Object.values(tapped).forEach((spy) => spy.mockClear())
    const canvas = within(canvasElement)
    await userEvent.click(canvas.getByRole('button', { name: /læg|drop/i }))
    await userEvent.click(canvas.getByRole('button', { name: /tag|take/i }))
    await userEvent.click(canvas.getByRole('button', { name: 'The Knight' })) // already taken: marked, and a tap does nothing
    await userEvent.click(canvas.getByRole('button', { name: 'The Mage' }))
    await expect(canvas.getByRole('button', { name: 'The Knight' })).toHaveAttribute('aria-pressed', 'true')
    await expect(tapped.onDrop.mock.calls).toEqual([['rope']])
    await expect(tapped.onTake.mock.calls).toEqual([['coin']])
    await expect(tapped.onChooseCharacter.mock.calls).toEqual([['mage']])
  },
})

/** A block type this version of the app does not know: the rest of the scene must still work. */
export const UnknownType = meta.story({ args: { block: unknownBlock } })

const answerWith = (status: AttemptResult['status']) => async (): Promise<AttemptResult> => {
  await new Promise((resolve) => setTimeout(resolve, 400))
  return { status, feedback: status === 'wrong' ? 'wrong' : null }
}

/** Type anything and press Answer: this one always says "wrong", to see the feedback. */
export const CodeWordAlwaysWrong = meta.story({ args: { block: codeWordBlock(), onAttempt: answerWith('wrong') } })

/** This one always says "solved", to see the block turn into its solved state. */
export const CodeWordAlwaysSolved = meta.story({ args: { block: codeWordBlock(), onAttempt: answerWith('solved') } })

/** The server could not be reached (the attempt resolves with null): the block just lets you try again. */
export const CodeWordOffline = meta.story({ args: { block: codeWordBlock(), onAttempt: noAttempt } })

/** A reload after solving: the view says it is solved, so the form stays but is disabled, with a check mark. */
export const CodeWordAlreadySolved = meta.story({ args: { block: codeWordBlock(true) } })
/** The author turned on "show Solved!": a solved puzzle also says so. */
export const CodeWordSolvedWithBadge = meta.story({
  args: { block: { ...codeWordBlock(true), content: { ...codeWordBlock(true).content, showSolved: true } } },
})

/** Round 3 of 5: the pads flash the three-step sequence, then you tap it back. This one says "next round". */
export const SequenceMemory = meta.story({
  args: {
    block: sequenceMemoryBlock(3),
    onAttempt: async (): Promise<AttemptResult> => ({ status: 'progress', feedback: 'next-round' }),
  },
})
export const SequenceMemoryWrong = meta.story({ args: { block: sequenceMemoryBlock(1), onAttempt: answerWith('wrong') } })
export const SequenceMemorySolved = meta.story({ args: { block: sequenceMemoryBlock(5, true) } })

/** Two wires are already cut; tapping another says "wrong", as if it were the wrong one. */
export const WireCut = meta.story({ args: { block: wireCutBlock([0, 1]), onAttempt: answerWith('wrong') } })
export const WireCutSolved = meta.story({ args: { block: wireCutBlock([0, 1, 2], true) } })

/** One piece is placed; dropping another says "wrong", as if it were the wrong area. */
export const DragMatch = meta.story({ args: { block: dragMatchBlock([1]), onAttempt: answerWith('wrong') } })
export const DragMatchSolved = meta.story({ args: { block: dragMatchBlock([], true) } })

export const ColourMatch = meta.story({ args: { block: colourMatchBlock(), onAttempt: answerWith('wrong') } })
/** The author turned on "show the target": the colour field is split, target on the left and your mix on the right. */
export const ColourMatchWithTarget = meta.story({
  args: { block: colourMatchWithTargetBlock(), onAttempt: answerWith('wrong') },
  play: async ({ canvasElement }) => {
    await expect(within(canvasElement).getByTestId('target-colour')).toBeInTheDocument()
  },
})

export const ColourMatchSolved =meta.story({ args: { block: colourMatchBlock(true) } })
