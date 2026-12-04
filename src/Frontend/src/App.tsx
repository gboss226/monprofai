import { lazy, Suspense } from 'react'
import { BrowserRouter as Router, Routes, Route, Navigate } from 'react-router-dom'
import { Login } from './pages/Login'
import { Register } from './pages/Register'
import { Dashboard } from './pages/Dashboard'
import { Onboarding } from './pages/Onboarding'
import { ProtectedRoute } from './components/ProtectedRoute'
import { TutorPicker } from './pages/TutorPicker'

// Loaded on demand: Markdown + KaTeX weigh more than the rest of the app.
const TutorChat = lazy(() => import('./pages/TutorChat').then((m) => ({ default: m.TutorChat })))
const ExerciseNew = lazy(() => import('./pages/ExerciseNew').then((m) => ({ default: m.ExerciseNew })))
const ExerciseSolve = lazy(() => import('./pages/ExerciseSolve').then((m) => ({ default: m.ExerciseSolve })))
const Progress = lazy(() => import('./pages/Progress').then((m) => ({ default: m.Progress })))
const CoursePage = lazy(() => import('./pages/CoursePage').then((m) => ({ default: m.CoursePage })))
const NotionMap = lazy(() => import('./pages/NotionMap').then((m) => ({ default: m.NotionMap })))
const Flashcards = lazy(() => import('./pages/Flashcards').then((m) => ({ default: m.Flashcards })))
const StudyPlanPage = lazy(() => import('./pages/StudyPlanPage').then((m) => ({ default: m.StudyPlanPage })))

const loading = <p className="p-6 text-gray-500">Chargement…</p>

function App() {
  return (
    <Router>
      <Routes>
        <Route path="/login" element={<Login />} />
        <Route path="/register" element={<Register />} />
        <Route
          path="/onboarding"
          element={
            <ProtectedRoute>
              <Onboarding />
            </ProtectedRoute>
          }
        />
        <Route
          path="/dashboard"
          element={
            <ProtectedRoute>
              <Dashboard />
            </ProtectedRoute>
          }
        />
        <Route
          path="/tutor"
          element={
            <ProtectedRoute>
              <TutorPicker />
            </ProtectedRoute>
          }
        />
        {/* Same element for both paths: starting a conversation switches the URL without remounting the chat. */}
        {['/tutor/:notionId', '/tutor/c/:conversationId'].map((path) => (
          <Route
            key={path}
            path={path}
            element={
              <ProtectedRoute>
                <Suspense fallback={<p className="p-6 text-gray-500">Chargement…</p>}>
                  <TutorChat />
                </Suspense>
              </ProtectedRoute>
            }
          />
        ))}
        <Route
          path="/exercises/new"
          element={
            <ProtectedRoute>
              <Suspense fallback={loading}>
                <ExerciseNew />
              </Suspense>
            </ProtectedRoute>
          }
        />
        <Route
          path="/exercises/:exerciseId"
          element={
            <ProtectedRoute>
              <Suspense fallback={loading}>
                <ExerciseSolve />
              </Suspense>
            </ProtectedRoute>
          }
        />
        <Route
          path="/progress"
          element={
            <ProtectedRoute>
              <Suspense fallback={loading}>
                <Progress />
              </Suspense>
            </ProtectedRoute>
          }
        />
        {/* The guided course: from the home page, from a notion, or resumed. Same element for the three paths. */}
        {['/cours', '/cours/n/:notionId', '/cours/c/:conversationId'].map((path) => (
          <Route
            key={path}
            path={path}
            element={
              <ProtectedRoute>
                <Suspense fallback={loading}>
                  <CoursePage />
                </Suspense>
              </ProtectedRoute>
            }
          />
        ))}
        {(
          [
            ['/carte', <NotionMap />],
            ['/flashcards/:notionId', <Flashcards />],
            ['/plan', <StudyPlanPage />],
          ] as const
        ).map(([path, page]) => (
          <Route
            key={path}
            path={path}
            element={
              <ProtectedRoute>
                <Suspense fallback={loading}>{page}</Suspense>
              </ProtectedRoute>
            }
          />
        ))}
        <Route path="/" element={<Navigate to="/dashboard" replace />} />
      </Routes>
    </Router>
  )
}

export default App
