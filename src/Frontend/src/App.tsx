import { lazy, Suspense } from 'react'
import { BrowserRouter as Router, Routes, Route, Navigate } from 'react-router-dom'
import { Login } from './pages/Login'
import { Register } from './pages/Register'
import { Dashboard } from './pages/Dashboard'
import { Onboarding } from './pages/Onboarding'
import { ProtectedRoute } from './components/ProtectedRoute'
import { SubjectPicker } from './pages/SubjectPicker'
import { Landing } from './pages/Landing'
import { PageTitle } from './utils/PageTitle'
import { TutorPicker } from './pages/TutorPicker'
import { Reminders } from './components/planning/Reminders'
import { PageSkeleton } from './components/ui'

// Loaded on demand: Markdown + KaTeX weigh more than the rest of the app.
const TutorChat = lazy(() => import('./pages/TutorChat').then((m) => ({ default: m.TutorChat })))
const ExerciseNew = lazy(() => import('./pages/ExerciseNew').then((m) => ({ default: m.ExerciseNew })))
const ExerciseSolve = lazy(() => import('./pages/ExerciseSolve').then((m) => ({ default: m.ExerciseSolve })))
const CoursePage = lazy(() => import('./pages/CoursePage').then((m) => ({ default: m.CoursePage })))
const NotionMap = lazy(() => import('./pages/NotionMap').then((m) => ({ default: m.NotionMap })))
const Flashcards = lazy(() => import('./pages/Flashcards').then((m) => ({ default: m.Flashcards })))
const ProgrammePage = lazy(() => import('./pages/ProgrammePage').then((m) => ({ default: m.ProgrammePage })))
const ChapterPage = lazy(() => import('./pages/ChapterPage').then((m) => ({ default: m.ChapterPage })))
const RevisePage = lazy(() => import('./pages/RevisePage').then((m) => ({ default: m.RevisePage })))
const SessionsPage = lazy(() => import('./pages/SessionsPage').then((m) => ({ default: m.SessionsPage })))
const PlanningPage = lazy(() => import('./pages/PlanningPage').then((m) => ({ default: m.PlanningPage })))
const PhonePhoto = lazy(() => import('./pages/PhonePhoto').then((m) => ({ default: m.PhonePhoto })))
const StudyPlanRoute = lazy(() => import('./pages/PlanningPage').then((m) => ({ default: m.StudyPlanRoute })))
const DiagnosticPage = lazy(() => import('./pages/DiagnosticPage').then((m) => ({ default: m.DiagnosticPage })))
const ParentHome = lazy(() => import('./pages/ParentHome').then((m) => ({ default: m.ParentHome })))
const ParentAddChild = lazy(() => import('./pages/ParentHome').then((m) => ({ default: m.ParentAddChild })))
const AdminStats = lazy(() => import('./pages/AdminStats').then((m) => ({ default: m.AdminStats })))
const AdminUsers = lazy(() => import('./pages/AdminUsers').then((m) => ({ default: m.AdminUsers })))
const AdminUser = lazy(() => import('./pages/AdminUser').then((m) => ({ default: m.AdminUser })))
const AdminJournal = lazy(() => import('./pages/AdminJournal').then((m) => ({ default: m.AdminJournal })))
const ParentChild = lazy(() => import('./pages/ParentChild').then((m) => ({ default: m.ParentChild })))
const SettingsPage = lazy(() => import('./pages/SettingsPage').then((m) => ({ default: m.SettingsPage })))

const loading = <PageSkeleton />

function App() {
  return (
    <Router>
      <PageTitle />
      {/* The bells of the timetable ring on every page. */}
      <Reminders />
      <Routes>
        <Route path="/login" element={<Login />} />
        <Route path="/register" element={<Register />} />
        {/* Opened on the phone from the QR code of a flashcard: no login, the link is the key. */}
        <Route
          path="/photo/:token"
          element={
            <Suspense fallback={loading}>
              <PhonePhoto />
            </Suspense>
          }
        />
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
                <Suspense fallback={loading}>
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
        {/* The old pages live on in the new menu. */}
        <Route path="/progress" element={<Navigate to="/programme" replace />} />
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
            ['/programme', <ProgrammePage />],
            ['/programme/:chapterId', <ChapterPage />],
            ['/reviser', <RevisePage />],
            ['/seances', <SessionsPage />],
            ['/planning', <PlanningPage />],
            ['/plan', <StudyPlanRoute />],
            ['/parametres', <SettingsPage />],
            ['/diagnostic', <DiagnosticPage />],
            ['/diagnostic/:id', <DiagnosticPage />],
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
        <Route
          path="/matiere"
          element={
            <ProtectedRoute>
              <SubjectPicker />
            </ProtectedRoute>
          }
        />
        {/* The administrator: is the app used, what the AI costs, and the accounts. */}
        {(
          [
            ['/admin', <AdminStats />],
            ['/admin/comptes', <AdminUsers />],
            ['/admin/comptes/:id', <AdminUser />],
            ['/admin/journal', <AdminJournal />],
          ] as const
        ).map(([path, page]) => (
          <Route
            key={path}
            path={path}
            element={
              <ProtectedRoute admin>
                <Suspense fallback={loading}>{page}</Suspense>
              </ProtectedRoute>
            }
          />
        ))}
        {/* The parents' space: the children they follow, read only. */}
        {(
          [
            ['/parent', <ParentHome />],
            ['/parent/ajouter', <ParentAddChild />],
            ['/parent/:childId', <ParentChild tab="suivi" />],
            ['/parent/:childId/programme', <ParentChild tab="programme" />],
            ['/parent/:childId/seances', <ParentChild tab="seances" />],
          ] as const
        ).map(([path, page]) => (
          <Route
            key={path}
            path={path}
            element={
              <ProtectedRoute parent>
                <Suspense fallback={loading}>{page}</Suspense>
              </ProtectedRoute>
            }
          />
        ))}
        {/* Public home page; a logged-in visitor is sent on to their own space. */}
        <Route path="/" element={<Landing />} />
      </Routes>
    </Router>
  )
}

export default App
