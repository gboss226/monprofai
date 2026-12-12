import { TimerState, totalMs } from './CourseTimer'

/**
 * Paul's timer when the student chose the length (« Mode contrôle · 30 min »): his parts are kept, scaled so that they
 * add up to exactly that length (to the tenth of a minute).
 */
export function fitToMinutes(parts: TimerState['parts'], minutes: number): TimerState['parts'] {
  const total = parts.reduce((sum, p) => sum + p.minutes, 0)
  if (parts.length === 0 || total <= 0 || Math.abs(total - minutes) < 0.05) return parts
  const scaled = parts.map((p) => ({ ...p, minutes: Math.max(0.5, Math.round((p.minutes / total) * minutes * 10) / 10) }))
  const rest = minutes - scaled.slice(0, -1).reduce((sum, p) => sum + p.minutes, 0)
  scaled[scaled.length - 1].minutes = Math.max(0.5, Math.round(rest * 10) / 10)
  return scaled
}

/** What Paul says when the time is up. */
export function timeUpMessage(timer: TimerState): { title: string; body: string } {
  const minutes = Math.round(totalMs(timer) / 60_000)
  const length = `${minutes} minute${minutes > 1 ? 's' : ''}`
  switch (timer.mode) {
    case 'examen':
      return { title: 'Paul · Temps écoulé', body: `Les ${length} du contrôle sont écoulées : pose ton stylo, on passe à la correction.` }
    case 'defi':
      return { title: 'Paul · Fin du défi', body: `Les ${length} du défi sont passées ! Dis-moi où tu en es.` }
    default:
      return { title: 'Paul · Temps indicatif atteint', body: `Ça fait ${length}. Prends le temps qu’il te faut pour finir.` }
  }
}

/** A short bell, without a sound file. Silent when the browser does not allow it. */
export function chime() {
  try {
    const AudioContextClass = window.AudioContext ?? (window as unknown as { webkitAudioContext?: typeof AudioContext }).webkitAudioContext
    if (!AudioContextClass) return
    const audio = new AudioContextClass()
    ;[880, 1175, 1568].forEach((frequency, i) => {
      const at = audio.currentTime + i * 0.18
      const tone = audio.createOscillator()
      const gain = audio.createGain()
      tone.type = 'sine'
      tone.frequency.value = frequency
      gain.gain.setValueAtTime(0.0001, at)
      gain.gain.exponentialRampToValueAtTime(0.25, at + 0.02)
      gain.gain.exponentialRampToValueAtTime(0.0001, at + 0.6)
      tone.connect(gain).connect(audio.destination)
      tone.start(at)
      tone.stop(at + 0.65)
    })
    window.setTimeout(() => audio.close().catch(() => {}), 1500)
  } catch {
    // No sound: the message is enough.
  }
}

/** The browser's notification, when he allowed them: it reaches him in another tab or another window too. */
export function notifyTimeUp(timer: TimerState) {
  if (!('Notification' in window) || Notification.permission !== 'granted') return
  const { title, body } = timeUpMessage(timer)
  try {
    const notification = new Notification(title, { body, icon: '/favicon.png', tag: 'course-timer', requireInteraction: timer.mode !== 'indicatif' })
    notification.onclick = () => {
      window.focus()
      notification.close()
    }
  } catch {
    // Some browsers only notify from a service worker: the page message is enough.
  }
}
