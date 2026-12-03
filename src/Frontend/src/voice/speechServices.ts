/**
 * Voice in and out, behind two small interfaces so that the provider can change without touching the course page.
 *
 * Today: the browser's own speech recognition and synthesis (Web Speech API), free and without any key, best in
 * Chrome and Edge. To use a dedicated voice service later (better French recognition, more natural voice, lower
 * latency), write another implementation of these interfaces that streams audio through the backend - the
 * service's key must stay on the server, like AI_API_KEY - and return it from createSpeechServices().
 */
export interface SpeechRecognizer {
  readonly supported: boolean
  /** Listens until the student stops talking. Partial text comes as he speaks; the final text once at the end. */
  start(handlers: { onPartial: (text: string) => void; onFinal: (text: string) => void; onEnd: () => void; onError: (message: string) => void }): void
  stop(): void
}

export interface SpeechSynthesizer {
  readonly supported: boolean
  /** Speaks one sentence; resolves when it has been said (or cancelled). */
  speak(text: string): Promise<void>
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

export interface SpeechServices {
  recognizer: SpeechRecognizer
  synthesizer: SpeechSynthesizer
}

let services: SpeechServices | null = null

export function createSpeechServices(): SpeechServices {
  services ??= { recognizer: new BrowserRecognizer(), synthesizer: new BrowserSynthesizer() }
  return services
}
