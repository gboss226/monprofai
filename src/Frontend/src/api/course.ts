import client from './client'
import { ExerciseAttempt, ExerciseHint, ExerciseResult } from '../types/exercise'

export interface CourseExercise {
  id: string
  statement: string
  status: 'ToSolve' | 'InProgress' | 'Solved'
  hints: ExerciseHint[]
  attempts: ExerciseAttempt[]
  result: ExerciseResult | null
}

export interface Course {
  conversationId: string
  notionId: string | null
  notionTitle: string | null
  exercises: CourseExercise[]
}

/** The exercises of one of the student's courses, with hints, answers and results. */
export async function getCourse(conversationId: string): Promise<Course> {
  const response = await client.get<Course>(`/conversations/${conversationId}/course`)
  return response.data
}
