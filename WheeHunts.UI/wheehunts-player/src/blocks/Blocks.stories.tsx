import preview from '../../.storybook/preview'
import type { AttemptResult } from '../api/types'
import {
  boxBlock, columnsBlock, dividerBlock, codeWordBlock, colourMatchBlock, emptySlotImageBlock, hintCardBlock, imageBlock, morseLampBlock, sequenceMemoryBlock,
  spriteImageBlock, textBlock, unknownBlock, wireCutBlock,
} from '../fixtures'
import { BlockRenderer } from './BlockRenderer'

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
/** A slot the Hunt has no photo for yet: nothing is drawn, and the rest of the scene is unaffected. */
export const ImageSlotWithoutPhoto = meta.story({ args: { block: emptySlotImageBlock } })
export const HintCard = meta.story({ args: { block: hintCardBlock } })
export const MorseLamp = meta.story({ args: { block: morseLampBlock } })

/** A card around a few blocks, with a title. */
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
export const EmptyBox = meta.story({ args: { block: boxBlock('plain', 'Nothing here yet', []) } })
/** Two columns on a wide screen; on a phone they stack, left first. */
export const Columns = meta.story({
  args: { block: columnsBlock([textBlock('Left side', 'heading', 'ct1'), textBlock('Some text.', 'body', 'ct2')], [imageBlock]) },
})
export const Divider = meta.story({ args: { block: dividerBlock } })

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

/** A reload after solving: the view says it is solved, so there is no form. */
export const CodeWordAlreadySolved = meta.story({ args: { block: codeWordBlock(true) } })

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

export const ColourMatch = meta.story({ args: { block: colourMatchBlock(), onAttempt: answerWith('wrong') } })
export const ColourMatchSolved = meta.story({ args: { block: colourMatchBlock(true) } })
