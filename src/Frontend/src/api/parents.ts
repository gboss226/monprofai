import { isAxiosError } from 'axios'
import client from './client'
import { WeekDay } from './home'
import { Programme } from './pages'

// ---------- The student: who follows me, and my code ----------

export interface Invite {
  /** « K7Q-29F » */
  code: string
  expiresAt: string
}

export interface MyParents {
  parents: { parentId: string; name: string; since: string }[]
  /** The code still valid, if any. */
  invite: Invite | null
}

export const getMyParents = async () => (await client.get<MyParents>('/my-parents')).data
export const createInvite = async () => (await client.post<Invite>('/my-parents/invite')).data
export const cancelInvite = async () => void (await client.delete('/my-parents/invite'))
export const removeParent = async (parentId: string) => void (await client.delete(`/my-parents/${parentId}`))

// ---------- The parent: the children I follow, read only ----------

export interface Child {
  id: string
  name: string
  /** « 3ème »; null before the child answered the questionnaire. */
  level: string | null
  lastActivity: string | null
}

export interface ChildWeek {
  monday: string
  days: WeekDay[]
  totalMinutes: number
  total: string
  activeDays: number
}

export interface ChildPlan {
  id: string
  /** Empty: every subject. */
  subjects: string[]
  thisWeek: { title: string; chapter: string; minutes: number; done: boolean; succeeded: boolean }[]
  done: number
  succeeded: number
  lastWeek: { planned: number; done: number; succeeded: number } | null
}

export interface ChildOverview {
  name: string
  level: string | null
  /** Oldest first; the last one is this week. */
  weeks: ChildWeek[]
  plans: ChildPlan[]
  tests: { date: string; subject: string; topic: string }[]
  blocks: {
    notionId: string
    title: string
    subject: string
    since: string | null
    /** « 3ème · Factoriser une expression » : the older notion it comes from. */
    from: string | null
  }[]
}

export interface ChildSession {
  id: string
  title: string
  chapter: string | null
  startedAt: string
  minutes: number
  /** Paul's summary; null until he made one. */
  summary: string | null
  exercises: number
  succeeded: number
}

export const listChildren = async () => (await client.get<Child[]>('/parent/children')).data
export const getChildOverview = async (id: string) =>
  (await client.get<ChildOverview>(`/parent/children/${id}`, { params: { tzOffset: new Date().getTimezoneOffset() } })).data
export const getChildProgramme = async (id: string) => (await client.get<Programme>(`/parent/children/${id}/programme`)).data
export const getChildSessions = async (id: string) => (await client.get<ChildSession[]>(`/parent/children/${id}/sessions`)).data
export const removeChild = async (id: string) => void (await client.delete(`/parent/children/${id}`))

/** Follows a child with the code he gave. Throws an Error with the message to show. */
export async function addChild(code: string): Promise<string> {
  try {
    return (await client.post<{ id: string }>('/parent/children', { code })).data.id
  } catch (e) {
    if (isAxiosError(e) && e.response?.status === 429) throw new Error('Trop d’essais. Attends quelques minutes avant de réessayer.')
    throw new Error((isAxiosError(e) && e.response?.data?.message) || 'L’ajout a échoué. Réessaie.')
  }
}
