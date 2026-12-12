import axios from 'axios'
import client from './client'
import { CourseDocument } from './courseDocuments'

/** « Mes chapitres » : a chapter the student wrote in himself, with his teacher's course filed under it. */
export interface StudentChapter {
  id: string
  subject: string
  title: string
  createdAt: string
  documents: CourseDocument[]
}

const message = (e: unknown, fallback: string) =>
  axios.isAxiosError(e) ? ((e.response?.data as { detail?: string } | undefined)?.detail ?? fallback) : fallback

export async function listStudentChapters(): Promise<StudentChapter[]> {
  return (await client.get<StudentChapter[]>('/chapters/mine')).data
}

/** Throws an Error with the message to show. */
export async function createStudentChapter(subject: string, title: string): Promise<StudentChapter> {
  try {
    return (await client.post<StudentChapter>('/chapters/mine', { subject, title })).data
  } catch (e) {
    throw new Error(message(e, 'Le chapitre n’a pas pu être ajouté.'))
  }
}

/** Removes the chapter and the course filed under it. */
export async function deleteStudentChapter(id: string): Promise<void> {
  await client.delete(`/chapters/mine/${id}`)
}
