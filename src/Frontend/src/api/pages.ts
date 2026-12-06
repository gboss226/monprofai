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
  /** The teacher's course he filed under it (only in the programme list). */
  documents?: CourseDocument[]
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
  /** He gave it its name (the title is his). */
  renamed: boolean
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

/** An empty name gives the session back its own (its notion or its plan). */
export async function renameSession(id: string, title: string): Promise<void> {
  try {
    await client.put(`/sessions/${id}/title`, { title })
  } catch (e) {
    throw new Error(detail(e, 'La séance n’a pas pu être renommée.'))
  }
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

/** « cours » at school, « paul » a session with Paul, « autre » anything else. */
export type ScheduleKind = 'cours' | 'paul' | 'autre'

/** One slot of the timetable: every week on `dayOfWeek` (1 = Monday), or once on `date`. Times are « HH:mm ». */
export interface ScheduleEvent {
  id: string
  kind: ScheduleKind
  title: string
  subject: string | null
  location: string | null
  weekly: boolean
  dayOfWeek: number
  date: string | null
  start: string
  end: string
  /** The bell: a reminder `reminderMinutes` before it starts. */
  reminder: boolean
  reminderMinutes: number
}

export type ScheduleEventInput = Omit<ScheduleEvent, 'id'>

export async function getSchedule(): Promise<ScheduleEvent[]> {
  return (await client.get<ScheduleEvent[]>('/planning/events')).data
}

export async function saveScheduleEvent(input: ScheduleEventInput, id?: string): Promise<ScheduleEvent> {
  try {
    return id
      ? (await client.put<ScheduleEvent>(`/planning/events/${id}`, input)).data
      : (await client.post<ScheduleEvent>('/planning/events', input)).data
  } catch (e) {
    throw new Error(detail(e, 'L’activité n’a pas pu être enregistrée.'))
  }
}

export async function deleteScheduleEvent(id: string): Promise<void> {
  await client.delete(`/planning/events/${id}`)
}

export interface ScheduleImportResult {
  imported: number
  duplicates: number
  refused: number
  reasons: string[]
}

/** Imports the classes read from a calendar file; with `replaceSchool`, his classes at school are replaced. */
export async function importSchedule(events: ScheduleEventInput[], replaceSchool: boolean): Promise<ScheduleImportResult> {
  try {
    return (await client.post<ScheduleImportResult>('/planning/events/import', { events, replaceSchool })).data
  } catch (e) {
    throw new Error(detail(e, 'L’import a échoué.'))
  }
}
