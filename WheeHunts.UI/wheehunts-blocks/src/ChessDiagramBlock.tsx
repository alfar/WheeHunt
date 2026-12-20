import { ChessBoard, type PlacedPiece } from './chess/ChessBoard'
import { useT } from './i18n/I18n'
import type { BlockProps } from './types'

/** A chess board with pieces and highlighted squares, shown as a hint. Nothing in it is secret: the board is what the server sends. */
export function ChessDiagramBlock({ block }: BlockProps) {
  const t = useT()
  const { pieces, highlights, coordinates } = block.content
  return (
    <ChessBoard
      pieces={Array.isArray(pieces) ? (pieces as PlacedPiece[]) : []}
      highlights={Array.isArray(highlights) ? (highlights as string[]) : []}
      coordinates={coordinates !== false}
      label={t('chess.label')}
      className="mx-auto w-full max-w-sm"
    />
  )
}
