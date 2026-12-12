import { subjectLook } from '../../store/subjectStore'

const SUBJECTS = ['Mathématiques', 'Français', 'Histoire-Géographie', 'Anglais', 'SVT', 'Physique-Chimie', 'Technologie']

/** A few notions of the programme, from 6ème to Terminale. */
const NOTIONS = [
  'Fractions',
  'Théorème de Pythagore',
  'Le passé composé',
  'La photosynthèse',
  'Théorème de Thalès',
  'La Révolution française',
  'Present perfect',
  'Fonctions affines',
  'La loi d’Ohm',
  'Équations du 1er degré',
  'Les nombres complexes',
  'La cellule',
  'Proportionnalité',
  'Le subjonctif',
]

/** Two rows sliding in opposite directions: the subjects, then notions of the programme. Pauses under the mouse. */
export function SubjectMarquee() {
  return (
    <div className="space-y-4" aria-label="Matières et notions couvertes">
      <div className="marquee overflow-hidden">
        <ul className="marquee-track gap-4 pr-4">
          {[...SUBJECTS, ...SUBJECTS].map((name, index) => {
            const { Icon, tile, label } = subjectLook(name)
            return (
              <li
                key={index}
                aria-hidden={index >= SUBJECTS.length}
                className="flex shrink-0 items-center gap-3 rounded-2xl border border-slate-200 bg-white py-3 pl-3 pr-5 shadow-sm"
              >
                <span className={`flex h-10 w-10 items-center justify-center rounded-xl ${tile}`}>
                  <Icon size={20} />
                </span>
                <span className="font-display font-semibold text-slate-800">{label}</span>
              </li>
            )
          })}
        </ul>
      </div>
      <div className="marquee overflow-hidden">
        <ul className="marquee-track marquee-reverse gap-3 pr-3">
          {[...NOTIONS, ...NOTIONS].map((notion, index) => (
            <li
              key={index}
              aria-hidden={index >= NOTIONS.length}
              className="shrink-0 rounded-full border border-blue-100 bg-blue-50 px-4 py-2 text-sm font-medium text-blue-800"
            >
              {notion}
            </li>
          ))}
        </ul>
      </div>
    </div>
  )
}
