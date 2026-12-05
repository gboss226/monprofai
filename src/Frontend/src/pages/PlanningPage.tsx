import { Link } from 'react-router-dom'
import { AppShell } from '../components/AppShell'
import { Timetable } from '../components/planning/Timetable'
import { StudyPlanPage } from './StudyPlanPage'

/**
 * « Comment je m'organise ? » : everything in one timetable. His classes, his sessions with Paul and his activities
 * (with reminders), his tests, and the sessions of his study plan to place in the week. Paul plans with all of it.
 */
export function PlanningPage() {
  return (
    <AppShell title="Mon planning" subtitle="Ton emploi du temps, tes contrôles et ton plan d’étude au même endroit. Paul s’en sert pour préparer tes séances.">
      <Timetable />
    </AppShell>
  )
}

/** The diagnostic and the detail of the study plan (`/plan`): reached from the timetable, to make or remake the plan. */
export function StudyPlanRoute() {
  return (
    <AppShell
      title="Plan d’étude"
      subtitle="Un mini-diagnostic, puis Paul te prépare des séances semaine par semaine. Tu les places dans ton emploi du temps."
      actions={
        <Link to="/planning" className="rounded-lg border border-slate-300 px-4 py-2 text-[15px] text-slate-700 hover:bg-slate-50">
          ← Mon planning
        </Link>
      }
    >
      <div className="max-w-3xl">
        <StudyPlanPage embedded />
      </div>
    </AppShell>
  )
}
