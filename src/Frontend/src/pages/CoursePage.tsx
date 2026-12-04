import { FormEvent, KeyboardEvent, useCallback, useEffect, useLayoutEffect, useMemo, useRef, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { isAxiosError } from 'axios'
import { Course, CourseExercise, getCourse } from '../api/course'
import { getConversation } from '../api/conversations'
import { findNotion, getReferential } from '../api/notions'
import { CourseEvent, streamTutorAnswer, TutorError } from '../api/tutor'
import { BoardPanel } from '../components/BoardPanel'
import { CopyCapture } from '../components/CopyCapture'
import { CourseExerciseCard } from '../components/CourseExerciseCard'
import { MathMarkdown } from '../components/MathMarkdown'
import { StudentSheet } from '../components/StudentSheet'
import { BoardAction, isBoardAction, replayBoard } from '../types/board'
import { percent } from '../types/progress'
import { ChatMessage } from '../types/tutor'
import { createSpeechServices } from '../voice/speechServices'
import { usePlayback } from '../voice/usePlayback'

const MAX_MESSAGE_LENGTH = 2000
const START_MESSAGE = 'Bonjour, je suis prêt à commencer le cours.'
const END_MESSAGE = 'Je voudrais terminer le cours. Tu peux faire le bilan ?'

let nextId = 1

/** Applies a live course event to the exercises shown, before the server's summary is reloaded. */
function applyCourseEvent(exercises: CourseExercise[], event: CourseEvent): CourseExercise[] {
  switch (event.type) {
    case 'exercice':
      return [...exercises, { id: event.exercice_id, statement: event.enonce, status: 'ToSolve', hints: [], attempts: [], result: null }]
    case 'indice':
    case 'reponse':
      return exercises.map((e) => {
        if (e.id !== event.exercice_id) return e
        const next = { ...e }
        if (event.type === 'indice') {
          next.hints = [...e.hints, { level: event.niveau, title: event.titre, content: event.contenu }]
        } else {
          next.attempts = [...e.attempts, { id: `live-${nextId++}`, answer: event.reponse, isCorrect: event.juste, feedback: '', createdAt: new Date().toISOString() }]
        }
        if (event.resultat) {
          next.result = {
            succeeded: event.resultat.reussi,
            hintsUsed: event.resultat.indices,
            attempts: event.resultat.essais,
            masteryBefore: event.resultat.maitrise_avant,
            masteryAfter: event.resultat.maitrise_apres,
            completedAt: new Date().toISOString(),
          }
        }
        return next
      })
    default:
      return exercises
  }
}

/**
 * The guided course. Three entry points, one page:
 * - /cours: from the home page, the tutor reads the progress and picks the notion;
 * - /cours/n/:notionId: from a notion, the course starts on it;
 * - /cours/c/:conversationId: resumes a course.
 */
export function CoursePage() {
  const params = useParams<{ notionId?: string; conversationId?: string }>()
  const navigate = useNavigate()

  const conversationIdRef = useRef<string | null>(null)
  const [notionTitle, setNotionTitle] = useState<string | null>(null)
  const [loading, setLoading] = useState(Boolean(params.conversationId))
  const [loadError, setLoadError] = useState<string | null>(null)

  const [messages, setMessages] = useState<ChatMessage[]>([])
  const [boardActions, setBoardActions] = useState<BoardAction[]>([])
  const board = useMemo(() => replayBoard(boardActions), [boardActions])
  const [exercises, setExercises] = useState<CourseExercise[]>([])
  const [showSummary, setShowSummary] = useState(false)

  const [input, setInput] = useState('')
  const [streaming, setStreaming] = useState(false)
  const abortRef = useRef<AbortController | null>(null)
  const scrollRef = useRef<HTMLDivElement>(null)
  const inputRef = useRef<HTMLTextAreaElement>(null)

  // Voice: the tutor speaks (subtitles stay in the transcript) and the student can answer at the microphone.
  const speech = useMemo(() => createSpeechServices(), [])
  const [voiceOn, setVoiceOn] = useState(() => {
    try {
      return speech.synthesizer.supported && localStorage.getItem('course-voice') !== 'off'
    } catch {
      return speech.synthesizer.supported
    }
  })
  const [listening, setListening] = useState(false)
  const [voiceError, setVoiceError] = useState<string | null>(null)
  const playback = usePlayback(speech.synthesizer, (action) => setBoardActions((all) => [...all, action]), voiceOn)

  const toggleVoice = () => {
    const next = !voiceOn
    if (!next) playback.interrupt()
    setVoiceOn(next)
    try {
      localStorage.setItem('course-voice', next ? 'on' : 'off')
    } catch {
      // the choice is only kept for this visit
    }
  }

  const refreshCourse = useCallback(async () => {
    const id = conversationIdRef.current
    if (!id) return
    try {
      const course: Course = await getCourse(id)
      setExercises(course.exercises)
      if (course.notionTitle) setNotionTitle(course.notionTitle)
    } catch {
      // The live events already show what happened; the next refresh will catch up.
    }
  }, [])

  // Resume a course.
  useEffect(() => {
    const id = params.conversationId
    if (!id || id === conversationIdRef.current) return
    conversationIdRef.current = id
    setLoading(true)
    Promise.all([getConversation(id), getCourse(id)])
      .then(([conversation, course]) => {
        setMessages(
          conversation.messages
            .filter((m) => m.content.trim())
            .map((m) => ({ id: nextId++, role: m.role, content: m.content, status: 'done' }))
        )
        setBoardActions(conversation.messages.flatMap((m) => (m.board ?? []).filter(isBoardAction)))
        setExercises(course.exercises)
        setNotionTitle(course.notionTitle)
      })
      .catch((error) =>
        setLoadError(
          isAxiosError(error) && error.response?.status === 404
            ? 'Ce cours est introuvable.'
            : 'Impossible de charger le cours. Recharge la page.'
        )
      )
      .finally(() => setLoading(false))
  }, [params.conversationId])

  useLayoutEffect(() => {
    const el = scrollRef.current
    if (el) el.scrollTop = el.scrollHeight
  }, [messages, exercises])

  // Grow the input with its content (and with a long spoken answer), up to a few lines.
  useLayoutEffect(() => {
    const el = inputRef.current
    if (!el) return
    el.style.height = 'auto'
    const borders = el.offsetHeight - el.clientHeight
    el.style.height = `${Math.min(el.scrollHeight + borders, 140)}px`
    el.style.overflowY = el.scrollHeight + borders > 140 ? 'auto' : 'hidden'
  }, [input])

  const updateMessage = (id: number, change: (m: ChatMessage) => ChatMessage) =>
    setMessages((all) => all.map((m) => (m.id === id ? change(m) : m)))

  const adoptConversation = (id: string) => {
    if (conversationIdRef.current === id) return
    conversationIdRef.current = id
    navigate(`/cours/c/${id}`, { replace: true })
  }

  const send = async (text: string, options: { images?: { data: string }[]; hidden?: boolean } = {}) => {
    const message = text.trim()
    if (!message || streaming) return
    playback.interrupt() // a new question cuts the tutor off
    playback.markSent()

    const answer: ChatMessage = { id: nextId++, role: 'assistant', content: '', status: 'streaming' }
    setMessages((all) => [
      ...all,
      ...(options.hidden ? [] : [{ id: nextId++, role: 'user' as const, content: options.images?.length ? `${message} 📎` : message, status: 'done' as const }]),
      answer,
    ])
    setInput('')
    setStreaming(true)

    const controller = new AbortController()
    abortRef.current = controller
    try {
      await streamTutorAnswer(
        conversationIdRef.current
          ? { message, conversationId: conversationIdRef.current, images: options.images }
          : { message, mode: 'course', notionId: params.notionId, images: options.images },
        {
          onConversation: adoptConversation,
          onChunk: (chunk) => {
            updateMessage(answer.id, (m) => ({ ...m, content: m.content + chunk }))
            playback.pushText(chunk)
          },
          // With the voice on, a drawing waits for the tutor to reach it in his speech.
          onBoard: (action) => playback.pushBoard(action),
          onCourse: (event) => {
            if (event.type === 'notion') setNotionTitle(event.titre)
            else setExercises((all) => applyCourseEvent(all, event))
          },
        },
        controller.signal
      )
      updateMessage(answer.id, (m) => ({ ...m, status: 'done' }))
    } catch (error) {
      if (error instanceof TutorError && error.conversationId) adoptConversation(error.conversationId)
      const message = controller.signal.aborted
        ? 'Réponse arrêtée.'
        : error instanceof TutorError
          ? error.message
          : "Une erreur inattendue s'est produite. Réessaie."
      updateMessage(answer.id, (m) => ({ ...m, status: m.content && controller.signal.aborted ? 'done' : 'error', error: m.content && controller.signal.aborted ? undefined : message }))
    } finally {
      abortRef.current = null
      setStreaming(false)
      playback.flush()
      refreshCourse()
    }
  }

  /** Press to talk: the student's words appear as he speaks and are sent when he stops. */
  const toggleListening = () => {
    if (listening) {
      speech.recognizer.stop()
      return
    }
    setVoiceError(null)
    // Talking interrupts the tutor, like in a real lesson.
    abortRef.current?.abort()
    playback.interrupt()
    setListening(true)
    speech.recognizer.start({
      onPartial: (text) => setInput(text),
      onFinal: (text) => send(text),
      onEnd: () => setListening(false),
      onError: (message) => setVoiceError(message),
    })
  }

  // Started from a notion: show its title right away.
  useEffect(() => {
    const id = params.notionId
    if (!id) return
    getReferential()
      .then((subjects) => setNotionTitle((current) => current ?? findNotion(subjects, id)?.notion.title ?? null))
      .catch(() => {})
  }, [params.notionId])

  // A new course starts by itself: the tutor greets the student and leads.
  // Deferred by one tick: a mount that is immediately undone (React's strict mode, a fast navigation) cancels the
  // timer instead of aborting a request that was already sent.
  const started = useRef(false)
  useEffect(() => {
    if (params.conversationId) return
    const timer = window.setTimeout(() => {
      if (started.current) return
      started.current = true
      send(START_MESSAGE, { hidden: true })
    }, 0)
    return () => window.clearTimeout(timer)
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  useEffect(() => () => abortRef.current?.abort(), [])

  const onSubmit = (e: FormEvent) => {
    e.preventDefault()
    send(input)
  }

  const onKeyDown = (e: KeyboardEvent<HTMLTextAreaElement>) => {
    const touch = window.matchMedia('(pointer: coarse)').matches
    if (e.key === 'Enter' && !e.shiftKey && !touch && !e.nativeEvent.isComposing) {
      e.preventDefault()
      send(input)
    }
  }

  const finish = () => {
    setShowSummary(true)
    if (!streaming && conversationIdRef.current) send(END_MESSAGE)
  }

  const succeeded = exercises.filter((e) => e.result?.succeeded).length
  const currentId = exercises[exercises.length - 1]?.id

  return (
    <div className="h-[100dvh] flex flex-col bg-gray-50">
      <header className="bg-white shadow-sm shrink-0">
        <div className="px-4 py-3 flex items-center gap-3">
          <Link to="/dashboard" className="text-gray-500 hover:text-gray-800 p-2 -ml-2 rounded shrink-0" aria-label="Quitter le cours">
            ←
          </Link>
          <div className="min-w-0 flex-1">
            <p className="text-xs text-gray-500">Cours avec ton prof IA</p>
            <h1 className="font-semibold text-gray-900 leading-snug truncate">
              {notionTitle ?? (loadError ? 'Introuvable' : 'Choix de la notion…')}
            </h1>
          </div>
          {speech.synthesizer.supported && (
            <button
              onClick={toggleVoice}
              aria-pressed={voiceOn}
              title={voiceOn ? 'Couper la voix du prof' : 'Activer la voix du prof'}
              className={`shrink-0 h-9 w-9 rounded-full border text-base ${voiceOn ? 'border-blue-600 bg-blue-50' : 'border-gray-300'}`}
            >
              <span aria-hidden>{voiceOn ? '🔊' : '🔇'}</span>
              <span className="sr-only">{voiceOn ? 'Couper la voix du prof' : 'Activer la voix du prof'}</span>
            </button>
          )}
          <button
            onClick={finish}
            disabled={!conversationIdRef.current}
            className="shrink-0 h-9 px-4 rounded-full border border-gray-300 text-sm font-medium text-gray-700 hover:bg-gray-50 disabled:opacity-40"
          >
            Terminer
          </button>
        </div>
      </header>

      <div className="flex-1 min-h-0 flex flex-col lg:flex-row">
        <BoardPanel board={board}>
          <StudentSheet
            annotations={board.annotations}
            canSend={!streaming && Boolean(conversationIdRef.current)}
            onShow={(capture) => send('Regarde ce que j’ai écrit sur ma feuille.', { images: [{ data: capture }] })}
          />
        </BoardPanel>

        <div ref={scrollRef} className="relative flex-1 min-h-0 overflow-y-auto" aria-live="polite">
          <div className="max-w-2xl mx-auto px-3 sm:px-4 py-4 space-y-4">
            {loadError && (
              <div className="bg-red-50 border border-red-200 text-red-700 px-4 py-3 rounded">
                {loadError} <Link to="/cours" className="underline font-medium">Commencer un nouveau cours</Link>
              </div>
            )}
            {loading && <p className="text-center text-gray-500 py-6">Chargement du cours…</p>}

            {showSummary && (
              <section className="rounded-lg border border-green-200 bg-green-50 px-4 py-3" aria-label="Bilan du cours">
                <h2 className="font-semibold text-green-900 mb-1">Bilan de la séance</h2>
                <p className="text-sm text-green-900">
                  {exercises.length === 0
                    ? "Pas encore d'exercice dans cette séance."
                    : `${succeeded} exercice${succeeded > 1 ? 's' : ''} réussi${succeeded > 1 ? 's' : ''} sur ${exercises.length}.`}
                </p>
                {exercises.filter((e) => e.result).map((e, i) => (
                  <p key={e.id} className="text-sm text-green-900">
                    Exercice {i + 1} : {percent(e.result!.masteryBefore)} → {percent(e.result!.masteryAfter)}
                  </p>
                ))}
                <Link to="/progress" className="inline-block mt-1 text-sm font-medium text-blue-700 hover:underline">
                  Voir ma progression
                </Link>
              </section>
            )}

            {messages.map((m) => (
              <Bubble key={m.id} message={m} />
            ))}

            {exercises.length > 0 && (
              <section className="space-y-3" aria-label="Exercices de la séance">
                {exercises.map((e, i) => (
                  <CourseExerciseCard key={e.id} exercise={e} number={i + 1} current={e.id === currentId && !e.result} />
                ))}
              </section>
            )}
          </div>
        </div>
      </div>

      <form onSubmit={onSubmit} className="bg-white border-t border-gray-200 shrink-0" style={{ paddingBottom: 'env(safe-area-inset-bottom)' }}>
        {(voiceError || listening || playback.speaking) && (
          <p className={`max-w-3xl mx-auto px-4 pt-2 text-xs ${voiceError ? 'text-red-700' : 'text-gray-500'}`} role="status">
            {voiceError ?? (listening ? 'Je t’écoute… parle puis fais une pause.' : 'Le prof parle. Appuie sur le micro pour l’interrompre.')}
          </p>
        )}
        <div className="max-w-3xl mx-auto px-3 sm:px-4 py-3 flex items-end gap-2">
          {speech.recognizer.supported && (
            <button
              type="button"
              onClick={toggleListening}
              aria-pressed={listening}
              className={`h-11 w-11 rounded-full shrink-0 text-lg ${listening ? 'bg-red-600 text-white animate-pulse' : 'bg-gray-100 hover:bg-gray-200'}`}
              title={listening ? 'Arrêter d’écouter' : 'Parler au prof'}
            >
              <span aria-hidden>🎤</span>
              <span className="sr-only">{listening ? 'Arrêter d’écouter' : 'Parler au prof'}</span>
            </button>
          )}
          <CopyCapture
            disabled={streaming || !conversationIdRef.current}
            onPhoto={(photo) => send('Voici ma copie, regarde.', { images: [{ data: photo }] })}
          />
          <label htmlFor="course-input" className="sr-only">Ta réponse ou ta question</label>
          <textarea
            id="course-input"
            ref={inputRef}
            value={input}
            onChange={(e) => setInput(e.target.value)}
            onKeyDown={onKeyDown}
            rows={1}
            maxLength={MAX_MESSAGE_LENGTH}
            placeholder="Réponds au prof ou pose ta question…"
            className="flex-1 resize-none rounded-2xl border border-gray-300 px-4 py-2.5 text-base leading-6 focus:outline-none focus:ring-2 focus:ring-blue-500"
          />
          {streaming ? (
            <button type="button" onClick={() => abortRef.current?.abort()} className="h-11 px-4 rounded-full bg-gray-200 text-gray-800 font-medium shrink-0">
              Arrêter
            </button>
          ) : (
            <button type="submit" disabled={!input.trim()} className="h-11 px-5 rounded-full bg-blue-600 text-white font-medium hover:bg-blue-700 disabled:opacity-40 shrink-0">
              Envoyer
            </button>
          )}
        </div>
      </form>
    </div>
  )
}

function Bubble({ message }: { message: ChatMessage }) {
  if (message.role === 'user') {
    return (
      <div className="flex justify-end">
        <div className="max-w-[85%] bg-blue-600 text-white rounded-2xl rounded-br-md px-4 py-2.5 whitespace-pre-wrap break-words">
          {message.content}
        </div>
      </div>
    )
  }
  const waiting = message.status === 'streaming' && !message.content
  return (
    <div className="flex justify-start">
      <div className="max-w-[92%] min-w-0 bg-white border border-gray-200 text-gray-900 rounded-2xl rounded-bl-md px-4 py-3 shadow-sm">
        {waiting ? (
          <span className="flex items-center gap-1.5 py-1" role="status" aria-label="Le prof prépare sa réponse">
            <span className="typing-dot w-2 h-2 rounded-full bg-gray-500" />
            <span className="typing-dot w-2 h-2 rounded-full bg-gray-500" style={{ animationDelay: '0.15s' }} />
            <span className="typing-dot w-2 h-2 rounded-full bg-gray-500" style={{ animationDelay: '0.3s' }} />
          </span>
        ) : (
          message.content && <MathMarkdown content={message.content} />
        )}
        {message.error && <p className="text-sm text-red-700 mt-1">{message.error}</p>}
      </div>
    </div>
  )
}
