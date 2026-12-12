import { useCallback, useEffect, useRef, useState } from 'react'
import { BoardAction } from '../types/board'
import { toSpeech, takeSentences } from './speakable'
import { SpeechSynthesizer } from './speechServices'

type Item = { kind: 'say'; text: string } | { kind: 'board'; action: BoardAction }

/**
 * Plays the tutor's answer in order: sentences are spoken one by one as soon as they are complete, and each board
 * action is drawn when the voice reaches it, so a figure appears when the tutor talks about it.
 * Without voice, board actions are drawn at once.
 */
export function usePlayback(synthesizer: SpeechSynthesizer, applyBoard: (action: BoardAction) => void, voiceOn: boolean) {
  const queue = useRef<Item[]>([])
  const buffer = useRef('')
  const running = useRef(false)
  const generation = useRef(0)
  const [speaking, setSpeaking] = useState(false)
  /** The sentence being said, for the subtitle under the tutor. */
  const [saying, setSaying] = useState<string | null>(null)
  const applyRef = useRef(applyBoard)
  applyRef.current = applyBoard
  /** Time the last student message was sent, to measure how long the tutor takes to start talking. */
  const sentAt = useRef<number | null>(null)

  const run = useCallback(async () => {
    if (running.current) return
    running.current = true
    const myGeneration = generation.current
    while (queue.current.length > 0 && myGeneration === generation.current) {
      const item = queue.current.shift()!
      if (item.kind === 'board') {
        applyRef.current(item.action)
        continue
      }
      const text = toSpeech(item.text)
      if (!text) continue
      if (sentAt.current !== null) {
        console.info(`[voix] le prof commence à parler ${Math.round(performance.now() - sentAt.current)} ms après la question`)
        sentAt.current = null
      }
      setSpeaking(true)
      setSaying(item.text)
      await synthesizer.speak(text)
    }
    running.current = false
    if (myGeneration === generation.current) {
      setSpeaking(false)
      setSaying(null)
    }
  }, [synthesizer])

  /** Queues a sentence and lets the voice service prepare it while earlier ones are spoken. */
  const say = useCallback(
    (text: string) => {
      queue.current.push({ kind: 'say', text })
      const spoken = toSpeech(text)
      if (spoken) synthesizer.prefetch?.(spoken)
    },
    [synthesizer]
  )

  const pushText = useCallback(
    (chunk: string) => {
      if (!voiceOn) return
      buffer.current += chunk
      const { sentences, rest } = takeSentences(buffer.current)
      buffer.current = rest
      sentences.forEach(say)
      run()
    },
    [voiceOn, run, say]
  )

  const pushBoard = useCallback(
    (action: BoardAction) => {
      if (!voiceOn) {
        applyRef.current(action)
        return
      }
      // Flush what was said so far, so the drawing comes right after it.
      if (buffer.current.trim()) {
        say(buffer.current)
        buffer.current = ''
      }
      queue.current.push({ kind: 'board', action })
      run()
    },
    [voiceOn, run, say]
  )

  /** The answer is complete: speak what is left. */
  const flush = useCallback(() => {
    if (buffer.current.trim()) say(buffer.current)
    buffer.current = ''
    run()
  }, [run, say])

  /** Stops talking now (the student interrupts): drawings still waiting are drawn at once. */
  const interrupt = useCallback(() => {
    generation.current++
    const pending = queue.current
    queue.current = []
    buffer.current = ''
    synthesizer.cancel()
    pending.forEach((item) => item.kind === 'board' && applyRef.current(item.action))
    running.current = false
    setSpeaking(false)
    setSaying(null)
  }, [synthesizer])

  const markSent = useCallback(() => {
    sentAt.current = performance.now()
  }, [])

  useEffect(() => () => synthesizer.cancel(), [synthesizer])

  return { pushText, pushBoard, flush, interrupt, speaking, saying, markSent }
}
