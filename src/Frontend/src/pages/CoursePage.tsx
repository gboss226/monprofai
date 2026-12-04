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
import { CourseTimer, pauseTimer, resumeTimer, TimerState } from '../components/CourseTimer'
import { ExplainableBlocks, notUnderstoodMessage } from '../components/ExplainableBlocks'
import { MathMarkdown } from '../components/MathMarkdown'
import { StudentSheet } from '../components/StudentSheet'
import { TutorAvatar, TutorMood } from '../components/TutorAvatar'
import { BoardAction, isBoardAction, replayBoard } from '../types/board'
import { percent } from '../types/progress'
import { ChatMessage } from '../types/tutor'
import { createSpeechServices } from '../voice/speechServices'
import { usePlayback } from '../voice/usePlayback'

const MAX_MESSAGE_LENGTH = 2000
/** Sent (hidden) when a course opens: from a notion the tutor starts on it; otherwise he asks what to work on. */
const START_ON_NOTION = 'Bonjour, je suis prêt à commencer le cours.'
const START_FREE = 'Bonjour !'
const END_MESSAGE = 'Je voudrais terminer le cours. Tu peux faire le bilan ?'
/** Messages sent by the page (not typed by the student) start with one of these: hidden in the transcript. */
const AUTO_PREFIXES = ['[Chrono]', '[Page]']
const isAutoMessage = (text: string) => AUTO_PREFIXES.some((p) => text.startsWith(p))
/** Without any activity for this long on an open exercise, the tutor is asked to offer a hint. */
const IDLE_MS = 3 * 60_000
const MAX_NUDGES_PER_EXERCISE = 2
const CHRONO_CHOICES = [
  { label: 'Sans chrono', message: 'Sans chrono.' },
  { label: '⏱ Chrono indicatif', message: 'Chrono indicatif, s’il te plaît.' },
  { label: '🔥 Mode défi', message: 'Mode défi !' },
]
const HINT_REQUEST = 'Je peux avoir un indice ?'

const timerKey = (conversationId: string) => `course-timer-${conversationId}`
function loadTimer(conversationId: string): TimerState | null {
  try {
    const saved = localStorage.getItem(timerKey(conversationId))
    return saved ? (JSON.parse(saved) as TimerState) : null
  } catch {
    return null
  }
}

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
          next.attempts = [
            ...e.attempts,
            {
              id: `live-${nextId++}`,
              answer: event.reponse,
              isCorrect: event.juste,
              feedback: '',
              createdAt: new Date().toISOString(),
              errorKind: event.erreur ?? null,
              difficultyNotion: event.notion_en_difficulte ?? null,
            },
          ]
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
  const [courseNotionId, setCourseNotionId] = useState<string | null>(params.notionId ?? null)
  const [loading, setLoading] = useState(Boolean(params.conversationId))
  const [loadError, setLoadError] = useState<string | null>(null)

  const [messages, setMessages] = useState<ChatMessage[]>([])
  const [boardActions, setBoardActions] = useState<BoardAction[]>([])
  const board = useMemo(() => replayBoard(boardActions), [boardActions])
  const [exercises, setExercises] = useState<CourseExercise[]>([])
  const [showSummary, setShowSummary] = useState(false)
  const [timer, setTimer] = useState<TimerState | null>(null)
  const timerLoaded = useRef(false)
  /** Exercises for which the student already chose (or skipped) a timer. */
  const [chronoChosen, setChronoChosen] = useState<Set<string>>(() => new Set())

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
      if (course.notionId) setCourseNotionId(course.notionId)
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
            // The opening message was sent by the page, not typed by the student: keep it hidden.
            // So are the messages of the timer and of the idle check.
            .filter(
              (m, i) =>
                m.content.trim() &&
                !(m.role === 'user' && (isAutoMessage(m.content) || (i === 0 && [START_FREE, START_ON_NOTION].includes(m.content))))
            )
            .map((m) => ({ id: nextId++, role: m.role, content: m.content, status: 'done' }))
        )
        setBoardActions(conversation.messages.flatMap((m) => (m.board ?? []).filter(isBoardAction)))
        setExercises(course.exercises)
        setNotionTitle(course.notionTitle)
        setCourseNotionId(course.notionId)
        setTimer(loadTimer(id))
        timerLoaded.current = true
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
    timerLoaded.current = true // a new course: no saved timer
    navigate(`/cours/c/${id}`, { replace: true })
  }

  // The timer survives a reload of the page (saved once the saved one was read, so it is not erased first).
  useEffect(() => {
    const id = conversationIdRef.current
    if (!id || !timerLoaded.current) return
    try {
      if (timer) localStorage.setItem(timerKey(id), JSON.stringify(timer))
      else localStorage.removeItem(timerKey(id))
    } catch {
      // kept for this visit only
    }
  }, [timer])

  const lastActivity = useRef(Date.now())
  const markActivity = () => {
    lastActivity.current = Date.now()
  }

  const send = async (text: string, options: { images?: { data: string }[]; hidden?: boolean } = {}) => {
    const message = text.trim()
    if (!message || streaming) return
    markActivity()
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
            if (event.type === 'notion') {
              setNotionTitle(event.titre)
              setCourseNotionId(event.notion_id)
            }
            else if (event.type === 'chrono')
              setTimer(
                event.action === 'demarrer'
                  ? {
                      mode: event.mode,
                      label: event.libelle,
                      parts: event.parties.map((p) => ({ label: p.libelle, minutes: p.minutes })),
                      startedAt: Date.now(),
                      pausedAt: null,
                      ended: false,
                    }
                  : null
              )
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

  // A message from the page waits for the tutor to finish his answer.
  const pendingAuto = useRef<string | null>(null)
  const sendAuto = (text: string) => {
    if (streaming) pendingAuto.current = text
    else send(text, { hidden: true })
  }
  useEffect(() => {
    if (streaming || !pendingAuto.current) return
    const text = pendingAuto.current
    pendingAuto.current = null
    send(text, { hidden: true })
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [streaming])

  const onTimerEnd = useCallback(() => {
    setTimer((t) => (t ? { ...t, ended: true } : t))
    // An indicative timer is only a landmark: the student sees it, the tutor is not interrupted.
    if (timer && timer.mode !== 'indicatif')
      sendAuto(
        timer.mode === 'examen'
          ? '[Chrono] Le temps de l’examen est écoulé. Arrête l’examen et passe à la correction.'
          : '[Chrono] Le temps du défi est écoulé. Demande-moi où j’en suis.'
      )
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [timer?.mode, streaming])

  const disableTimer = () => {
    if (timer && timer.mode !== 'indicatif' && !timer.ended)
      sendAuto('[Chrono] J’ai désactivé le chrono : on continue sans limite de temps. Ne le relance pas.')
    setTimer(null)
  }

  /** Press to talk: the student's words appear as he speaks and are sent when he stops. */
  const toggleListening = () => {
    if (listening) {
      speech.recognizer.stop()
      return
    }
    setVoiceError(null)
    markActivity()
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
      send(params.notionId ? START_ON_NOTION : START_FREE, { hidden: true })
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
  const openExercise = exercises.length > 0 && !exercises[exercises.length - 1].result ? exercises[exercises.length - 1] : null
  const inExam = timer?.mode === 'examen' && !timer.ended
  const showChronoChoices = Boolean(openExercise && openExercise.attempts.length === 0 && !timer && !chronoChosen.has(openExercise.id))
  const showHintChip = Boolean(openExercise && !inExam)

  const chooseChrono = (message: string) => {
    if (openExercise) setChronoChosen((all) => new Set(all).add(openExercise.id))
    send(message)
  }

  // Stuck on an exercise: after a while without writing, speaking or drawing, the tutor offers a hint (once or twice).
  const nudges = useRef<Record<string, number>>({})
  const idleCheck = useRef<() => void>(() => {})
  idleCheck.current = () => {
    if (streaming || playback.speaking || listening || input.trim()) return markActivity()
    if (!openExercise || inExam || timer?.pausedAt) return markActivity()
    if (Date.now() - lastActivity.current < IDLE_MS) return
    const count = nudges.current[openExercise.id] ?? 0
    if (count >= MAX_NUDGES_PER_EXERCISE) return
    nudges.current[openExercise.id] = count + 1
    markActivity()
    sendAuto('[Page] L’élève n’avance plus sur l’exercice depuis quelques minutes. Propose-lui un indice en une phrase, sans le donner tant qu’il n’a pas dit oui.')
  }
  useEffect(() => {
    const id = window.setInterval(() => idleCheck.current(), 15_000)
    return () => window.clearInterval(id)
  }, [])
  const answering = messages[messages.length - 1]
  const mood: TutorMood = listening
    ? 'listening'
    : playback.speaking
      ? 'speaking'
      : streaming
        ? !voiceOn && answering?.role === 'assistant' && answering.content
          ? 'speaking'
          : 'thinking'
        : 'idle'
  const status = voiceError
    ? voiceError
    : {
        listening: 'Je t’écoute… parle puis fais une pause.',
        speaking: voiceOn ? 'Je t’explique… (appuie sur le micro pour m’interrompre)' : 'Je t’écris ma réponse…',
        thinking: 'Je réfléchis…',
        idle: conversationIdRef.current ? 'À toi ! Réponds-moi au micro ou par écrit.' : 'J’arrive…',
      }[mood]
  const lastMastery = [...exercises].reverse().find((e) => e.result)?.result?.masteryAfter

  return (
    <div className="h-[100dvh] flex flex-col bg-slate-100">
      <header className="shrink-0 bg-gradient-to-r from-blue-800 to-indigo-700 text-white shadow">
        <div className="px-3 sm:px-4 py-2.5 flex items-center gap-3">
          <Link to="/dashboard" className="text-blue-100 hover:text-white p-2 -ml-1 rounded shrink-0" aria-label="Quitter le cours">
            ←
          </Link>
          <div className="min-w-0 flex-1">
            <p className="text-[11px] uppercase tracking-wider text-blue-200">Cours particulier</p>
            <h1 className="font-semibold leading-snug truncate">
              {notionTitle ?? (loadError ? 'Introuvable' : loading || params.notionId ? '…' : 'Nouveau cours')}
            </h1>
          </div>
          {exercises.length > 0 && (
            <div className="hidden sm:flex items-center gap-2 rounded-full bg-white/15 px-3 py-1 text-xs" title="Exercices réussis dans cette séance">
              <span aria-hidden>✅</span>
              {succeeded}/{exercises.length}
              {lastMastery !== undefined && <span className="text-blue-100">· maîtrise {percent(lastMastery)}</span>}
            </div>
          )}
          {speech.synthesizer.supported && (
            <button
              onClick={toggleVoice}
              aria-pressed={voiceOn}
              title={voiceOn ? 'Couper la voix du prof' : 'Activer la voix du prof'}
              className={`shrink-0 h-9 w-9 rounded-full text-base ${voiceOn ? 'bg-white/25' : 'bg-white/10 opacity-70'} hover:bg-white/30`}
            >
              <span aria-hidden>{voiceOn ? '🔊' : '🔇'}</span>
              <span className="sr-only">{voiceOn ? 'Couper la voix du prof' : 'Activer la voix du prof'}</span>
            </button>
          )}
          <button
            onClick={finish}
            disabled={!conversationIdRef.current}
            className="shrink-0 h-9 px-4 rounded-full bg-white text-blue-800 text-sm font-semibold hover:bg-blue-50 disabled:opacity-40"
          >
            Terminer
          </button>
        </div>
      </header>

      {/* Phones: tutor, board, conversation, input, one under the other. Large screens: the tutor and the
          conversation on the left, the board and the student's sheet on the right. */}
      <div className="flex-1 min-h-0 flex flex-col lg:grid lg:grid-cols-[minmax(380px,42%)_1fr]">
        <div className="contents lg:flex lg:flex-col lg:min-h-0 lg:border-r lg:border-slate-200 lg:bg-white">
          <section
            className="order-1 shrink-0 bg-white border-b border-slate-200 px-3 py-2 lg:px-5 lg:py-5 flex items-center gap-3 lg:flex-col lg:text-center"
            aria-label="Ton prof"
          >
            <TutorAvatar mood={mood} getLevel={speech.synthesizer.level ? () => speech.synthesizer.level!() : undefined} size={56} className="shrink-0 lg:hidden" />
            <TutorAvatar mood={mood} getLevel={speech.synthesizer.level ? () => speech.synthesizer.level!() : undefined} size={150} className="hidden lg:block drop-shadow" />
            <div className="min-w-0 flex-1 lg:flex-none lg:w-full">
              <p className="font-semibold text-slate-900 leading-tight">
                Paul <span className="font-normal text-slate-500">· ton prof de maths</span>
              </p>
              <p className={`text-sm leading-snug ${voiceError ? 'text-red-700' : 'text-slate-600'}`} role="status">
                {mood !== 'idle' && !voiceError && <span className={`inline-block w-2 h-2 rounded-full mr-1.5 align-middle ${mood === 'listening' ? 'bg-red-500 animate-pulse' : mood === 'speaking' ? 'bg-green-500' : 'bg-amber-400 animate-pulse'}`} aria-hidden />}
                {status}
              </p>
              {timer && (
                <CourseTimer
                  timer={timer}
                  onPause={() => setTimer((t) => (t ? pauseTimer(t) : t))}
                  onResume={() => setTimer((t) => (t ? resumeTimer(t) : t))}
                  onDisable={disableTimer}
                  onEnd={onTimerEnd}
                  className="mt-2 lg:mt-3"
                />
              )}
              {playback.saying && (
                <div className="hidden lg:block mt-3 rounded-xl bg-slate-900/90 text-white text-sm px-4 py-2 text-left max-h-24 overflow-hidden" aria-hidden>
                  <MathMarkdown content={playback.saying} />
                </div>
              )}
            </div>
          </section>

          <div ref={scrollRef} className="order-3 relative flex-1 min-h-0 overflow-y-auto" aria-live="polite">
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
                <div className="mt-1 flex flex-wrap gap-4 text-sm font-medium">
                  <Link to="/carte" className="text-blue-700 hover:underline">
                    Voir ma carte des notions
                  </Link>
                  {courseNotionId && (
                    <Link to={`/flashcards/${courseNotionId}`} className="text-violet-700 hover:underline">
                      🃏 Réviser avec les flashcards
                    </Link>
                  )}
                </div>
              </section>
            )}

            {messages.map((m) => (
              <Bubble
                key={m.id}
                message={m}
                onNotUnderstood={!streaming && conversationIdRef.current ? (block) => send(notUnderstoodMessage(block)) : undefined}
              />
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

      <form onSubmit={onSubmit} className="order-4 bg-white border-t border-slate-200 shrink-0" style={{ paddingBottom: 'env(safe-area-inset-bottom)' }}>
        {!streaming && (showChronoChoices || showHintChip) && (
          <div className="max-w-3xl mx-auto px-3 sm:px-4 pt-2.5 flex flex-wrap gap-2" aria-label="Réponses rapides">
            {showChronoChoices &&
              CHRONO_CHOICES.map((c) => (
                <button
                  key={c.label}
                  type="button"
                  onClick={() => chooseChrono(c.message)}
                  className="h-8 px-3 rounded-full border border-blue-200 bg-blue-50 text-sm text-blue-800 hover:bg-blue-100"
                >
                  {c.label}
                </button>
              ))}
            {showHintChip && (
              <button
                type="button"
                onClick={() => send(HINT_REQUEST)}
                className="h-8 px-3 rounded-full border border-amber-200 bg-amber-50 text-sm text-amber-900 hover:bg-amber-100"
              >
                💡 Demander un indice
              </button>
            )}
          </div>
        )}
        <div className="max-w-3xl mx-auto px-3 sm:px-4 py-3 flex items-end gap-2">
          {speech.recognizer.supported && (
            <button
              type="button"
              onClick={toggleListening}
              aria-pressed={listening}
              className={`h-12 w-12 rounded-full shrink-0 text-xl shadow ${listening ? 'bg-red-600 text-white animate-pulse' : 'bg-blue-600 text-white hover:bg-blue-700'}`}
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
            onChange={(e) => {
              setInput(e.target.value)
              markActivity()
            }}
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

        <BoardPanel
          board={board}
          className="order-2 shrink-0 border-b border-slate-200 bg-slate-100 lg:border-b-0 lg:min-h-0 lg:overflow-y-auto"
        >
          <StudentSheet
            annotations={board.annotations}
            canSend={!streaming && Boolean(conversationIdRef.current)}
            onActivity={markActivity}
            onShow={(capture) => send('Regarde ce que j’ai écrit sur ma feuille.', { images: [{ data: capture }] })}
          />
        </BoardPanel>
      </div>
    </div>
  )
}

function Bubble({ message, onNotUnderstood }: { message: ChatMessage; onNotUnderstood?: (block: string) => void }) {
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
    <div className="flex justify-start items-end gap-2">
      <TutorAvatar mood="idle" size={30} className="shrink-0 mb-1" />
      <div className="max-w-[88%] min-w-0 bg-white border border-slate-200 text-gray-900 rounded-2xl rounded-bl-md px-4 py-3 shadow-sm">
        {waiting ? (
          <span className="flex items-center gap-1.5 py-1" role="status" aria-label="Le prof prépare sa réponse">
            <span className="typing-dot w-2 h-2 rounded-full bg-gray-500" />
            <span className="typing-dot w-2 h-2 rounded-full bg-gray-500" style={{ animationDelay: '0.15s' }} />
            <span className="typing-dot w-2 h-2 rounded-full bg-gray-500" style={{ animationDelay: '0.3s' }} />
          </span>
        ) : (
          message.content && (
            <ExplainableBlocks content={message.content} onNotUnderstood={message.status === 'done' ? onNotUnderstood : undefined} />
          )
        )}
        {message.error && <p className="text-sm text-red-700 mt-1">{message.error}</p>}
      </div>
    </div>
  )
}
