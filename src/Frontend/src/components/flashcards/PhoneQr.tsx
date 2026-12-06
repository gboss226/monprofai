import QRCode from 'qrcode'
import { useCallback, useEffect, useRef, useState } from 'react'
import { openedLocally, openPhotoDrop, takePhotoDrop } from '../../api/photoDrops'

type State = { kind: 'loading' } | { kind: 'ready'; qr: string; url: string } | { kind: 'received' } | { kind: 'expired' } | { kind: 'error' }

const POLL_MS = 2000

/** « Scanne pour prendre la photo avec ton téléphone »: a QR code to a page where the phone takes the photo and sends it here. */
export function PhoneQr({ onPhoto }: { onPhoto: (photo: Blob) => void }) {
  const [state, setState] = useState<State>({ kind: 'loading' })
  const [token, setToken] = useState<string | null>(null)
  // Only the last request counts (a new QR code asked for, or the component left).
  const request = useRef(0)

  const open = useCallback(async () => {
    const mine = ++request.current
    setState({ kind: 'loading' })
    try {
      const drop = await openPhotoDrop()
      const url = `${window.location.origin}/photo/${drop.token}`
      const qr = await QRCode.toDataURL(url, { margin: 1, width: 240, color: { dark: '#0f172a', light: '#ffffff' } })
      if (mine !== request.current) return
      setToken(drop.token)
      setState({ kind: 'ready', qr, url })
    } catch {
      if (mine === request.current) setState({ kind: 'error' })
    }
  }, [])

  useEffect(() => {
    // Opened after a short wait: a component mounted and left at once (React's dev double run) opens nothing.
    const timer = window.setTimeout(open, 50)
    return () => {
      window.clearTimeout(timer)
      request.current++
    }
  }, [open])

  // Waits for the photo while the QR code is shown.
  useEffect(() => {
    if (state.kind !== 'ready' || !token) return
    let stopped = false
    const timer = window.setInterval(async () => {
      const result = await takePhotoDrop(token)
      if (stopped || result === null) return
      window.clearInterval(timer)
      if (result === 'gone') return setState({ kind: 'expired' })
      setState({ kind: 'received' })
      onPhoto(result)
    }, POLL_MS)
    return () => {
      stopped = true
      window.clearInterval(timer)
    }
  }, [state.kind, token, onPhoto])

  const again = (
    <button type="button" onClick={open} className="mt-2 text-[13px] text-blue-700 underline">
      Nouveau QR code
    </button>
  )

  return (
    <div className="flex flex-col items-center justify-center rounded-xl border border-slate-200 bg-white px-4 py-4 text-center">
      {state.kind === 'loading' && <div className="h-[120px] w-[120px] animate-pulse rounded-lg bg-slate-100" aria-label="Préparation du QR code" />}
      {state.kind === 'ready' && <img src={state.qr} alt="QR code pour envoyer la photo depuis ton téléphone" title={state.url} className="h-[120px] w-[120px]" />}
      {state.kind === 'received' && <p className="text-[14px] font-semibold text-emerald-700">Photo reçue de ton téléphone ✓</p>}
      {state.kind === 'expired' && <p className="text-[13px] text-slate-600">Le QR code a expiré.</p>}
      {state.kind === 'error' && <p className="text-[13px] text-red-700">Le QR code n’a pas pu être préparé.</p>}
      {state.kind === 'ready' && <p className="mt-3 text-[13px] leading-snug text-slate-700">Scanne pour prendre la photo avec ton téléphone</p>}
      {state.kind === 'ready' && openedLocally() && (
        <p className="mt-1 text-[11px] leading-snug text-slate-400">
          Ouvre MonProfIA avec l’adresse réseau de l’ordinateur : le téléphone ne peut pas ouvrir « localhost ».
        </p>
      )}
      {state.kind !== 'ready' && state.kind !== 'loading' && again}
    </div>
  )
}
