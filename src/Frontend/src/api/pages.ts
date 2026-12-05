import client from './client'
import { CourseDocument } from './courseDocuments'
import { Flashcard } from './flashcards'

/** The pages of the menu: Programme, Mes séances, Mon planning. */

export interface ProgrammeNotion {
  id: string
  title: string
  description: string | null
  /** 0 to 1; null when never worked on. */
  mastery: number | null
  exercises: number
  flashcards: number
  flashcardsDue: number
}

export interface ProgrammeChapter {
  id: string
  number: number
  title: string
  mastery: number | null
  exercises: number
  flashcards: number
  flashcardsDue: number
  hasSheet: boolean
  notions: ProgrammeNotion[]
}

export interface ProgrammeSubject {
  code: string
  name: string
  chapters: ProgrammeChapter[]
}

export interface Programme {
  level: string | null
  subjects: ProgrammeSubject[]
  missingSubjects: string[]
}

export interface ChapterExercise {
  id: string
  notionId: string
  notionTitle: string
  statement: string
  done: boolean
  succeeded: boolean | null
  hintsUsed: number | null
  conversationId: string | null
  createdAt: string
}

export interface ChapterDetail {
  chapter: ProgrammeChapter
  subject: string
  level: string
  /** Markdown; null until written. */
  sheet: string | null
  exercises: ChapterExercise[]
  flashcards: Flashcard[]
  documents: CourseDocument[]
}

export interface Session {
  conversationId: string
  title: string
  chapter: string | null
  startedAt: string
  updatedAt: string
  minutes: number
  summary: string | null
  summarized: boolean
  formulas: string[]
  exercises: number
  succeeded: number
  plan: string | null
  finished: boolean
  documents: string[]
}

export interface SchoolTest {
  id: string
  /** yyyy-MM-dd */
  date: string
  subject: string
  topic: string
}

const detail = (e: unknown, fallback: string) =>
  ((e as { response?: { data?: { detail?: string } } }).response?.data?.detail) ?? fallback

export async function getProgramme(): Promise<Programme> {
  return (await client.get<Programme>('/programme')).data
}

export async function getChapter(id: string): Promise<ChapterDetail> {
  return (await client.get<ChapterDetail>(`/programme/chapters/${id}`)).data
}

/** Writes the course sheet (once for every student; again with rewrite). Throws an Error with the message to show. */
export async function writeChapterSheet(id: string, rewrite = false): Promise<string> {
  try {
    const response = await client.post<{ content: string }>(`/programme/chapters/${id}/sheet`, null, {
      params: rewrite ? { rewrite: true } : {},
      timeout: 120_000,
    })
    return response.data.content
  } catch (e) {
    throw new Error(detail(e, 'La fiche n’a pas pu être écrite. Réessaie dans un instant.'))
  }
}

export async function getSessions(): Promise<Session[]> {
  return (await client.get<Session[]>('/sessions')).data
}

export async function getSchoolTests(): Promise<SchoolTest[]> {
  return (await client.get<SchoolTest[]>('/planning/tests')).data
}

export async function addSchoolTest(test: Omit<SchoolTest, 'id'>): Promise<SchoolTest> {
  try {
    return (await client.post<SchoolTest>('/planning/tests', test)).data
  } catch (e) {
    throw new Error(detail(e, 'Le contrôle n’a pas pu être ajouté.'))
  }
}

export async function deleteSchoolTest(id: string): Promise<void> {
  await client.delete(`/planning/tests/${id}`)
}
