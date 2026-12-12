import client from './client'

export interface AdminSummary {
  students: number
  newStudents7: number
  activeToday: number
  active7: number
  active30: number
  sessionsToday: number
  sessions7: number
  sessions30: number
  costToday: number
  cost7: number
  cost30: number
  /** Cost of the last 30 days per student active over them; null with none. */
  costPerActiveStudent: number | null
  /** The mean cost of the last 7 days, over 30 days. */
  costMonthEstimate: number
  /** AI calls whose model has no price in the configuration: their cost is not counted. */
  unpricedCalls: number
}

export interface AdminDay {
  date: string
  activeStudents: number
  /** Courses or chats with at least one message from the student that day. */
  sessions: number
  messages: number
  newStudents: number
  cost: number
  aiCalls: number
}

export interface AdminModelCost {
  provider: string
  model: string
  kind: 'Chat' | 'Speech' | 'Transcription'
  calls: number
  inputTokens: number
  cacheReadTokens: number
  cacheWriteTokens: number
  outputTokens: number
  characters: number
  cost: number
  unpricedCalls: number
}

export interface AdminStats {
  summary: AdminSummary
  /** The last 30 days, oldest first. */
  days: AdminDay[]
  models: AdminModelCost[]
}

/** Only for an administrator; days follow the browser's time zone. */
export async function getAdminStats(): Promise<AdminStats> {
  const response = await client.get<AdminStats>('/admin/stats', { params: { tzOffset: new Date().getTimezoneOffset() } })
  return response.data
}
