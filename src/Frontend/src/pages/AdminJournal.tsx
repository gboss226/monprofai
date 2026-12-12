import { useEffect, useState } from 'react'
import { AdminAudit, getJournal } from '../api/admin'
import { AdminFrame } from '../components/admin/AdminFrame'
import { Card, SkeletonList } from '../components/ui'
import { Journal } from './AdminUser'

/** What the administrators did on accounts, newest first. */
export function AdminJournal() {
  const [entries, setEntries] = useState<AdminAudit[] | null>(null)
  const [error, setError] = useState(false)

  useEffect(() => {
    getJournal()
      .then(setEntries)
      .catch(() => setError(true))
  }, [])

  return (
    <AdminFrame>
      <h1 className="text-display font-bold tracking-tight text-slate-900">Journal</h1>
      <p className="mt-1 text-note text-slate-500">Les 100 dernières actions des administrateurs sur les comptes.</p>
      {error && (
        <p className="mt-4 rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-red-700" role="alert">
          Impossible de charger le journal. Recharge la page.
        </p>
      )}
      {!entries && !error && <SkeletonList count={4} className="mt-4 h-14 rounded-xl" />}
      {entries && (
        <Card className="mt-4 px-4 py-2">
          <Journal entries={entries} showTarget />
        </Card>
      )}
    </AdminFrame>
  )
}
