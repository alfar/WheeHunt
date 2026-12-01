import preview from '../../.storybook/preview'
import type { AttemptResult } from '../api/types'
import { codeWordBlock, hintCardBlock, imageBlock, morseLampBlock, textBlock, unknownBlock } from '../fixtures'
import { BlockRenderer } from './BlockRenderer'

// One story per block type, drawn from static data. No server and no engine: an interactive block gets a canned
// answer you choose with the "nextResult" control, to see how the block reacts to each outcome.

const noAttempt = async () => null

const meta = preview.meta({
  title: 'Blocks',
  component: BlockRenderer,
  args: { onAttempt: noAttempt },
})

export const Body = meta.story({ args: { block: textBlock('Welcome, adventurers! Find the red container that carries water.') } })
export const Heading = meta.story({ args: { block: textBlock('The garden gate', 'heading') } })
export const Hint = meta.story({ args: { block: textBlock('Remember to look high and low.', 'hint') } })
export const Image = meta.story({ args: { block: imageBlock } })
export const HintCard = meta.story({ args: { block: hintCardBlock } })
export const MorseLamp = meta.story({ args: { block: morseLampBlock } })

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
