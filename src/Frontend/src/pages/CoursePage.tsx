import { FormEvent, KeyboardEvent, ReactNode, useCallback, useEffect, useLayoutEffect, useMemo, useRef, useState } from 'react'
import { Link, useLocation, useNavigate, useParams, useSearchParams } from 'react-router-dom'
import { isAxiosError } from 'axios'
import { Course, CourseExercise, CourseRecap, getCourse } from '../api/course'
import { CoursePlan, CourseSuggestion, currentStep, getCourseSuggestions, goToPlanStep, PlanStep, skipPlanStep } from '../api/coursePlan'
import { getConversation } from '../api/conversations'
import { findNotion, getReferential } from '../api/notions'
import { CourseEvent, streamTutorAnswer, TutorError } from '../api/tutor'
import { BoardPanel } from '../components/BoardPanel'
import { CopyCapture } from '../components/CopyCapture'
import { DocumentUpload } from '../components/DocumentUpload'
import { CourseDocument, documentLabel } from '../api/courseDocuments'
import { listStudentChapters } from '../api/studentChapters'
import { CourseExerciseCard } from '../components/CourseExerciseCard'
import { SessionClock } from '../components/SessionClock'
import type { CourseStart } from '../components/home/StartCourseBox'
import { MathMarkdown } from '../components/MathMarkdown'
import { NoPlanState } from '../components/coursePlan/NoPlanState'
import { PlanBar, PlanHighlight } from '../components/coursePlan/PlanBar'
import { SessionEnd } from '../components/SessionEnd'
import { TutorPresence } from '../components/TutorPresence'
import { CourseTimer, pauseTimer, resumeTimer, startTimer, TimerState } from '../components/CourseTimer'
import { askForNotifications } from '../components/planning/schedule'
import { chime, fitToMinutes, notifyTimeUp, timeUpMessage } from '../components/timerAlarm'
import { ExplainableBlocks, notUnderstoodMessage } from '../components/ExplainableBlocks'
import { StudentSheet } from '../components/StudentSheet'
import {
  AlarmIcon,
  ArrowLeftIcon,
  AwardIcon,
  CameraIcon,
  ClipIcon,
  FileIcon,
  FlameIcon,
  MicIcon,
  SendIcon,
  SpeakerIcon,
  SpeakerOffIcon,
  StopIcon,
  TimerIcon,
} from '../components/icons'
import { SkeletonList, buttonClass } from '../components/ui'
import { TutorAvatar, TutorMood } from '../components/TutorAvatar'
import { useAuthStore } from '../store/authStore'
import { BoardAction, isBoardAction, replayBoard } from '../types/board'
import { SCHOOL_LEVELS } from '../types/learnerProfile'
import { ChatMessage } from '../types/tutor'
import { createSpeechServices } from '../voice/speechServices'
import { usePlayback } from '../voice/usePlayback'

const MAX_MESSAGE_LENGTH = 2000
/** Sent (hidden) when a course opens: from a notion the tutor starts on it; otherwise he asks what to work on. */
const START_ON_NOTION = 'Bonjour, je suis prêt à commencer le cours.'
const START_FREE = 'Bonjour !'
const START_ON_CHAPTER = 'Bonjour, je veux travailler ce chapitre.'
/** « Je n’en ai pas » on Paul’s request for the teacher’s course. */
const NO_SUPPORT = 'Je n’ai pas le cours de mon professeur : construis le cours toi-même.'
const END_MESSAGE = 'Je voudrais terminer le cours. Tu peux faire le bilan ?'
/** Messages sent by the page (not typed by the student) start with one of these: hidden in the transcript. */
const AUTO_PREFIXES = ['[Chrono]', '[Page]']
const isAutoMessage = (text: string) => AUTO_PREFIXES.some((p) => text.startsWith(p))
const MAX_DOCUMENTS = 3
/** « [Support de cours joint : cours.pdf] », as saved by the server, shown like the page shows it when sending. */
const showDocuments = (text: string) => text.replace(/\[Support de cours joint : ([^\]]+)\]/g, `${DOC_MARK}$1`)
/** In the student's bubbles: a course file joined (« [doc] cours.pdf ») and photos joined (« … [photo] »), drawn as icons. */
const DOC_MARK = '[doc] '
const PHOTO_MARK = ' [photo]'
/** Without any activity for this long on an open exercise, the tutor is asked to offer a hint. */
const IDLE_MS = 3 * 60_000
const MAX_NUDGES_PER_EXERCISE = 2
const CHRONO_CHOICES = [
  { label: 'Sans chrono', message: 'Sans chrono.', icon: null },
  { label: 'Chrono indicatif', message: 'Chrono indicatif, s’il te plaît.', icon: TimerIcon },
  { label: 'Mode défi', message: 'Mode défi !', icon: FlameIcon },
]
const HINT_REQUEST = 'Je peux avoir un indice ?'
const EXPLAIN_AGAIN = 'Tu peux m’expliquer autrement, plus simplement, avec un autre exemple ?'
/** Anchor of the student's sheet, for the "J'écris sur ma feuille" button. */
const SHEET_ID = 'student-sheet'

const timerKey = (conversationId: string) => `course-timer-${conversationId}`
function loadTimer(conversationId: string): TimerState | null {
  try {
    const saved = localStorage.getItem(timerKey(conversationId))
    const timer = saved ? (JSON.parse(saved) as TimerState) : null
    // Still waiting for the exercise when the page was left: it is written now.
    return timer ? startTimer(timer) : null
  } catch {
    return null
  }
}

let nextId = 1

/** Applies a live course event to the exercises shown, before the server's summary is reloaded. */
function applyCourseEvent(exercises: CourseExercise[], event: CourseEvent): CourseExercise[] {
  switch (event.type) {
    case 'exercice':
      return [...exercises, { id: event.exercice_id, statement: event.enonce, status: 'ToSolve', hints: [], attempts: [], result: null, createdAt: new Date().toISOString() }]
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
 * - /cours/c/:conversationId: resumes a course;
 * - /cours?chapitre=:id: one of his own chapters (« Mes chapitres »), Paul builds the course on its teacher's course.
 */
export function CoursePage() {
  const params = useParams<{ notionId?: string; conversationId?: string }>()
  const navigate = useNavigate()
  // Started from the home page with a request or an exercise: it is the first message, and Paul plans from it.
  const location = useLocation()
  // Started from one of his own chapters: the new course is about it.
  const [searchParams] = useSearchParams()
  const studentChapterId = params.conversationId || params.notionId ? null : searchParams.get('chapitre')
  const startRequest = useRef((location.state as { start?: CourseStart } | null)?.start ?? null)
  const profile = useAuthStore((state) => state.profile)

  const conversationIdRef = useRef<string | null>(null)
  const [notionTitle, setNotionTitle] = useState<string | null>(null)
  // The teacher's course joined by the student (Paul follows it), and the last upload error.
  const [documents, setDocuments] = useState<CourseDocument[]>([])
  const [documentError, setDocumentError] = useState<string | null>(null)
  // Paul asked for the teacher's course on this subject: a card offers to send it, or to go on without.
  const [supportRequest, setSupportRequest] = useState<string | null>(null)
  const [courseNotionId, setCourseNotionId] = useState<string | null>(params.notionId ?? null)
  const [loading, setLoading] = useState(Boolean(params.conversationId))
  const [loadError, setLoadError] = useState<string | null>(null)

  const [messages, setMessages] = useState<ChatMessage[]>([])
  const [boardActions, setBoardActions] = useState<BoardAction[]>([])
  const board = useMemo(() => replayBoard(boardActions), [boardActions])
  const [exercises, setExercises] = useState<CourseExercise[]>([])
  const [showSummary, setShowSummary] = useState(false)
  /** The end-of-session screen is open ("Continuer le cours" closes it; the course stays at its last step). */
  const [endOpen, setEndOpen] = useState(false)
  const [recap, setRecap] = useState<CourseRecap | null>(null)
  // The adaptive plan of the session (null until Paul creates one), what just changed in it, and ideas without plan.
  const [plan, setPlan] = useState<CoursePlan | null>(null)
  const [planHighlight, setPlanHighlight] = useState<PlanHighlight | null>(null)
  const [planBusy, setPlanBusy] = useState(false)
  const [planError, setPlanError] = useState<string | null>(null)
  const [suggestions, setSuggestions] = useState<CourseSuggestion[] | null>(null)
  const sessionStart = useRef(Date.now())
  const [timer, setTimer] = useState<TimerState | null>(null)
  /** « Le temps est écoulé », from Paul, until the student closes it. */
  const [timeUp, setTimeUp] = useState<{ title: string; body: string } | null>(null)
  /** The length the student chose for his test (Réviser · Mode contrôle): Paul's exam timer is fitted to it. */
  const chosenMinutes = useRef((location.state as { start?: CourseStart } | null)?.start?.minutes ?? null)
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
      setRecap(course.recap)
      setPlan(course.plan ?? null)
      setDocuments(course.documents ?? [])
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
                !(m.role === 'user' && (isAutoMessage(m.content) || (i === 0 && [START_FREE, START_ON_NOTION, START_ON_CHAPTER].includes(m.content))))
            )
            .map((m) => ({ id: nextId++, role: m.role, content: showDocuments(m.content), status: 'done' }))
        )
        setBoardActions(conversation.messages.flatMap((m) => (m.board ?? []).filter(isBoardAction)))
        setExercises(course.exercises)
        setRecap(course.recap)
        setPlan(course.plan ?? null)
        setDocuments(course.documents ?? [])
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

  const send = async (
    text: string,
    options: { images?: { data: string }[]; hidden?: boolean; documents?: { id: string; fileName: string }[] } = {}
  ) => {
    const message = text.trim()
    if (!message || streaming) return
    markActivity()
    playback.interrupt() // a new question cuts the tutor off
    playback.markSent()

    const answer: ChatMessage = { id: nextId++, role: 'assistant', content: '', status: 'streaming' }
    setMessages((all) => [
      ...all,
      ...(options.hidden
        ? []
        : [
            {
              id: nextId++,
              role: 'user' as const,
              content:
                (options.images?.length ? `${message}${PHOTO_MARK}` : message) +
                (options.documents?.length ? `\n\n${DOC_MARK}${options.documents.map((d) => d.fileName).join(', ')}` : ''),
              status: 'done' as const,
            },
          ]),
      answer,
    ])
    setInput('')
    setStreaming(true)

    const controller = new AbortController()
    abortRef.current = controller
    try {
      await streamTutorAnswer(
        conversationIdRef.current
          ? { message, conversationId: conversationIdRef.current, images: options.images, documentIds: options.documents?.map((d) => d.id) }
          : {
              message,
              mode: 'course',
              notionId: params.notionId,
              studentChapterId: studentChapterId ?? undefined,
              images: options.images,
              documentIds: options.documents?.map((d) => d.id),
            },
        {
          onConversation: adoptConversation,
          onChunk: (chunk) => {
            updateMessage(answer.id, (m) => ({ ...m, content: m.content + chunk }))
            playback.pushText(chunk)
          },
          // With the voice on, a drawing waits for the tutor to reach it in his speech.
          onBoard: (action) => playback.pushBoard(action),
          onCourse: (event) => {
            if (event.type === 'supports') setDocuments(event.documents)
            else if (event.type === 'demande_support') setSupportRequest(event.sujet)
            else if (event.type === 'notion') {
              setNotionTitle(event.titre)
              setCourseNotionId(event.notion_id)
            }
            else if (event.type === 'plan') {
              setPlan(event.plan)
              if (event.notion) {
                setNotionTitle(event.notion.titre)
                setCourseNotionId(event.notion.notion_id)
              }
              if (event.etape) highlightStep(event.etape, event.changement)
            }
            else if (event.type === 'chrono') {
              const parts = event.action === 'demarrer' ? event.parties.map((p) => ({ label: p.libelle, minutes: p.minutes })) : []
              // A new timer hides the last « temps écoulé »; Paul stopping the one that just ended keeps it.
              if (event.action === 'demarrer') setTimeUp(null)
              setTimer(
                event.action === 'demarrer'
                  ? {
                      mode: event.mode,
                      label: event.libelle,
                      parts: event.mode === 'examen' && chosenMinutes.current ? fitToMinutes(parts, chosenMinutes.current) : parts,
                      // It starts once Paul has finished writing (the subject comes in the same answer).
                      startedAt: Date.now(),
                      waiting: true,
                      pausedAt: null,
                      ended: false,
                    }
                  : null
              )
            }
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
      // The exercise is written: the timer Paul set during this answer starts now.
      setTimer((t) => (t ? startTimer(t) : t))
      playback.flush()
      refreshCourse()
    }
  }

  // A step added, skipped or done glows for a moment.
  const highlightTimer = useRef<number>()
  const highlightStep = (step: string, change: PlanHighlight['change']) => {
    window.clearTimeout(highlightTimer.current)
    setPlanHighlight({ step, change })
    highlightTimer.current = window.setTimeout(() => setPlanHighlight(null), 2500)
  }
  useEffect(() => () => window.clearTimeout(highlightTimer.current), [])

  /** The student skips a step or goes back to one; Paul is told and adapts. */
  const changeStep = async (step: PlanStep, action: 'skip' | 'goto') => {
    const id = conversationIdRef.current
    if (!id || planBusy) return
    setPlanBusy(true)
    setPlanError(null)
    try {
      const updated = await (action === 'skip' ? skipPlanStep(id, step.id) : goToPlanStep(id, step.id))
      setPlan(updated)
      highlightStep(step.id, action === 'skip' ? 'sautee' : 'retour')
      const next = currentStep(updated)
      sendAuto(
        action === 'skip'
          ? `[Page] J’ai sauté l’étape ${step.id} « ${step.titre} » depuis ma page.${next ? ` On passe à « ${next.titre} ».` : ' Le plan est terminé.'}`
          : `[Page] Je veux revenir à l’étape ${step.id} « ${step.titre} » : reprenons-la.`
      )
    } catch (error) {
      setPlanError(
        isAxiosError(error) && typeof error.response?.data?.message === 'string'
          ? error.response.data.message
          : 'Impossible de modifier le plan. Réessaie.'
      )
    } finally {
      setPlanBusy(false)
    }
  }

  // Without plan, three ideas from the progression (loaded once).
  const hasCourse = Boolean(conversationIdRef.current)
  useEffect(() => {
    if (plan || suggestions || !hasCourse || loading) return
    getCourseSuggestions()
      .then(setSuggestions)
      .catch(() => setSuggestions([]))
  }, [plan, suggestions, hasCourse, loading])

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
    // Paul tells him, even in another tab: a bell, the browser's notification, and his message on the page.
    if (timer) {
      chime()
      notifyTimeUp(timer)
      setTimeUp(timeUpMessage(timer))
    }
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

  // Started from one of his chapters: show its title right away.
  useEffect(() => {
    if (!studentChapterId) return
    listStudentChapters()
      .then((all) => setNotionTitle((current) => current ?? all.find((c) => c.id === studentChapterId)?.title ?? null))
      .catch(() => {})
  }, [studentChapterId])

  // A new course starts by itself: the tutor greets the student and leads.
  // Deferred by one tick: a mount that is immediately undone (React's strict mode, a fast navigation) cancels the
  // timer instead of aborting a request that was already sent.
  const started = useRef(false)
  useEffect(() => {
    if (params.conversationId) return
    const timer = window.setTimeout(() => {
      if (started.current) return
      started.current = true
      const request = startRequest.current
      if (request) send(request.message, { images: request.images, documents: request.documents })
      else send(params.notionId ? START_ON_NOTION : studentChapterId ? START_ON_CHAPTER : START_FREE, { hidden: true })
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
    setEndOpen(true)
    if (!streaming && conversationIdRef.current) send(END_MESSAGE)
  }

  const succeeded = exercises.filter((e) => e.result?.succeeded).length
  const currentId = exercises[exercises.length - 1]?.id
  const openExercise = exercises.length > 0 && !exercises[exercises.length - 1].result ? exercises[exercises.length - 1] : null
  const inExam = timer?.mode === 'examen' && !timer.ended
  const showChronoChoices = Boolean(openExercise && openExercise.attempts.length === 0 && !timer && !chronoChosen.has(openExercise.id))

  const chooseChrono = (message: string) => {
    if (message !== CHRONO_CHOICES[0].message) askForNotifications()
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
  const presenceHint = {
    listening: input === '…' ? 'Il a entendu, il écrit ta phrase…' : 'Parle, puis fais une pause',
    speaking: voiceOn ? 'Appuie sur le micro pour l’interrompre' : 'Il t’écrit sa réponse',
    thinking: 'Il a bien reçu ton message',
    idle: conversationIdRef.current ? 'Réponds au micro ou par écrit' : 'Paul arrive…',
  }[mood]
  // The clock only matters during an exercise: during an explanation it would only add stress.
  const exerciseClock = openExercise && !timer ? openExercise : null
  const showTimer = Boolean(timer && (openExercise || inExam))

  const planStep = currentStep(plan)
  const planStepIndex = plan && planStep ? plan.etapes.indexOf(planStep) : -1
  const level = SCHOOL_LEVELS.find((l) => l.value === profile?.schoolLevel)?.label
  const hasConversation = Boolean(conversationIdRef.current)
  const showChips = hasConversation && !streaming && !loadError
  const lastIsTutor = answering?.role === 'assistant' && answering.status === 'done'

  return (
    <div className="h-[100dvh] flex flex-col bg-[#f5f6fa]">
      {timeUp && (
        <div
          role="alert"
          className="fixed right-4 top-4 z-50 flex max-w-sm items-start gap-3 rounded-2xl border border-rose-200 bg-white px-4 py-3 shadow-lg"
        >
          <span className="grid h-9 w-9 shrink-0 place-items-center rounded-xl bg-rose-50 text-rose-600">
            <AlarmIcon size={20} />
          </span>
          <div className="min-w-0 flex-1">
            <p className="text-body font-semibold text-slate-900">{timeUp.title}</p>
            <p className="mt-0.5 text-sm text-slate-700">{timeUp.body}</p>
          </div>
          <button onClick={() => setTimeUp(null)} className="rounded-lg bg-slate-900 px-3 py-1.5 text-note font-semibold text-white">
            OK
          </button>
        </div>
      )}
      <header className="relative z-20 shrink-0 border-b border-slate-200 bg-white">
        <div className="flex items-center gap-3 px-3 py-3 sm:px-6 lg:gap-6">
          <Link
            to="/dashboard"
            className="grid h-11 w-11 shrink-0 place-items-center rounded-xl border border-slate-200 text-slate-700 hover:bg-slate-50"
            aria-label="Quitter le cours"
          >
            <ArrowLeftIcon />
          </Link>
          <div className="min-w-0 flex-1 lg:max-w-[16rem]">
            <p className="truncate text-xs text-slate-500">Cours particulier{level ? ` · ${level}` : ''}</p>
            <h1 className="line-clamp-2 font-semibold leading-snug text-slate-900 sm:text-lg">
              {notionTitle ?? (loadError ? 'Introuvable' : loading || params.notionId ? '…' : 'Nouveau cours')}
            </h1>
          </div>

          <div className="ml-auto flex shrink-0 items-center gap-2">
            {exerciseClock && (
              <SessionClock
                key={exerciseClock.id}
                since={exerciseClock.createdAt}
                label="Temps sur l’exercice"
                className="hidden h-11 rounded-xl border border-slate-200 px-4 font-medium text-slate-800 sm:inline-flex"
              />
            )}
            {speech.synthesizer.supported && (
              <button
                onClick={toggleVoice}
                aria-pressed={voiceOn}
                title={voiceOn ? 'Couper la voix du prof' : 'Activer la voix du prof'}
                className={`grid h-11 w-11 place-items-center rounded-xl border border-slate-200 hover:bg-slate-50 ${voiceOn ? 'text-slate-800' : 'text-slate-400'}`}
              >
                {voiceOn ? <SpeakerIcon /> : <SpeakerOffIcon />}
                <span className="sr-only">{voiceOn ? 'Couper la voix du prof' : 'Activer la voix du prof'}</span>
              </button>
            )}
            <button
              onClick={finish}
              disabled={!hasConversation}
              className="h-11 rounded-xl bg-slate-900 px-5 text-body font-semibold text-white hover:bg-slate-800 disabled:opacity-40"
            >
              Terminer
            </button>
          </div>
        </div>
        {/* The plan of the session, under the title (scrolls sideways on a phone). */}
        {hasConversation && !loading && !loadError && (
          <div className="border-t border-slate-100 px-3 py-2 sm:px-6">
            {plan ? (
              <PlanBar
                plan={plan}
                highlight={planHighlight}
                busy={planBusy || streaming}
                onSkip={(s) => changeStep(s, 'skip')}
                onGoTo={(s) => changeStep(s, 'goto')}
                onAskStep={(message) => send(message)}
              />
            ) : (
              <NoPlanState suggestions={suggestions ?? []} disabled={streaming} onPick={(s) => send(s.message)} />
            )}
            {planError && (
              <p className="mt-1 text-note text-red-700" role="alert">
                {planError}
              </p>
            )}
            {documents.length > 0 && (
              <p className="mt-1 flex items-center gap-1.5 truncate text-note text-slate-500" title={documents.map((d) => d.preview).join('\n')}>
                <FileIcon size={14} className="shrink-0" />
                <span className="truncate">Cours du prof : {documents.map(documentLabel).join(', ')}</span>
              </p>
            )}
          </div>
        )}
      </header>

      {/* Phones: tutor, board, conversation, input, one under the other. Large screens: the tutor and the
          conversation in a card on the left, the board and the student's sheet on the right. */}
      <div className="flex-1 min-h-0 flex flex-col lg:grid lg:grid-cols-[minmax(390px,32%)_1fr]">
        <div className="contents lg:my-5 lg:ml-5 lg:flex lg:min-h-0 lg:flex-col lg:overflow-hidden lg:rounded-2xl lg:border lg:border-slate-200 lg:bg-white lg:shadow-sm">
          <section className="order-1 shrink-0 border-b border-slate-200 bg-white px-4 py-3 lg:py-4" aria-label="Ton prof">
            <div className="flex items-center gap-3">
              <div className="relative shrink-0">
                <div className="overflow-hidden rounded-full bg-blue-50 ring-2 ring-blue-200">
                  <TutorAvatar mood={mood} getLevel={speech.synthesizer.level ? () => speech.synthesizer.level!() : undefined} size={64} />
                </div>
                <span className="absolute bottom-0.5 right-0.5 h-3.5 w-3.5 rounded-full bg-emerald-500 ring-2 ring-white" aria-hidden />
              </div>
              <div className="min-w-0 flex-1">
                <p className="leading-tight text-slate-900">
                  <span className="font-semibold">Paul</span> <span className="text-slate-500">· ton prof particulier</span>
                </p>
                {voiceError ? (
                  <p className="mt-1 text-note leading-snug text-red-700" role="alert">
                    {voiceError}
                  </p>
                ) : (
                  <TutorPresence
                    mood={mood}
                    hint={presenceHint}
                    getTutorLevel={speech.synthesizer.level ? () => speech.synthesizer.level!() : undefined}
                    getStudentLevel={speech.recognizer.level ? () => speech.recognizer.level!() : undefined}
                  />
                )}
              </div>
            </div>
            {/* Kept mounted outside exercises so that its end is still noticed, but only shown during one. */}
            {timer && (
              <CourseTimer
                timer={timer}
                onPause={() => setTimer((t) => (t ? pauseTimer(t) : t))}
                onResume={() => setTimer((t) => (t ? resumeTimer(t) : t))}
                onDisable={disableTimer}
                onEnd={onTimerEnd}
                className={showTimer ? 'mt-3' : 'hidden'}
              />
            )}
          </section>

          <div ref={scrollRef} className="order-3 relative flex-1 min-h-0 overflow-y-auto bg-white" aria-live="polite">
            <div className="mx-auto max-w-2xl space-y-4 px-4 py-4">
              {loadError && (
                <div className="rounded border border-red-200 bg-red-50 px-4 py-3 text-red-700">
                  {loadError} <Link to="/cours" className="font-medium underline">Commencer un nouveau cours</Link>
                </div>
              )}
              {loading && <SkeletonList count={3} className="h-20" />}

              {messages.map((m) => (
                <Bubble
                  key={m.id}
                  message={m}
                  onNotUnderstood={!streaming && hasConversation ? (block) => send(notUnderstoodMessage(block)) : undefined}
                />
              ))}

              {supportRequest && (
                <div className="rounded-xl border border-blue-200 bg-blue-50 px-4 py-3" role="group" aria-label="Le cours de ton professeur">
                  <p className="flex items-start gap-2 text-body text-slate-900">
                    <FileIcon size={18} className="mt-0.5 shrink-0 text-blue-600" />
                    <span>
                      Tu as ton cours sur <strong>{supportRequest}</strong> ? Paul partira de là.
                    </span>
                  </p>
                  <p className="ml-[26px] text-note text-slate-600">PDF, Word ou photos des pages.</p>
                  <div className="mt-2 flex flex-wrap gap-2">
                    <DocumentUpload
                      disabled={streaming}
                      onError={setDocumentError}
                      onUploaded={(d) => {
                        const topic = supportRequest
                        setSupportRequest(null)
                        setDocuments((all) => [...all, d])
                        send(`Voici le cours de mon professeur sur ${topic} : sers-t’en comme base.`, { documents: [d] })
                      }}
                      busyLabel="Lecture du fichier…"
                      className={buttonClass('primary', 'sm')}
                    >
                      Envoyer mon cours
                    </DocumentUpload>
                    <button
                      type="button"
                      disabled={streaming}
                      onClick={() => {
                        setSupportRequest(null)
                        send(NO_SUPPORT)
                      }}
                      className="rounded-lg border border-blue-300 bg-white px-3 py-2 text-sm text-blue-800 hover:bg-blue-100 disabled:opacity-50"
                    >
                      Je n’en ai pas
                    </button>
                  </div>
                </div>
              )}

              {exercises.length > 0 && (
                <section className="space-y-3" aria-label="Exercices de la séance">
                  {exercises.map((e, i) => (
                    <CourseExerciseCard key={e.id} exercise={e} number={i + 1} current={e.id === currentId && !e.result} />
                  ))}
                </section>
              )}

              {showSummary && !endOpen && (
                <button
                  type="button"
                  onClick={() => setEndOpen(true)}
                  className="flex w-full items-center gap-2 rounded-xl border border-blue-200 bg-blue-50 px-4 py-3 text-left text-sm font-medium text-blue-800 hover:bg-blue-100"
                >
                  <AwardIcon size={18} className="shrink-0" />
                  Revoir le bilan de la séance
                </button>
              )}

              {showChips && (
                <div className="flex flex-wrap gap-2 pt-1" aria-label="Réponses rapides">
                  {showChronoChoices &&
                    CHRONO_CHOICES.map((c) => (
                      <Chip key={c.label} onClick={() => chooseChrono(c.message)}>
                        {c.icon && <c.icon size={15} />}
                        {c.label}
                      </Chip>
                    ))}
                  {!inExam && <Chip onClick={() => send(HINT_REQUEST)}>Donne-moi un indice</Chip>}
                  {lastIsTutor && <Chip onClick={() => send(EXPLAIN_AGAIN)}>Explique autrement</Chip>}
                  <Chip
                    onClick={() => {
                      markActivity()
                      document.getElementById(SHEET_ID)?.scrollIntoView({ behavior: 'smooth', block: 'start' })
                    }}
                  >
                    J’écris sur ma feuille
                  </Chip>
                </div>
              )}
            </div>
          </div>

          <form onSubmit={onSubmit} className="order-4 shrink-0 border-t border-slate-200 bg-white" style={{ paddingBottom: 'env(safe-area-inset-bottom)' }}>
            {documentError && (
              <p className="px-4 pt-2 text-note text-red-700" role="alert">
                {documentError}
              </p>
            )}
            <div className="flex items-end gap-2 px-3 py-3 sm:gap-3 sm:px-4">
              {speech.recognizer.supported && (
                <button
                  type="button"
                  onClick={toggleListening}
                  aria-pressed={listening}
                  className={`grid h-14 w-14 shrink-0 place-items-center rounded-full text-white ring-4 ${
                    listening ? 'animate-pulse bg-red-600 ring-red-100' : 'bg-blue-600 ring-blue-100 hover:bg-blue-700'
                  }`}
                  title={listening ? 'Arrêter d’écouter' : 'Parler au prof'}
                >
                  <MicIcon size={22} />
                  <span className="sr-only">{listening ? 'Arrêter d’écouter' : 'Parler au prof'}</span>
                </button>
              )}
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
                placeholder="Écris ta réponse…"
                className="mb-1 min-w-0 flex-1 resize-none rounded-xl border border-slate-200 px-4 py-2.5 text-base leading-6 placeholder:text-slate-400 focus:outline-none focus:ring-2 focus:ring-blue-500"
              />
              <DocumentUpload
                disabled={streaming || !hasConversation || documents.filter((d) => !d.filed).length >= MAX_DOCUMENTS}
                onError={setDocumentError}
                onUploaded={(d) => {
                  setSupportRequest(null)
                  setDocuments((all) => [...all, d])
                  send('Voici le cours de mon professeur : suis-le pour la suite.', { documents: [d] })
                }}
                busyLabel={<span className="h-4 w-4 animate-spin rounded-full border-2 border-slate-300 border-t-slate-700" aria-label="Lecture du fichier" />}
                className="mb-1 grid h-11 w-11 shrink-0 place-items-center rounded-xl border border-slate-200 text-slate-700 hover:bg-slate-50 disabled:opacity-40"
              >
                <ClipIcon />
                <span className="sr-only">Joindre le cours de ton professeur</span>
              </DocumentUpload>
              <CopyCapture
                disabled={streaming || !hasConversation}
                onPhoto={(photo) => send('Voici ma copie, regarde.', { images: [{ data: photo }] })}
                className="mb-1 grid h-11 w-11 shrink-0 place-items-center rounded-xl border border-slate-200 text-slate-700 hover:bg-slate-50 disabled:opacity-40"
              >
                <CameraIcon />
              </CopyCapture>
              {streaming ? (
                <button
                  type="button"
                  onClick={() => abortRef.current?.abort()}
                  title="Arrêter la réponse"
                  className="mb-1 grid h-11 w-11 shrink-0 place-items-center rounded-xl bg-slate-200 text-slate-800 hover:bg-slate-300"
                >
                  <StopIcon />
                  <span className="sr-only">Arrêter</span>
                </button>
              ) : (
                <button
                  type="submit"
                  disabled={!input.trim()}
                  title="Envoyer"
                  className="mb-1 grid h-11 w-11 shrink-0 place-items-center rounded-xl bg-slate-900 text-white hover:bg-slate-800 disabled:opacity-40"
                >
                  <SendIcon />
                  <span className="sr-only">Envoyer</span>
                </button>
              )}
            </div>
          </form>
        </div>

        <BoardPanel
          board={board}
          title="Tableau de Paul"
          subtitle={
            plan && planStep
              ? <>Étape {planStepIndex + 1} sur {plan.etapes.length} · <MathMarkdown content={planStep.titre} inline /></>
              : plan
                ? 'Plan terminé'
                : undefined
          }
          className="order-2 shrink-0 border-b border-slate-200 lg:min-h-0 lg:overflow-y-auto lg:border-b-0"
        >
          <StudentSheet
            id={SHEET_ID}
            annotations={board.annotations}
            canSend={!streaming && hasConversation}
            onActivity={markActivity}
            onShow={(capture) => send('Regarde ce que j’ai écrit sur ma feuille.', { images: [{ data: capture }] })}
          />
        </BoardPanel>
      </div>

      {endOpen && (
        <SessionEnd
          recap={recap}
          preparing={streaming}
          succeeded={succeeded}
          exercises={exercises.length}
          minutes={Math.max(1, Math.round((Date.now() - sessionStart.current) / 60_000))}
          notionId={courseNotionId}
          onContinue={() => setEndOpen(false)}
        />
      )}
    </div>
  )
}

function Chip({ children, onClick }: { children: ReactNode; onClick: () => void }) {
  return (
    <button
      type="button"
      onClick={onClick}
      className="inline-flex h-9 items-center gap-1.5 rounded-full border border-blue-200 bg-white px-4 text-sm font-medium text-blue-700 hover:bg-blue-50"
    >
      {children}
    </button>
  )
}

/** A line of the student's bubble, with the files and photos he joined as icons. */
function UserLine({ line }: { line: string }) {
  const doc = line.indexOf(DOC_MARK)
  if (doc >= 0)
    return (
      <div>
        {line.slice(0, doc)}
        <span className="inline-flex items-center gap-1.5 text-sm text-blue-100">
          <FileIcon size={14} className="shrink-0" />
          {line.slice(doc + DOC_MARK.length)}
        </span>
      </div>
    )
  if (line.endsWith(PHOTO_MARK))
    return (
      <div>
        {line.slice(0, -PHOTO_MARK.length)}{' '}
        <ClipIcon size={14} className="inline align-[-2px] text-blue-100" aria-label="photo jointe" />
      </div>
    )
  return <div>{line || '\u00a0'}</div>
}

function Bubble({ message, onNotUnderstood }: { message: ChatMessage; onNotUnderstood?: (block: string) => void }) {
  if (message.role === 'user') {
    return (
      <div className="flex justify-end">
        <div className="max-w-[85%] whitespace-pre-wrap break-words rounded-xl bg-blue-600 px-4 py-2.5 font-medium text-white">
          {message.content.split('\n').map((line, i) => (
            <UserLine key={i} line={line} />
          ))}
        </div>
      </div>
    )
  }
  const waiting = message.status === 'streaming' && !message.content
  return (
    <div className="min-w-0 rounded-xl bg-slate-100 px-4 py-3 text-body leading-relaxed text-slate-800">
      {waiting ? (
        <span className="flex items-center gap-1.5 py-1" role="status" aria-label="Le prof prépare sa réponse">
          <span className="typing-dot h-2 w-2 rounded-full bg-slate-500" />
          <span className="typing-dot h-2 w-2 rounded-full bg-slate-500" style={{ animationDelay: '0.15s' }} />
          <span className="typing-dot h-2 w-2 rounded-full bg-slate-500" style={{ animationDelay: '0.3s' }} />
        </span>
      ) : (
        message.content && (
          <ExplainableBlocks content={message.content} onNotUnderstood={message.status === 'done' ? onNotUnderstood : undefined} />
        )
      )}
      {message.error && <p className="mt-1 text-sm text-red-700">{message.error}</p>}
    </div>
  )
}
