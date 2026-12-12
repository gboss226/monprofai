/** Whiteboard actions, as checked and sent by the backend (BoardTools). */
export type FrameType = 'orthonorme' | 'plan_complexe' | 'droite_graduee' | 'cercle_trigo'

export type BoardAction =
  | { type: 'formule'; latex: string; legende?: string }
  | { type: 'repere'; repere: FrameType; xmin: number; xmax: number; ymin: number; ymax: number }
  | { type: 'point'; nom: string; x: number; y: number }
  | { type: 'segment' | 'vecteur' | 'droite'; x1: number; y1: number; x2: number; y2: number; nom?: string }
  | { type: 'cercle'; cx: number; cy: number; r: number; nom?: string }
  | { type: 'angle'; sx: number; sy: number; x1: number; y1: number; x2: number; y2: number; nom?: string; droit?: boolean }
  | { type: 'fonction'; expression: string; xmin: number; xmax: number; nom?: string }
  | { type: 'entourer'; x: number; y: number; largeur: number; hauteur: number; commentaire?: string }
  | { type: 'effacer'; cible: 'tout' | 'figure' | 'formules' | 'annotations' }

export type Shape = Exclude<BoardAction, { type: 'formule' | 'repere' | 'entourer' | 'effacer' }>
export type Annotation = Extract<BoardAction, { type: 'entourer' }>
export type Frame = Extract<BoardAction, { type: 'repere' }>

export interface BoardState {
  frame: Frame | null
  shapes: Shape[]
  formulas: { latex: string; legende?: string }[]
  /** Zones the tutor circled on the student's sheet. */
  annotations: Annotation[]
}

export const EMPTY_BOARD: BoardState = { frame: null, shapes: [], formulas: [], annotations: [] }

const KNOWN_TYPES = new Set([
  'formule', 'repere', 'point', 'segment', 'vecteur', 'droite', 'cercle', 'angle', 'fonction', 'entourer', 'effacer',
])

/** True for an object the board knows how to draw; anything else is ignored. */
export function isBoardAction(value: unknown): value is BoardAction {
  return typeof value === 'object' && value !== null && KNOWN_TYPES.has((value as { type?: string }).type ?? '')
}

/** Applies one action. Pure: the same actions in the same order always give the same board. */
export function applyBoardAction(state: BoardState, action: BoardAction): BoardState {
  switch (action.type) {
    case 'formule':
      return { ...state, formulas: [...state.formulas, { latex: action.latex, legende: action.legende }] }
    case 'repere':
      return { ...state, frame: action, shapes: [] }
    case 'entourer':
      return { ...state, annotations: [...state.annotations, action] }
    case 'effacer':
      switch (action.cible) {
        case 'tout':
          return EMPTY_BOARD
        case 'figure':
          return { ...state, frame: null, shapes: [] }
        case 'formules':
          return { ...state, formulas: [] }
        default:
          return { ...state, annotations: [] }
      }
    default:
      return { ...state, shapes: [...state.shapes, action] }
  }
}

export function replayBoard(actions: BoardAction[]): BoardState {
  return actions.reduce(applyBoardAction, EMPTY_BOARD)
}

export function isBoardEmpty(state: BoardState): boolean {
  return !state.frame && state.shapes.length === 0 && state.formulas.length === 0
}
