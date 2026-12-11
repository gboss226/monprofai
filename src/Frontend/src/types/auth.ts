/** Chosen at registration: « Je suis un élève / Je suis un parent ». */
export type AccountType = 'Student' | 'Parent'

export interface User {
  id: string
  email: string
  fullName: string
  /** A parent follows students and has his own space (/parent). */
  role: 'Student' | 'Teacher' | 'Admin' | 'Parent'
}

export interface LoginRequest {
  email: string
  password: string
}

export interface LoginResponse {
  accessToken: string
  refreshToken: string
  user: User
}

export interface RegisterRequest {
  email: string
  fullName: string
  password: string
  role: AccountType
}

export interface RegisterResponse {
  userId: string
  email: string
}
