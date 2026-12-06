import client from './client'

export interface DiagnosticQuestion {
  id: string
  notionId: string
  notionTitle: string
  chapterTitle: string
  question: string
  choices: string[]
}

export interface Diagnostic {
  id: string
  questions: DiagnosticQuestion[]
}

export interface DiagnosticCorrection {
  id: string
  notionTitle: string
  question: string
  choices: string[]
  correctIndex: number
  /** -1 for "je ne sais pas". */
  answerIndex: number
  correct: boolean
  explanation: string
  masteryBefore: number | null
  masteryAfter: number
}

export interface StudyPlanItem {
  id: string
  week: number
  order: number
  notionId: string
  notionTitle: string
  chapterTitle: string
  minutes: number
  reason: string
  mastery: number | null
  done: boolean
}

export interface StudyPlan {
  id: string
  createdAt: string
  sessionsPerWeek: number
  sessionMinutes: number
  goal: string | null
  items: StudyPlanItem[]
  next: StudyPlanItem | null
}

export interface DiagnosticResult {
  correct: number
  total: number
  questions: DiagnosticCorrection[]
  plan: StudyPlan
}

/** My latest plan, or null if I have none yet. */
export async function getStudyPlan(): Promise<StudyPlan | null> {
  const response = await client.get<StudyPlan | ''>('/study-plan')
  return response.status === 204 || !response.data ? null : response.data
}

/** Prepares a mini-diagnostic (the model writes the questions: a few seconds). */
export async function startDiagnostic(): Promise<Diagnostic> {
  const response = await client.post<Diagnostic>('/study-plan/diagnostic')
  return response.data
}

export async function submitDiagnostic(
  id: string,
  body: { answers: { questionId: string; choice: number }[]; sessionsPerWeek: number; sessionMinutes: number; goal?: string }
): Promise<DiagnosticResult> {
  const response = await client.post<DiagnosticResult>(`/study-plan/diagnostic/${id}`, body)
  return response.data
}
