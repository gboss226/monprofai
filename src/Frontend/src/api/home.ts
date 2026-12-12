import client from './client'

/** The next test, from a revision plan with a date. */
export interface NextTest {
  /** AAAA-MM-JJ */
  date: string
  topic: string
  /** The course of the revision plan; null for a test noted in the planning. */
  conversationId: string | null
  subject?: string | null
}

/** Where the latest course stopped. */
export interface Resume {
  conversationId: string
  /** « Ch. 3 Dérivation » */
  chapter: string | null
  title: string
  updatedAt: string
  /** « Exemple guidé, étape 2 sur 4. » */
  step: string | null
  /** Paul's last question, or the summary of the course (may contain $…$). */
  next: string | null
  /** The last formulas of the board (LaTeX), most recent last. */
  formulas: string[]
}

export interface TodayItem {
  kind: 'exercice' | 'flashcards' | 'revoir' | 'plan'
  title: string
  detail: string
  done: boolean
  /** A page of the app, if the line leads somewhere. */
  link: string | null
}

export interface WeekDay {
  date: string
  minutes: number
  isToday: boolean
}

export interface ChapterProgress {
  /** Its number in the programme of its subject. */
  number: number
  subject: string
  id: string
  title: string
  /** 0 to 1; null when not started. */
  mastery: number | null
  current: boolean
}

export interface HomeStudyPlan {
  done: number
  total: number
  nextTitle: string | null
  nextNotionId: string | null
  nextMinutes: number | null
  nextWeek: number | null
}

export interface Home {
  level: string | null
  nextTest: NextTest | null
  resume: Resume | null
  today: TodayItem[]
  week: { days: WeekDay[]; totalMinutes: number; total: string }
  programme: ChapterProgress[]
  /** His subjects with no chapter in his class yet (« Autre »…): Paul works from his own course. */
  missingSubjects: string[]
  studyPlan: HomeStudyPlan | null
  flashcardsDue: number
  flashcardsNotionId: string | null
  /** Days of work in a row up to today (or yesterday), counted by the server across weeks. */
  streak: number
}

/** Everything the home page shows; "today" and the week follow the browser's time zone. */
export async function getHome(): Promise<Home> {
  const response = await client.get<Home>('/home', { params: { tzOffset: new Date().getTimezoneOffset() } })
  return response.data
}
