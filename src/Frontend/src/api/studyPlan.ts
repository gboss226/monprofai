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
  /** Done: he followed the session this week (a course on the notion), or it succeeded. */
  done: boolean
  /** His mastery of the notion grew enough. */
  succeeded: boolean
  chapterId: string
}

/** The review of last week: sessions planned, followed, succeeded. */
export interface WeekReview {
  planned: number
  done: number
  succeeded: number
}

export interface StudyPlan {
  id: string
  createdAt: string
  sessionsPerWeek: number
  sessionMinutes: number
  goal: string | null
  items: StudyPlanItem[]
  next: StudyPlanItem | null
  /** Null on the first week, or when last week had no session. */
  lastWeek: WeekReview | null
  /** The subjects of the plan (codes); empty: all my subjects. */
  subjectCodes: string[] | null
  /** The notions I moved, in my order (first: first); the others as the plan decides. */
  notionOrder: string[] | null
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

/** Changes my plan (sessions moved, rhythm): this week's plan is made again at once. */
export async function updateStudyPlan(body: { notionOrder: string[]; sessionsPerWeek: number; sessionMinutes: number }): Promise<StudyPlan | null> {
  const response = await client.put<StudyPlan | ''>('/study-plan', body)
  return response.status === 204 || !response.data ? null : response.data
}

/** Prepares a mini-diagnostic (the model writes the questions: a few seconds). */
export async function startDiagnostic(subjectCodes: string[] = []): Promise<Diagnostic> {
  const response = await client.post<Diagnostic>('/study-plan/diagnostic', { subjectCodes })
  return response.data
}

export async function submitDiagnostic(
  id: string,
  body: {
    answers: { questionId: string; choice: number }[]
    sessionsPerWeek: number
    sessionMinutes: number
    goal?: string
    subjectCodes?: string[]
  }
): Promise<DiagnosticResult> {
  const response = await client.post<DiagnosticResult>(`/study-plan/diagnostic/${id}`, body)
  return response.data
}

export interface ClassSubject {
  code: string
  name: string
  /** seen: done in class (ticked by me). */
  chapters: { id: string; number: number; title: string; seen: boolean }[]
}

/** My subjects, their chapters, and the ones my class has already done. */
export async function getClassProgress(): Promise<ClassSubject[]> {
  return (await client.get<{ subjects: ClassSubject[] }>('/study-plan/class-progress')).data.subjects
}

/** Sets the chapters my class has done, in any order (none: I don't know). My plan follows at once. */
export async function setClassProgress(seenBySubject: Record<string, string[]>): Promise<ClassSubject[]> {
  return (await client.put<{ subjects: ClassSubject[] }>('/study-plan/class-progress', { seenBySubject })).data.subjects
}
