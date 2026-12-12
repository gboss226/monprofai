import { useEffect, useMemo, useState } from 'react'
import { useParams } from 'react-router-dom'
import { sendPhotoDrop } from '../api/photoDrops'
import { CameraIcon } from '../components/icons'
import { ImageError, prepareImage } from '../utils/image'

/**
 * Opened on the phone from the QR code: take the photo of the answer and send it to the computer. No login: the link is
 * the key, and it lasts a quarter of an hour.
 */
export function PhonePhoto() {
  const { token = '' } = useParams()
  const [photo, setPhoto] = useState<Blob | null>(null)
  const [sending, setSending] = useState(false)
  const [sent, setSent] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const preview = useMemo(() => (photo ? URL.createObjectURL(photo) : null), [photo])
  useEffect(() => () => (preview ? URL.revokeObjectURL(preview) : undefined), [preview])

  const take = async (file: File | undefined) => {
    setError(null)
    if (!file) return
    try {
      setPhoto(await prepareImage(file))
    } catch (e) {
      setError(e instanceof ImageError ? e.message : 'Cette photo n’a pas pu être ouverte.')
    }
  }

  const send = async () => {
    if (!photo) return
    setError(null)
    setSending(true)
    try {
      await sendPhotoDrop(token, photo)
      setSent(true)
    } catch (e) {
      setError(e instanceof Error ? e.message : 'La photo n’a pas pu être envoyée.')
    } finally {
      setSending(false)
    }
  }

  return (
    <main className="mx-auto flex min-h-screen max-w-md flex-col px-5 py-8">
      <p className="text-[13px] font-semibold uppercase tracking-wide text-blue-700">MonProfIA</p>
      {sent ? (
        <>
          <h1 className="mt-2 text-[22px] font-semibold text-slate-900">C’est envoyé ✓</h1>
          <p className="mt-2 text-[15px] text-slate-600">Regarde ton ordinateur : ta photo y est. Envoie-la à Paul pour qu’il corrige.</p>
        </>
      ) : (
        <>
          <h1 className="mt-2 text-[22px] font-semibold text-slate-900">Photo de ta réponse</h1>
          <p className="mt-1 text-[15px] text-slate-600">Prends ta copie en photo, bien à plat et bien éclairée.</p>
          {preview && <img src={preview} alt="Ta photo" className="mt-5 max-h-[50vh] w-full rounded-xl border border-slate-200 object-contain" />}
          <label className={`mt-5 flex h-12 cursor-pointer items-center justify-center gap-2 rounded-xl text-[16px] font-semibold ${photo ? 'border border-slate-300 text-slate-800' : 'bg-blue-700 text-white'}`}>
            <CameraIcon size={18} />
            {photo ? 'Reprendre la photo' : 'Prendre la photo'}
            <input type="file" accept="image/*" capture="environment" className="sr-only" onChange={(e) => take(e.target.files?.[0])} />
          </label>
          {photo && (
            <button onClick={send} disabled={sending} className="mt-3 h-12 rounded-xl bg-blue-700 text-[16px] font-semibold text-white disabled:opacity-60">
              {sending ? 'Envoi…' : 'Envoyer à mon ordinateur'}
            </button>
          )}
          {error && (
            <p className="mt-3 text-[14px] text-red-700" role="alert">
              {error}
            </p>
          )}
        </>
      )}
    </main>
  )
}
