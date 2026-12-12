import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { getKnowledgeGaps, KnowledgeGap } from '../api/knowledgeGraph'

/** What Paul is asked: a short reminder on the gap, then back to the notion it blocks. */
const reminderRequest = (gap: KnowledgeGap) =>
  `Fais-moi un rappel ciblé sur « ${gap.root.title} » (${gap.root.level}) : l’essentiel, un exemple, puis deux exercices courts. ` +
  `C’est ce qui me bloque pour « ${gap.blocks[0].title} » : montre-moi à la fin le lien avec cette notion. ` +
  `Je n’ai pas de cours de mon prof là-dessus : commence directement.`

/**
 * Where a difficulty comes from: the older notion behind it, the way up to what it blocks, and the targeted reminder.
 */
export function GapCard({ gap }: { gap: KnowledgeGap }) {
  const others = gap.blocks.length - 1
  return (
    <section className="rounded-2xl border border-amber-200 bg-amber-50 px-4 py-4" aria-label={`Lacune : ${gap.root.title}`}>
      <p className="text-[15px] text-slate-800">
        Ton blocage sur <strong className="font-semibold">« {gap.blocks[0].title} »</strong>
        {others > 0 && ` et ${others} autre${others > 1 ? 's' : ''} notion${others > 1 ? 's' : ''}`} vient{' '}
        {gap.earlierClass ? `d’une notion de ${gap.root.level}` : 'd’une notion vue avant'} :{' '}
        <strong className="font-semibold">« {gap.root.title} »</strong>.
      </p>
      <ol className="mt-3 flex flex-wrap items-center gap-x-2 gap-y-1.5 text-[13px]" aria-label="Le chemin de la lacune à la notion">
        {gap.path.map((n, i) => (
          <li key={n.notionId} className="flex items-center gap-2">
            {i > 0 && (
              <span className="text-amber-600" aria-hidden>
                →
              </span>
            )}
            <span
              className={`rounded-full border px-2.5 py-1 ${
                i === 0 ? 'border-amber-500 bg-amber-100 font-semibold text-amber-950' : 'border-slate-200 bg-white text-slate-700'
              }`}
            >
              {n.level} · {n.title}
            </span>
          </li>
        ))}
      </ol>
      <Link
        to={`/cours/n/${gap.root.notionId}`}
        state={{ start: { message: reminderRequest(gap) } }}
        className="mt-3 inline-block rounded-lg bg-blue-700 px-4 py-2.5 text-[15px] font-semibold text-white hover:bg-blue-800"
      >
        Faire le rappel ciblé
      </Link>
    </section>
  )
}

/** The gap behind a notion (or his most blocking one, without a notion); nothing while there is none. */
export function GapReminder({ notionId, title }: { notionId?: string; title?: string }) {
  const [gap, setGap] = useState<KnowledgeGap | null>(null)

  useEffect(() => {
    let current = true
    setGap(null)
    getKnowledgeGaps(notionId)
      .then((gaps) => current && setGap(gaps[0] ?? null))
      .catch(() => {
        // a help, not the page: it is left out
      })
    return () => {
      current = false
    }
  }, [notionId])

  if (!gap) return null
  return (
    <div>
      {title && <h2 className="mb-3 text-[17px] font-semibold text-slate-900">{title}</h2>}
      <GapCard gap={gap} />
    </div>
  )
}
