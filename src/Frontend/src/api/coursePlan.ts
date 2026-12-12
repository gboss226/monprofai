import client from './client'

export type PlanType = 'notion' | 'exercice' | 'entrainement' | 'revision'
export type StepStatus = 'a_faire' | 'en_cours' | 'faite' | 'sautee'

/** One step of the plan (French keys, as the server and the tutor's tools name them). */
export interface PlanStep {
  /** e1, e2…: stable, even when steps are added. */
  id: string
  type: string
  titre: string
  notionId: string | null
  /** Why this step, shown to the student. */
  raison: string
  statut: StepStatus
  resultat: string | null
  /** Added by Paul during the session. */
  ajoutee: boolean
}

export interface CoursePlan {
  id: string
  type: PlanType
  titre: string
  enonce: string | null
  etapes: PlanStep[]
}

/** What changed in a plan event: created, replaced, step added, skipped, done, or the student went back. */
export type PlanChange = 'cree' | 'remplace' | 'ajoutee' | 'sautee' | 'faite' | 'retour'

/** The kind of session, as the bar shows it. */
export const PLAN_TYPE_LABELS: Record<PlanType, string> = {
  notion: 'Apprendre une notion',
  exercice: 'Résoudre un exercice',
  entrainement: 'S’entraîner',
  revision: 'Réviser un contrôle',
}

export const currentStep = (plan: CoursePlan | null) => plan?.etapes.find((s) => s.statut === 'en_cours') ?? null
export const isPlanDone = (plan: CoursePlan) => plan.etapes.every((s) => s.statut === 'faite' || s.statut === 'sautee')

export async function skipPlanStep(conversationId: string, stepId: string): Promise<CoursePlan> {
  const response = await client.post<CoursePlan>(`/conversations/${conversationId}/plan/steps/${stepId}/skip`)
  return response.data
}

export async function goToPlanStep(conversationId: string, stepId: string): Promise<CoursePlan> {
  const response = await client.post<CoursePlan>(`/conversations/${conversationId}/plan/steps/${stepId}/goto`)
  return response.data
}

/** An idea to start a course without plan; a click sends `message` to Paul. */
export interface CourseSuggestion {
  kind: 'plan' | 'flashcards' | 'revoir' | 'nouvelle'
  label: string
  detail: string
  message: string
}

export async function getCourseSuggestions(): Promise<CourseSuggestion[]> {
  const response = await client.get<CourseSuggestion[]>('/course/suggestions')
  return response.data
}
