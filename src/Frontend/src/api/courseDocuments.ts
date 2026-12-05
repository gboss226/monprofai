import axios from 'axios'
import client from './client'
import { ImageError, prepareImage } from '../utils/image'

/** The teacher's course material joined to a course: only its text is kept, Paul follows it. */
export interface CourseDocument {
  id: string
  fileName: string
  /** pdf, docx, texte or image. */
  kind: string
  pages: number | null
  characters: number
  truncated: boolean
  /** The first words, so the student sees what was read. */
  preview: string
  /** Filed under a chapter (rather than joined to one course): every course on the chapter uses it. */
  filed?: boolean
}

/** Where a file goes: filed under a chapter of the programme or of the student's, or (none) joined to the next message. */
export type DocumentTarget = { chapterId?: string; studentChapterId?: string }

export const ACCEPTED_DOCUMENTS = '.pdf,.docx,.txt,.md,image/jpeg,image/png,image/webp'
export const MAX_DOCUMENT_BYTES = 10 * 1024 * 1024

/**
 * Sends a file of the teacher's course. A photo is resized first (Paul transcribes it); the server reads the text of
 * a PDF or a Word file. Throws an Error with the message to show.
 */
export async function uploadCourseDocument(file: File, target: DocumentTarget = {}): Promise<CourseDocument> {
  let body: Blob = file
  if (file.type.startsWith('image/')) {
    try {
      body = await prepareImage(file)
    } catch (e) {
      throw new Error(e instanceof ImageError ? e.message : 'Cette photo est illisible.')
    }
  } else if (file.size > MAX_DOCUMENT_BYTES) {
    throw new Error('Le fichier dépasse 10 Mo. Envoie seulement les pages du chapitre.')
  }
  const form = new FormData()
  form.append('file', body, file.type.startsWith('image/') && body.type === 'image/jpeg' ? file.name.replace(/\.\w+$/, '.jpg') : file.name)
  try {
    const response = await client.post<CourseDocument>('/course/documents', form, {
      params: target,
      headers: { 'Content-Type': 'multipart/form-data' },
      timeout: 120_000,
    })
    return response.data
  } catch (e) {
    if (axios.isAxiosError(e)) {
      const detail = (e.response?.data as { detail?: string } | undefined)?.detail
      if (detail) throw new Error(detail)
      if (e.response?.status === 429) throw new Error('Trop de demandes : réessaie dans une minute.')
    }
    throw new Error('Le fichier n’a pas pu être envoyé. Réessaie.')
  }
}

export async function deleteCourseDocument(id: string): Promise<void> {
  await client.delete(`/course/documents/${id}`)
}

/** « cours.pdf · 3 pages » */
export const documentLabel = (d: Pick<CourseDocument, 'fileName' | 'pages'>) =>
  `${d.fileName}${d.pages ? ` · ${d.pages} page${d.pages > 1 ? 's' : ''}` : ''}`
