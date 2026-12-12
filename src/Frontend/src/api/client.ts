import axios, { AxiosInstance } from 'axios'
import { useSubjectStore } from '../store/subjectStore'

declare module 'axios' {
  interface AxiosRequestConfig {
    // Set on requests whose 401 is handled by the caller (e.g. the session check).
    skipAuthRedirect?: boolean
  }
}

export const API_BASE_URL = import.meta.env.VITE_API_URL || 'http://localhost:5000/api'

const client: AxiosInstance = axios.create({
  baseURL: API_BASE_URL,
  headers: {
    'Content-Type': 'application/json',
  },
  withCredentials: true, // Send cookies with requests
})

// The subject the student is in: the server narrows his programme, sessions, flashcards and plan to it.
client.interceptors.request.use((config) => {
  const subject = useSubjectStore.getState().subject
  if (subject) config.headers.set('X-Subject', encodeURIComponent(subject))
  return config
})

client.interceptors.response.use(
  (response) => response,
  (error) => {
    if (error.response?.status === 401 && !error.config?.skipAuthRedirect) {
      // Clear auth state and redirect to login
      window.location.href = '/login'
    }
    return Promise.reject(error)
  }
)

export default client
