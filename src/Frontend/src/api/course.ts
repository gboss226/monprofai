import { CourseDocument } from './courseDocuments'
import client from './client'
import { CoursePlan } from './coursePlan'
import { ExerciseAttempt, ExerciseHint, ExerciseResult } from '../types/exercise'

export interface CourseExercise {
  id: string
  statement: string
  status: 'ToSolve' | 'InProgress' | 'Solved'
  hints: ExerciseHint[]
  attempts: ExerciseAttempt[]
  result: ExerciseResult | null
  /** When the tutor gave it (ISO date). */
  createdAt?: string
}

export interface RecapNotion {
  notionId: string
  title: string
  /** Mastery before the first exercise of the session on this notion, and after the last (0 to 1, null if never worked). */
  masteryBefore: number | null
  masteryAfter: number | null
  exercises: number
  succeeded: number
}

/** The end-of-session screen. */
export interface CourseRecap {
  /** The tutor's summary of the session, without its "À revoir" part. */
  summary: string | null
  toReview: string[]
  notions: RecapNotion[]
  /** When to come back (ISO date), and on which notion. */
  nextReviewAt: string | null
  nextReviewNotionId: string | null
  nextReviewNotionTitle: string | null
}

export interface Course {
  conversationId: string
  notionId: string | null
  notionTitle: string | null
  exercises: CourseExercise[]
  recap: CourseRecap
  /** The plan of the session (null until Paul creates one): an interrupted course resumes where it stopped. */
  plan: CoursePlan | null
  /** The teacher's course joined by the student: Paul follows it. */
  documents?: CourseDocument[]
  /** Started from one of his own chapters. */
  studentChapterId?: string | null
}

/** The exercises of one of the student's courses, with hints, answers and results. */
export async function getCourse(conversationId: string): Promise<Course> {
  const response = await client.get<Course>(`/conversations/${conversationId}/course`)
  return response.data
}
