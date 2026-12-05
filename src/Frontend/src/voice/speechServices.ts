import { API_BASE_URL } from '../api/client'

/**
 * Voice in and out, behind two small interfaces so that the provider can change without touching the course page.
 *
 * When the server has a speech service (AI_PROVIDER=openai), the tutor's voice and the transcription of what the
 * student says go through the backend (/api/voice), whose key never reaches the browser. Otherwise, the browser's
 * own speech recognition and synthesis (Web Speech API) are used: free, without key, best in Chrome and Edge.
 */
export interface SpeechRecognizer {
  readonly supported: boolean
  /** Listens until the student stops talking. Partial text comes as he speaks; the final text once at the end. */
  start(handlers: { onPartial: (text: string) => void; onFinal: (text: string) => void; onEnd: () => void; onError: (message: string) => void }): void
  stop(): void
  /** Optional: loudness of the student's voice right now (0 to 1), null when unknown. Moves the listening wave. */
  level?(): number | null
}

export interface SpeechSynthesizer {
  readonly supported: boolean
  /** Speaks one sentence; resolves when it has been said (or cancelled). */
  speak(text: string): Promise<void>
  /** Optional: prepares a sentence that will be spoken soon, so that it starts without delay. */
  prefetch?(text: string): void
  /** Optional: loudness of the voice right now (0 to 1), null when unknown. Moves the tutor's mouth. */
  level?(): number | null
  /** Stops speaking now and drops what was queued. */
  cancel(): void
}

// The Web Speech API types are not in TypeScript's DOM library everywhere: describe the part we use.
interface RecognitionResultEvent {
  resultIndex: number
  results: ArrayLike<{ isFinal: boolean; 0: { transcript: string } }>
}
interface BrowserRecognition {
  lang: string
  interimResults: boolean
  continuous: boolean
  onresult: ((e: RecognitionResultEvent) => void) | null
  onerror: ((e: { error: string }) => void) | null
  onend: (() => void) | null
  start(): void
  stop(): void
  abort(): void
}
type RecognitionConstructor = new () => BrowserRecognition

const RECOGNITION_ERRORS: Record<string, string> = {
  'not-allowed': "Le micro n'est pas autorisé. Autorise-le dans ton navigateur pour parler au prof.",
  'service-not-allowed': "Le micro n'est pas autorisé. Autorise-le dans ton navigateur pour parler au prof.",
  'no-speech': "Je n'ai rien entendu. Rapproche-toi du micro et réessaie.",
  'audio-capture': 'Aucun micro trouvé.',
  network: 'La reconnaissance vocale a besoin d’internet. Vérifie ta connexion.',
}

class BrowserRecognizer implements SpeechRecognizer {
  private readonly Ctor: RecognitionConstructor | undefined
  private current: BrowserRecognition | null = null

  constructor() {
    const w = window as unknown as { SpeechRecognition?: RecognitionConstructor; webkitSpeechRecognition?: RecognitionConstructor }
    this.Ctor = w.SpeechRecognition ?? w.webkitSpeechRecognition
  }

  get supported() {
    return Boolean(this.Ctor)
  }

  start(handlers: Parameters<SpeechRecognizer['start']>[0]) {
    if (!this.Ctor) {
      handlers.onError("Ton navigateur ne sait pas reconnaître la voix. Essaie avec Chrome ou Edge, ou écris ta réponse.")
      handlers.onEnd()
      return
    }
    this.current?.abort()
    const recognition = new this.Ctor()
    recognition.lang = 'fr-FR'
    recognition.interimResults = true
    recognition.continuous = false // one utterance per press: it stops by itself when the student is silent
    let finalText = ''
    recognition.onresult = (e) => {
      let interim = ''
      for (let i = e.resultIndex; i < e.results.length; i++) {
        const result = e.results[i]
        if (result.isFinal) finalText += result[0].transcript
        else interim += result[0].transcript
      }
      handlers.onPartial((finalText + interim).trim())
    }
    recognition.onerror = (e) => {
      if (e.error !== 'aborted') handlers.onError(RECOGNITION_ERRORS[e.error] ?? 'La reconnaissance vocale a échoué. Réessaie.')
    }
    recognition.onend = () => {
      this.current = null
      if (finalText.trim()) handlers.onFinal(finalText.trim())
      handlers.onEnd()
    }
    this.current = recognition
    recognition.start()
  }

  stop() {
    this.current?.stop()
  }
}

class BrowserSynthesizer implements SpeechSynthesizer {
  private voice: SpeechSynthesisVoice | null = null

  constructor() {
    if (!this.supported) return
    const pick = () => {
      const french = speechSynthesis.getVoices().filter((v) => v.lang.toLowerCase().startsWith('fr'))
      // Prefer the more natural online voices when the browser has them.
      this.voice =
        french.find((v) => /natural|google|online|neural/i.test(v.name)) ?? french.find((v) => v.lang === 'fr-FR') ?? french[0] ?? null
    }
    pick()
    speechSynthesis.addEventListener?.('voiceschanged', pick)
  }

  get supported() {
    return typeof window !== 'undefined' && 'speechSynthesis' in window
  }

  speak(text: string): Promise<void> {
    if (!this.supported || !text.trim()) return Promise.resolve()
    return new Promise((resolve) => {
      const utterance = new SpeechSynthesisUtterance(text)
      utterance.lang = 'fr-FR'
      if (this.voice) utterance.voice = this.voice
      utterance.rate = 1.03
      utterance.onend = () => resolve()
      utterance.onerror = () => resolve()
      speechSynthesis.speak(utterance)
    })
  }

  cancel() {
    if (this.supported) speechSynthesis.cancel()
  }
}

/**
 * The tutor's voice from the server's speech service (ElevenLabs or OpenAI): a natural voice, generated sentence by sentence.
 * Sentences are fetched ahead (prefetch) so that the next one is ready when the current one ends. If the service
 * fails, the sentence is said by the browser's voice instead, so the lesson goes on.
 */
class ServerSynthesizer implements SpeechSynthesizer {
  private readonly cache = new Map<string, Promise<Blob | null>>()
  private audio: HTMLAudioElement | null = null
  private finish: (() => void) | null = null
  private generation = 0

  constructor(private readonly fallback: SpeechSynthesizer) {}

  get supported() {
    return typeof Audio !== 'undefined'
  }

  prefetch(text: string) {
    if (text.trim() && !this.cache.has(text)) this.cache.set(text, fetchSpeech(text))
  }

  async speak(text: string): Promise<void> {
    if (!text.trim()) return
    const myGeneration = this.generation
    this.prefetch(text)
    const blob = await this.cache.get(text)!
    this.cache.delete(text)
    if (myGeneration !== this.generation) return // interrupted while the audio was coming
    if (!blob) return this.fallback.speak(text)

    const url = URL.createObjectURL(blob)
    const analyser = await this.analyserReady()
    await new Promise<void>((resolve) => {
      const audio = new Audio(url)
      if (analyser && this.context) {
        // Through the analyser, to know how loud the voice is (the tutor's mouth follows it).
        this.context.createMediaElementSource(audio).connect(analyser)
      }
      this.audio = audio
      this.finish = resolve
      audio.onended = () => resolve()
      audio.onerror = () => resolve()
      audio.play().catch(() => resolve()) // e.g. autoplay refused before any click on the page
    })
    URL.revokeObjectURL(url)
    this.audio = null
    this.finish = null
  }

  cancel() {
    this.generation++
    this.cache.clear()
    this.audio?.pause()
    this.finish?.()
    this.fallback.cancel()
  }

  private context: AudioContext | null = null
  private analyser: AnalyserNode | null = null
  private samples: Float32Array<ArrayBuffer> | null = null

  /** The analyser, once the audio context runs; null if the browser keeps it suspended (then the sound plays directly). */
  private async analyserReady(): Promise<AnalyserNode | null> {
    try {
      if (!this.context) {
        this.context = new AudioContext()
        this.analyser = this.context.createAnalyser()
        this.analyser.fftSize = 512
        this.analyser.connect(this.context.destination)
        this.samples = new Float32Array(new ArrayBuffer(this.analyser.fftSize * 4))
      }
      if (this.context.state !== 'running') await this.context.resume()
      return this.context.state === 'running' ? this.analyser : null
    } catch {
      return null
    }
  }

  level(): number | null {
    if (!this.audio || this.audio.paused || !this.analyser || !this.samples) return null
    this.analyser.getFloatTimeDomainData(this.samples)
    let sum = 0
    for (const s of this.samples) sum += s * s
    return Math.min(1, Math.sqrt(sum / this.samples.length) * 4)
  }
}

async function fetchSpeech(text: string): Promise<Blob | null> {
  try {
    const response = await fetch(`${API_BASE_URL}/voice/speech`, {
      method: 'POST',
      credentials: 'include',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ text }),
    })
    return response.ok ? await response.blob() : null
  } catch {
    return null
  }
}

/** Below this level (RMS of the microphone signal, 0 to 1) the student is considered silent. */
const SILENCE_LEVEL = 0.02
/** Silence after speech that ends the answer. */
const END_OF_SPEECH_MS = 1300
/** Nothing said for this long: stop listening. */
const NO_SPEECH_MS = 8000
const MAX_RECORDING_MS = 60000

/**
 * What the student says, written by the server's speech service: the answer is recorded until he stops talking (a
 * short silence), then sent once. No text appears while he speaks; the transcript comes at the end.
 */
class ServerRecognizer implements SpeechRecognizer {
  private recorder: MediaRecorder | null = null
  private analyser: AnalyserNode | null = null
  private levelSamples: Float32Array<ArrayBuffer> | null = null

  level(): number | null {
    if (!this.analyser || !this.levelSamples) return null
    this.analyser.getFloatTimeDomainData(this.levelSamples)
    let sum = 0
    for (const s of this.levelSamples) sum += s * s
    return Math.min(1, Math.sqrt(sum / this.levelSamples.length) * 8)
  }

  get supported() {
    return typeof window !== 'undefined' && typeof MediaRecorder !== 'undefined' && Boolean(navigator.mediaDevices?.getUserMedia)
  }

  async start(handlers: Parameters<SpeechRecognizer['start']>[0]) {
    let stream: MediaStream
    try {
      stream = await navigator.mediaDevices.getUserMedia({ audio: { echoCancellation: true, noiseSuppression: true } })
    } catch {
      handlers.onError("Le micro n'est pas autorisé. Autorise-le dans ton navigateur pour parler au prof.")
      handlers.onEnd()
      return
    }

    const mimeType = ['audio/webm;codecs=opus', 'audio/webm', 'audio/mp4'].find((t) => MediaRecorder.isTypeSupported(t))
    const recorder = new MediaRecorder(stream, mimeType ? { mimeType } : undefined)
    this.recorder = recorder
    const chunks: Blob[] = []
    recorder.ondataavailable = (e) => e.data.size > 0 && chunks.push(e.data)

    // Listen to the level to notice when the student starts, then stops, talking.
    const context = new AudioContext()
    const analyser = context.createAnalyser()
    analyser.fftSize = 1024
    context.createMediaStreamSource(stream).connect(analyser)
    const samples = new Float32Array(analyser.fftSize)
    this.analyser = analyser
    this.levelSamples = new Float32Array(analyser.fftSize)
    const startedAt = performance.now()
    let heardSpeech = false
    let lastSound = startedAt
    const timer = window.setInterval(() => {
      analyser.getFloatTimeDomainData(samples)
      let sum = 0
      for (const s of samples) sum += s * s
      const now = performance.now()
      if (Math.sqrt(sum / samples.length) > SILENCE_LEVEL) {
        heardSpeech = true
        lastSound = now
      }
      const done = heardSpeech ? now - lastSound > END_OF_SPEECH_MS : now - startedAt > NO_SPEECH_MS
      if ((done || now - startedAt > MAX_RECORDING_MS) && recorder.state === 'recording') recorder.stop()
    }, 100)

    recorder.onstop = async () => {
      window.clearInterval(timer)
      stream.getTracks().forEach((t) => t.stop())
      context.close().catch(() => {})
      this.recorder = null
      this.analyser = null
      this.levelSamples = null
      if (!heardSpeech || chunks.length === 0) {
        handlers.onError("Je n'ai rien entendu. Rapproche-toi du micro et réessaie.")
        handlers.onEnd()
        return
      }
      handlers.onPartial('…')
      const text = await transcribe(new Blob(chunks, { type: recorder.mimeType || 'audio/webm' }))
      handlers.onPartial('')
      if (text === null) handlers.onError("Je n'ai pas pu comprendre l'enregistrement. Réessaie, ou écris ta réponse.")
      else if (text) handlers.onFinal(text)
      else handlers.onError("Je n'ai rien compris. Réessaie en parlant un peu plus fort.")
      handlers.onEnd()
    }
    recorder.start()
  }

  stop() {
    if (this.recorder?.state === 'recording') this.recorder.stop()
  }
}

async function transcribe(audio: Blob): Promise<string | null> {
  const form = new FormData()
  const extension = audio.type.includes('mp4') ? 'm4a' : 'webm'
  form.append('audio', audio, `parole.${extension}`)
  try {
    const response = await fetch(`${API_BASE_URL}/voice/transcription`, { method: 'POST', credentials: 'include', body: form })
    if (!response.ok) return null
    const data = (await response.json()) as { text?: string }
    return (data.text ?? '').trim()
  } catch {
    return null
  }
}

type VoiceStatus = { speech: boolean; transcription: boolean }
let voiceStatus: Promise<VoiceStatus> | null = null

/** Which speech services the server has (voice, transcription); asked once. */
function serverVoiceStatus(): Promise<VoiceStatus> {
  voiceStatus ??= fetch(`${API_BASE_URL}/voice/status`, { credentials: 'include' })
    .then((r) => (r.ok ? r.json() : {}))
    .then((d: Partial<VoiceStatus>) => ({ speech: Boolean(d.speech), transcription: Boolean(d.transcription) }))
    .catch(() => ({ speech: false, transcription: false }))
  return voiceStatus
}

/** Uses the server's voice when there is one, the browser's otherwise. */
class AutoSynthesizer implements SpeechSynthesizer {
  constructor(private readonly server: ServerSynthesizer, private readonly browser: SpeechSynthesizer) {
    serverVoiceStatus()
  }

  get supported() {
    return this.server.supported || this.browser.supported
  }

  prefetch(text: string) {
    serverVoiceStatus().then((s) => s.speech && this.server.prefetch(text))
  }

  async speak(text: string) {
    return (await serverVoiceStatus()).speech ? this.server.speak(text) : this.browser.speak(text)
  }

  level() {
    return this.server.level()
  }

  cancel() {
    this.server.cancel()
    this.browser.cancel()
  }
}

class AutoRecognizer implements SpeechRecognizer {
  private stopped = false

  constructor(private readonly server: ServerRecognizer, private readonly browser: BrowserRecognizer) {
    serverVoiceStatus()
  }

  get supported() {
    return this.server.supported || this.browser.supported
  }

  start(handlers: Parameters<SpeechRecognizer['start']>[0]) {
    this.stopped = false
    serverVoiceStatus().then((s) => {
      if (this.stopped) return handlers.onEnd()
      if (s.transcription && this.server.supported) this.server.start(handlers)
      else this.browser.start(handlers)
    })
  }

  stop() {
    this.stopped = true
    this.server.stop()
    this.browser.stop()
  }

  level() {
    return this.server.level()
  }
}

export interface SpeechServices {
  recognizer: SpeechRecognizer
  synthesizer: SpeechSynthesizer
}

let services: SpeechServices | null = null

export function createSpeechServices(): SpeechServices {
  if (!services) {
    const browserSynthesizer = new BrowserSynthesizer()
    services = {
      recognizer: new AutoRecognizer(new ServerRecognizer(), new BrowserRecognizer()),
      synthesizer: new AutoSynthesizer(new ServerSynthesizer(browserSynthesizer), browserSynthesizer),
    }
  }
  return services
}
