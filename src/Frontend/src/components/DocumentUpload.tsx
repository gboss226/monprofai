import { ChangeEvent, ReactNode, useRef, useState } from 'react'
import { ACCEPTED_DOCUMENTS, CourseDocument, uploadCourseDocument } from '../api/courseDocuments'

/**
 * « Cours du prof » : picks a file of the teacher's course (PDF, Word, text, photo) and uploads it. The button says
 * when it is reading; an error goes to <paramref name="onError"/>.
 */
export function DocumentUpload({
  onUploaded,
  onError,
  disabled,
  className,
  children,
  busyLabel = 'Lecture…',
}: {
  onUploaded: (document: CourseDocument) => void
  onError: (message: string | null) => void
  disabled?: boolean
  className?: string
  children: ReactNode
  busyLabel?: ReactNode
}) {
  const input = useRef<HTMLInputElement>(null)
  const [busy, setBusy] = useState(false)

  const pick = async (e: ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0]
    e.target.value = ''
    if (!file) return
    onError(null)
    setBusy(true)
    try {
      onUploaded(await uploadCourseDocument(file))
    } catch (err) {
      onError(err instanceof Error ? err.message : 'Le fichier n’a pas pu être envoyé.')
    } finally {
      setBusy(false)
    }
  }

  return (
    <>
      <input ref={input} type="file" accept={ACCEPTED_DOCUMENTS} onChange={pick} className="hidden" aria-hidden tabIndex={-1} />
      <button
        type="button"
        onClick={() => input.current?.click()}
        disabled={disabled || busy}
        aria-busy={busy}
        title="Joindre le cours de ton professeur (PDF, Word, texte ou photo)"
        className={className}
      >
        {busy ? busyLabel : children}
      </button>
    </>
  )
}
