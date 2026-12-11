import axios from 'axios'
import client from './client'
import { KnowledgeGap } from './knowledgeGraph'

/**
 * Diagnostic of a subject or a chapter: two questions per notion, easier or harder depending on the first answer. When
 * he fails a notion, Paul goes up its prerequisites, class after class, to find the gap.
 */

export type NotionLevel = 'acquis' | 'fragile' | 'a_revoir'
export type ErrorType = 'notion' | 'methode' | 'calcul' | 'etourderie'

export interface LevelCheckQuestion {
  id: string
  notionTitle: string
  kind: 'qcm' | 'courte'
  question: string
  /** For a qcm. */
  choices: string[] | null
  position: number
  total: number
  /** A prerequisite being checked: the failed notion it is for, and the class it dates from (« 3ème »). */
  probeFor: string | null
  probeLevel: string | null
}

export interface LevelCheckResult {
  completedAt: string
  correct: number
  asked: number
  notions: { notionId: string; title: string; level: NotionLevel; previousLevel: NotionLevel | null }[]
  errors: { type: ErrorType; count: number }[]
  corrections: {
    id: string
    notionTitle: string
    difficulty: number
    kind: 'qcm' | 'courte'
    question: string
    choices: string[] | null
    answer: string | null
    rightAnswer: string
    correct: boolean
    errorType: ErrorType | null
    explanation: string
    feedback: string | null
  }[]
  history: { id: string; completedAt: string; mastered: number; fragile: number; toReview: number }[]
  /** The older gaps behind the notions he failed. */
  gaps: KnowledgeGap[]
  /** The prerequisites checked that hold. */
  solid: string[]
}

export interface LevelCheck {
  id: string
  title: string
  subjectCode: string
  chapterId: string | null
  current: LevelCheckQuestion | null
  result: LevelCheckResult | null
}

export const LEVEL_LABELS: Record<NotionLevel, string> = { acquis: 'Acquis', fragile: 'Fragile', a_revoir: 'À revoir' }

export const ERROR_LABELS: Record<ErrorType, { label: string; hint: string }> = {
  notion: { label: 'Notion pas comprise', hint: 'Reprends le cours de la notion avant de refaire des exercices.' },
  methode: { label: 'Mauvaise méthode', hint: 'Revois les étapes de la méthode, sur un exemple corrigé.' },
  calcul: { label: 'Erreur de calcul', hint: 'Pose tes calculs et vérifie chaque étape.' },
  etourderie: { label: 'Étourderie', hint: 'Relis l’énoncé et ta réponse avant de valider.' },
}

const message = (e: unknown, fallback: string) =>
  axios.isAxiosError(e) ? ((e.response?.data as { message?: string } | undefined)?.message ?? fallback) : fallback

/** Throws an Error with the message to show. */
export async function startLevelCheck(scope: { subject?: string; chapterId?: string }): Promise<LevelCheck> {
  try {
    return (await client.post<LevelCheck>('/level-checks', scope, { timeout: 120_000 })).data
  } catch (e) {
    throw new Error(message(e, 'Le diagnostic n’a pas pu être préparé. Réessaie.'))
  }
}

export async function getLevelCheck(id: string): Promise<LevelCheck> {
  return (await client.get<LevelCheck>(`/level-checks/${id}`)).data
}

/** Throws an Error with the message to show. */
export async function answerLevelCheck(id: string, answer: { questionId: string; choice?: number; text?: string }): Promise<LevelCheck> {
  try {
    return (await client.post<LevelCheck>(`/level-checks/${id}/answers`, answer, { timeout: 60_000 })).data
  } catch (e) {
    throw new Error(message(e, 'Ta réponse n’a pas pu être envoyée. Réessaie.'))
  }
}
