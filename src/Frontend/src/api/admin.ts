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

// ---------- Accounts ----------

export type Role = 'Student' | 'Parent' | 'Admin' | 'Teacher'

export interface AdminUserRow {
  id: string
  fullName: string
  email: string
  role: Role
  isActive: boolean
  createdAt: string
  /** « 2nde », once the questionnaire is filled in. */
  level: string | null
  /** His last message to Paul. */
  lastActivity: string | null
  messages30: number
  cost30: number
}

export interface AdminUserPage {
  users: AdminUserRow[]
  total: number
  page: number
  pageSize: number
}

export interface AdminLinkedUser {
  id: string
  fullName: string
  email: string
}

export interface AdminAudit {
  id: string
  createdAt: string
  adminEmail: string
  action: 'create' | 'update' | 'reset-password' | 'deactivate' | 'activate' | 'revoke-sessions' | 'delete'
  targetUserId: string | null
  targetEmail: string | null
  details: string | null
}

export interface AdminUserDetail {
  id: string
  fullName: string
  email: string
  role: Role
  isActive: boolean
  createdAt: string
  updatedAt: string | null
  sessionsRevokedAt: string | null
  level: string | null
  onboardingCompleted: boolean
  subjects: string[]
  parents: AdminLinkedUser[]
  children: AdminLinkedUser[]
  lastActivity: string | null
  conversationCount: number
  messageCount: number
  messages30: number
  exerciseCount: number
  flashcardCount: number
  cost30: number
  costTotal: number
  /** Titles only, never what was said. */
  conversations: { id: string; title: string; mode: string; updatedAt: string; messages: number }[]
  journal: AdminAudit[]
}

export interface UserFilters {
  search?: string
  role?: Role | ''
  status?: 'active' | 'inactive' | ''
  page?: number
}

export async function listUsers(filters: UserFilters): Promise<AdminUserPage> {
  const params = Object.fromEntries(Object.entries(filters).filter(([, v]) => v !== '' && v !== undefined))
  return (await client.get<AdminUserPage>('/admin/users', { params })).data
}

export async function getUser(id: string): Promise<AdminUserDetail> {
  return (await client.get<AdminUserDetail>(`/admin/users/${id}`)).data
}

export async function updateUser(id: string, changes: { fullName?: string; email?: string }): Promise<void> {
  await client.patch(`/admin/users/${id}`, changes)
}

/** A new password (a temporary one when none is given); the account's sessions are closed. Returns it once. */
export async function resetPassword(id: string, password?: string): Promise<string> {
  return (await client.post<{ password: string }>(`/admin/users/${id}/password`, { password: password || null })).data.password
}

export async function setActive(id: string, active: boolean): Promise<void> {
  await client.post(`/admin/users/${id}/${active ? 'activate' : 'deactivate'}`)
}

export async function revokeSessions(id: string): Promise<void> {
  await client.post(`/admin/users/${id}/revoke-sessions`)
}

export async function deleteUser(id: string): Promise<void> {
  await client.delete(`/admin/users/${id}`)
}

export async function createUser(user: { email: string; fullName: string; role: 'Student' | 'Parent'; password?: string }) {
  return (await client.post<{ id: string; password: string }>('/admin/users', { ...user, password: user.password || null })).data
}

export async function getJournal(): Promise<AdminAudit[]> {
  return (await client.get<AdminAudit[]>('/admin/journal')).data
}

/** The French message the server gave, or a general one. */
export function adminError(error: unknown, fallback = 'L’action a échoué. Réessaie.'): string {
  const message = (error as { response?: { data?: { message?: string } } })?.response?.data?.message
  return message || fallback
}
