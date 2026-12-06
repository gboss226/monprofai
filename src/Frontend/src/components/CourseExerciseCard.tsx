import { CourseExercise } from '../api/course'
import { percent } from '../types/progress'
import { MathMarkdown } from './MathMarkdown'

/** An exercise given during the course, with the hints and answers so far and, once over, its result. */
export function CourseExerciseCard({ exercise, number, current }: { exercise: CourseExercise; number: number; current: boolean }) {
  const result = exercise.result
  return (
    <article
      className={`rounded-lg border px-4 py-3 ${current ? 'border-blue-300 bg-white shadow-sm' : 'border-gray-200 bg-gray-50'}`}
      aria-label={`Exercice ${number}`}
    >
      <p className="text-xs font-semibold uppercase tracking-wide text-gray-500 mb-1">
        Exercice {number}
        {result && (result.succeeded ? ' · ✅ réussi' : ' · 📖 solution consultée')}
      </p>
      <div className="relative text-gray-900">
        <MathMarkdown content={exercise.statement} />
      </div>

      {exercise.hints.length > 0 && (
        <ol className="mt-3 space-y-2">
          {exercise.hints.map((hint) => (
            <li key={hint.level} className={`rounded-md px-3 py-2 text-sm ${hint.level === 4 ? 'bg-green-50' : 'bg-blue-50'}`}>
              <p className="text-xs font-semibold text-gray-600 mb-0.5">
                {hint.level === 4 ? hint.title : `Indice ${hint.level} · ${hint.title}`}
              </p>
              <div className="relative">
                <MathMarkdown content={hint.content} />
              </div>
            </li>
          ))}
        </ol>
      )}

      {exercise.attempts.length > 0 && (
        <ul className="mt-3 space-y-1 text-sm" aria-label="Tes réponses">
          {exercise.attempts.map((a, i) => (
            <li key={a.id ?? i} className={a.isCorrect ? 'text-green-800' : 'text-red-800'}>
              {a.isCorrect ? '✅' : '❌'} « {a.answer} »
              {a.errorKind && (
                <span className={`ml-1.5 inline-block rounded-full px-2 py-0.5 text-[11px] font-medium align-middle ${a.errorKind === 'calcul' ? 'bg-amber-100 text-amber-900' : 'bg-purple-100 text-purple-900'}`}>
                  {a.errorKind === 'calcul' ? 'Erreur de calcul' : `Erreur de méthode${a.difficultyNotion ? ` · ${a.difficultyNotion}` : ''}`}
                </span>
              )}
              {a.feedback ? <span className="text-gray-600"> · {a.feedback}</span> : null}
            </li>
          ))}
        </ul>
      )}

      {result && (
        <p className="mt-3 text-sm text-gray-700">
          Maîtrise de la notion : {percent(result.masteryBefore)} → <strong>{percent(result.masteryAfter)}</strong>
        </p>
      )}
    </article>
  )
}
