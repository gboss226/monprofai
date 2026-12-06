import { FormEvent, useMemo, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { CourseDocument, deleteCourseDocument, documentLabel } from '../../api/courseDocuments'
import { CopyCapture } from '../CopyCapture'
import { DocumentUpload } from '../DocumentUpload'
import { createSpeechServices } from '../../voice/speechServices'

/** What the course page sends to Paul first, when the student starts from the home page. */
export interface CourseStart {
  message: string
  images?: { data: string }[]
  /** The teacher's course, uploaded on the home page: joined to the course by this first message. */
  documents?: { id: string; fileName: string }[]
  /** A test from Réviser: the length he chose, which Paul's exam timer keeps. */
  minutes?: number
}

const MAX_LENGTH = 2000
const MAX_DOCUMENTS = 3

/**
 * « Nouveau cours avec Paul » : what to work on, or an exercise typed, photographed or said, and the teacher's course
 * (« Cours du prof »). « Démarrer » opens the course with that as the first message, so Paul builds the plan from it.
 */
export function StartCourseBox() {
  const navigate = useNavigate()
  const [text, setText] = useState('')
  const [photo, setPhoto] = useState<string | null>(null)
  const [documents, setDocuments] = useState<CourseDocument[]>([])
  const [listening, setListening] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const speech = useMemo(() => createSpeechServices(), [])

  const start = (e?: FormEvent) => {
    e?.preventDefault()
    const message =
      text.trim() ||
      (documents.length ? 'Voici le cours de mon professeur : aide-moi à le travailler.' : photo ? 'Voici mon exercice, en photo.' : '')
    const state: { start?: CourseStart } = message
      ? {
          start: {
            message,
            images: photo ? [{ data: photo }] : undefined,
            documents: documents.length ? documents.map((d) => ({ id: d.id, fileName: d.fileName })) : undefined,
          },
        }
      : {}
    navigate('/cours', { state })
  }

  const toggleMic = () => {
    if (listening) return speech.recognizer.stop()
    setError(null)
    setListening(true)
    speech.recognizer.start({
      onPartial: (t) => setText(t),
      onFinal: (t) => setText(t),
      onEnd: () => setListening(false),
      onError: (m) => setError(m),
    })
  }

  const button = 'h-11 shrink-0 rounded-lg border border-slate-300 bg-white px-3 text-[15px] text-slate-800 hover:bg-slate-50 disabled:opacity-40'

  return (
    <form onSubmit={start} aria-label="Nouveau cours avec Paul">
      <label htmlFor="start-course" className="mb-2 block text-[15px] font-semibold text-slate-900">
        Nouveau cours avec Paul
      </label>
      <div className="flex flex-wrap gap-2 sm:flex-nowrap">
        <input
          id="start-course"
          value={text}
          onChange={(e) => setText(e.target.value)}
          maxLength={MAX_LENGTH}
          placeholder="Ce que tu veux travailler, ou colle l’énoncé d’un exercice"
          className="h-11 min-w-0 basis-full rounded-lg border border-slate-300 px-3 text-[15px] placeholder:text-slate-400 focus:outline-none focus:ring-2 focus:ring-blue-600 sm:basis-auto sm:flex-1"
        />
        <DocumentUpload
          onUploaded={(d) => setDocuments((all) => [...all, d])}
          onError={setError}
          disabled={documents.length >= MAX_DOCUMENTS}
          className={button}
        >
          Cours du prof
        </DocumentUpload>
        <CopyCapture onPhoto={setPhoto} className={button}>
          {photo ? 'Photo ✓' : 'Photo'}
        </CopyCapture>
        {speech.recognizer.supported && (
          <button type="button" onClick={toggleMic} aria-pressed={listening} className={`${button} ${listening ? 'border-red-300 text-red-700' : ''}`}>
            {listening ? 'Stop' : 'Micro'}
          </button>
        )}
        <button type="submit" className="h-11 shrink-0 rounded-lg bg-blue-700 px-5 text-[15px] font-semibold text-white hover:bg-blue-800">
          Démarrer
        </button>
      </div>
      {documents.length > 0 && (
        <ul className="mt-2 space-y-1" aria-label="Cours du professeur joints">
          {documents.map((d) => (
            <li key={d.id} className="text-[13px] text-slate-600">
              <span className="font-medium text-slate-800">📄 {documentLabel(d)}</span>
              <span className="text-slate-500"> · « {d.preview} »</span>{' '}
              <button
                type="button"
                onClick={() => {
                  setDocuments((all) => all.filter((x) => x.id !== d.id))
                  deleteCourseDocument(d.id).catch(() => {})
                }}
                className="underline"
              >
                Retirer
              </button>
            </li>
          ))}
          <li className="text-[13px] text-slate-500">Paul suivra ce cours : mêmes définitions, mêmes méthodes que ton professeur.</li>
        </ul>
      )}
      {photo && (
        <p className="mt-2 text-[13px] text-slate-500">
          Photo jointe.{' '}
          <button type="button" onClick={() => setPhoto(null)} className="underline">
            Retirer
          </button>
        </p>
      )}
      {error && (
        <p className="mt-2 text-[13px] text-red-700" role="alert">
          {error}
        </p>
      )}
    </form>
  )
}
