import client from './client'

export type FlashcardKind = 'definition' | 'formule' | 'methode' | 'exemple' | 'piege'

export interface Flashcard {
  id: string
  notionId: string
  notionTitle: string
  front: string
  back: string
  kind: FlashcardKind
  order: number
  /** Leitner box, 1 (to review often) to 5 (known). */
  box: number
  dueAt: string
}

export const KIND_LABELS: Record<FlashcardKind, string> = {
  definition: 'Définition',
  formule: 'Formule',
  methode: 'Méthode',
  exemple: 'Exemple',
  piege: 'Piège',
}

export async function listFlashcards(notionId?: string): Promise<Flashcard[]> {
  const response = await client.get<Flashcard[]>('/flashcards', { params: notionId ? { notionId } : {} })
  return response.data
}

/** Makes the deck with the model (or returns the existing one). Takes a few seconds. */
export async function generateFlashcards(notionId: string, regenerate = false): Promise<Flashcard[]> {
  const response = await client.post<Flashcard[]>('/flashcards/generate', { notionId, regenerate })
  return response.data
}

export async function reviewFlashcard(id: string, known: boolean): Promise<Flashcard> {
  const response = await client.post<Flashcard>(`/flashcards/${id}/review`, { known })
  return response.data
}

export interface FlashcardCheck {
  verdict: 'juste' | 'presque' | 'faux'
  /** Paul's words to the student, Markdown with LaTeX. */
  feedback: string
}

/** Paul checks my answer before I turn the card over: typed, and/or a file (my sheet, a photo, a PDF, Word or text). */
export async function checkFlashcardAnswer(id: string, answer: string, file?: { blob: Blob; name: string }): Promise<FlashcardCheck> {
  const form = new FormData()
  if (answer.trim()) form.append('answer', answer.trim())
  if (file) form.append('file', file.blob, file.name)
  try {
    return (
      await client.post<FlashcardCheck>(`/flashcards/${id}/check`, form, { headers: { 'Content-Type': 'multipart/form-data' }, timeout: 120_000 })
    ).data
  } catch (e) {
    const data = (e as { response?: { data?: { message?: string; detail?: string } } }).response?.data
    throw new Error(data?.message ?? data?.detail ?? 'Paul n’a pas pu lire ta réponse. Réessaie.')
  }
}
