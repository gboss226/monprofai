import { ChangeEvent, ReactNode, useEffect, useRef, useState } from 'react'
import { ImageError, prepareImage } from '../utils/image'
import { CameraIcon } from './icons'

function blobToDataUrl(blob: Blob): Promise<string> {
  return new Promise((resolve, reject) => {
    const reader = new FileReader()
    reader.onload = () => resolve(reader.result as string)
    reader.onerror = () => reject(reader.error)
    reader.readAsDataURL(blob)
  })
}

/**
 * "Show my copy": the camera (rear one on phones) with a live preview and a shutter, or a photo from the gallery.
 * The picture is resized like any exercise photo and sent to the tutor; nothing is recorded or kept.
 */
export function CopyCapture({
  onPhoto,
  disabled,
  className = 'h-11 w-11 rounded-full shrink-0 text-lg bg-slate-100 hover:bg-slate-200 disabled:opacity-40',
  children,
}: {
  onPhoto: (dataUrl: string) => void
  disabled?: boolean
  /** Style of the button. */
  className?: string
  /** Content of the button (a camera emoji by default). */
  children?: ReactNode
}) {
  const [open, setOpen] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const videoRef = useRef<HTMLVideoElement>(null)
  const streamRef = useRef<MediaStream | null>(null)
  const fileRef = useRef<HTMLInputElement>(null)

  const stopCamera = () => {
    streamRef.current?.getTracks().forEach((t) => t.stop())
    streamRef.current = null
  }

  useEffect(() => () => stopCamera(), [])

  const openCamera = async () => {
    setError(null)
    if (!navigator.mediaDevices?.getUserMedia) {
      setError('La caméra n’est pas disponible ici : envoie plutôt une photo.')
      return
    }
    setOpen(true)
    try {
      const stream = await navigator.mediaDevices.getUserMedia({
        video: { facingMode: { ideal: 'environment' }, width: { ideal: 1920 }, height: { ideal: 1080 } },
        audio: false,
      })
      streamRef.current = stream
      if (videoRef.current) {
        videoRef.current.srcObject = stream
        await videoRef.current.play().catch(() => {})
      }
    } catch {
      setError('Impossible d’ouvrir la caméra. Autorise-la dans ton navigateur, ou envoie une photo.')
      setOpen(false)
    }
  }

  const close = () => {
    stopCamera()
    setOpen(false)
  }

  const send = async (source: File | Blob) => {
    setBusy(true)
    setError(null)
    try {
      const photo = await prepareImage(source instanceof File ? source : new File([source], 'copie.jpg', { type: source.type }))
      onPhoto(await blobToDataUrl(photo))
      close()
    } catch (err) {
      setError(err instanceof ImageError ? err.message : 'La photo n’a pas pu être préparée. Réessaie.')
    } finally {
      setBusy(false)
    }
  }

  const shoot = () => {
    const video = videoRef.current
    if (!video || !video.videoWidth) return
    const canvas = document.createElement('canvas')
    canvas.width = video.videoWidth
    canvas.height = video.videoHeight
    canvas.getContext('2d')?.drawImage(video, 0, 0)
    canvas.toBlob((blob) => blob && send(blob), 'image/jpeg', 0.92)
  }

  const onFile = (e: ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0]
    e.target.value = ''
    if (file) send(file)
  }

  return (
    <>
      <input ref={fileRef} type="file" accept="image/*" hidden onChange={onFile} />
      <button
        type="button"
        onClick={openCamera}
        disabled={disabled || busy}
        title="Montrer ma copie au prof"
        className={className}
      >
        {children ?? <CameraIcon size={18} />}
        <span className="sr-only">Montrer ma copie au prof</span>
      </button>
      {error && !open && (
        <p role="alert" className="fixed bottom-24 left-1/2 -translate-x-1/2 z-40 rounded bg-red-600 px-3 py-2 text-sm text-white shadow">
          {error}
        </p>
      )}

      {open && (
        <div className="fixed inset-0 z-50 flex flex-col bg-black" role="dialog" aria-modal="true" aria-label="Montrer ma copie">
          <div className="flex items-center justify-between px-4 py-3 text-white">
            <span className="flex items-center gap-2 text-sm">
              <span className="h-2.5 w-2.5 rounded-full bg-red-500 animate-pulse" aria-hidden />
              Caméra active · rien n’est enregistré
            </span>
            <button type="button" onClick={close} className="text-sm underline">
              Fermer
            </button>
          </div>
          <video ref={videoRef} playsInline muted className="flex-1 min-h-0 w-full object-contain" />
          {error && <p className="px-4 py-2 text-sm text-red-300">{error}</p>}
          <div className="flex items-center justify-center gap-4 px-4 py-5" style={{ paddingBottom: 'calc(1.25rem + env(safe-area-inset-bottom))' }}>
            <button
              type="button"
              onClick={() => fileRef.current?.click()}
              disabled={busy}
              className="h-11 px-4 rounded-full bg-white/15 text-white text-sm"
            >
              Choisir une photo
            </button>
            <button
              type="button"
              onClick={shoot}
              disabled={busy}
              aria-label="Prendre la photo et l’envoyer au prof"
              className="h-16 w-16 rounded-full border-4 border-white bg-white/30 disabled:opacity-40"
            />
            <span className="w-[7.5rem] text-center text-xs text-white/70">{busy ? 'Envoi…' : 'Cadre bien ta copie'}</span>
          </div>
        </div>
      )}
    </>
  )
}
