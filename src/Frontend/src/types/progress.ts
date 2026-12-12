import { masteryTone } from '../components/ui/Mastery'

export interface NotionMastery {
  notionId: string
  /** From 0 to 1. */
  score: number
  exercisesCount: number
  lastActivity: string
}

export interface RecentResult {
  exerciseId: string
  notionId: string
  notionTitle: string
  succeeded: boolean
  hintsUsed: number
  attempts: number
  masteryBefore: number
  masteryAfter: number
  completedAt: string
}

/** The student's latest course, for "la dernière fois…". */
export interface LastCourse {
  conversationId: string
  notionId: string | null
  notionTitle: string | null
  /** The tutor's summary, or the facts of the course. */
  summary: string
  updatedAt: string
}

export interface Progress {
  masteries: NotionMastery[]
  recentResults: RecentResult[]
  lastCourse: LastCourse | null
}

/** A colour from red (0) to green (1) for the notion map; grey when never worked on. */
export function masteryColor(score: number | undefined): string {
  if (score === undefined) return 'hsl(220 14% 84%)'
  return `hsl(${Math.round(Math.min(1, Math.max(0, score)) * 125)} 70% ${48 - score * 6}%)`
}

export interface MasteryLevel {
  label: string
  /** Tailwind classes for the bar and the badge. */
  bar: string
  badge: string
}

/** Same thresholds as the tutor's prompt (TutorPromptBuilder.MasteryLabel) and the rest of the site. */
export function masteryLevel(score: number | undefined): MasteryLevel {
  const tone = masteryTone(score, 'À découvrir')
  return { label: tone.label === 'Maîtrisé' ? 'Maîtrisée' : tone.label, bar: tone.bar, badge: tone.pill }
}

export const percent = (score: number) => `${Math.round(score * 100)} %`
