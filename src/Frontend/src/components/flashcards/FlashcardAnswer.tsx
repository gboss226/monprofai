import { useRef, useState } from 'react'
import { checkFlashcardAnswer, FlashcardCheck } from '../../api/flashcards'
import { ACCEPTED_DOCUMENTS, MAX_DOCUMENT_BYTES } from '../../api/courseDocuments'
import { ImageError, prepareImage } from '../../utils/image'
import { StudentSheet } from '../StudentSheet'

type Mode = 'texte' | 'feuille'

/**
 * His answer to a card before he turns it over: typed, written on his sheet, or a photo or file of it. Paul says whether
 * it is right, then the card turns over. Mount it again (key) for each card.
 */
export function FlashcardAnswer({ cardId, onChecked }: { cardId: string; onChecked: (check: FlashcardCheck) => void }) {
  const [mode, setMode] = useState<Mode>('texte')
  const [answer, setAnswer] = useState('')
  const [file, setFile] = useState<File | null>(null)
  const [checking, setChecking] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const input = useRef<HTMLInputElement>(null)

  const send = async (attachment?: { blob: Blob; name: string }) => {
    setError(null)
    setChecking(true)
    try {
      onChecked(await checkFlashcardAnswer(cardId, answer, attachment))
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Paul n’a pas pu lire ta réponse. Réessaie.')
      setChecking(false)
    }
  }

  const sendTyped = async () => {
    if (!file) return send()
    try {
      // A phone photo is several MB: it is made lighter first, like in a course.
      const blob = file.type.startsWith('image/') ? await prepareImage(file) : file
      await send({ blob, name: file.type.startsWith('image/') ? 'photo.jpg' : file.name })
    } catch (e) {
      setError(e instanceof ImageError ? e.message : 'Ce fichier n’a pas pu être envoyé.')
    }
  }

  const sendSheet = async (capture: string) => send({ blob: await (await fetch(capture)).blob(), name: 'feuille.png' })

  const choose = (chosen: File | undefined) => {
    setError(null)
    if (!chosen) return
    if (chosen.size > MAX_DOCUMENT_BYTES) return setError('Le fichier dépasse 10 Mo.')
    setFile(chosen)
  }

  const tab = (value: Mode, label: string) => (
    <button
      type="button"
      role="tab"
      aria-selected={mode === value}
      onClick={() => setMode(value)}
      className={`rounded-full px-3 py-1 text-sm ${mode === value ? 'bg-violet-100 font-semibold text-violet-800' : 'text-slate-600 hover:bg-slate-100'}`}
    >
      {label}
    </button>
  )

  return (
    <div className="mx-auto max-w-xl space-y-3" aria-label="Ta réponse">
      <div className="flex flex-wrap items-center gap-2" role="tablist">
        <span className="text-sm text-slate-600">Ta réponse :</span>
        {tab('texte', 'Écrire')}
        {tab('feuille', 'Sur ma feuille')}
      </div>

      {mode === 'texte' ? (
        <>
          <textarea
            value={answer}
            onChange={(e) => setAnswer(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === 'Enter' && (e.ctrlKey || e.metaKey) && !checking) sendTyped()
            }}
            maxLength={2000}
            rows={3}
            placeholder="Écris ta réponse ici…"
            aria-label="Ta réponse"
            className="w-full rounded-xl border border-slate-300 px-3 py-2 text-[15px] placeholder:text-slate-400"
          />
          <div className="flex flex-wrap items-center gap-3">
            <input ref={input} type="file" accept={ACCEPTED_DOCUMENTS} className="hidden" onChange={(e) => choose(e.target.files?.[0])} />
            {file ? (
              <span className="inline-flex items-center gap-2 rounded-full bg-slate-100 px-3 py-1 text-sm text-slate-700">
                📎 {file.name}
                <button type="button" onClick={() => setFile(null)} className="text-slate-500 hover:text-slate-900" aria-label="Retirer le fichier">
                  ✕
                </button>
              </span>
            ) : (
              <button type="button" onClick={() => input.current?.click()} className="text-sm text-slate-600 underline hover:text-slate-900">
                📷 Joindre une photo ou un fichier
              </button>
            )}
            <button
              type="button"
              onClick={sendTyped}
              disabled={checking || (!answer.trim() && !file)}
              className="ml-auto rounded-full bg-violet-600 px-5 py-2 font-semibold text-white hover:bg-violet-700 disabled:opacity-50"
            >
              {checking ? 'Paul vérifie…' : 'Vérifier ma réponse'}
            </button>
          </div>
        </>
      ) : (
        <StudentSheet
          annotations={[]}
          onShow={sendSheet}
          canSend={!checking}
          watchable={false}
          showLabel={checking ? 'Paul vérifie…' : 'Vérifier ma feuille'}
        />
      )}

      {error && (
        <p className="text-sm text-red-700" role="alert">
          {error}
        </p>
      )}
    </div>
  )
}
