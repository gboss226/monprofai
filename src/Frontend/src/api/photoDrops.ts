import client, { API_BASE_URL } from './client'

export interface PhotoDrop {
  token: string
  expiresAt: string
}

/** Opens a drop: its link goes in the QR code the phone scans. */
export async function openPhotoDrop(): Promise<PhotoDrop> {
  return (await client.post<PhotoDrop>('/photo-drops')).data
}

/** The photo once the phone has sent it (only once), null while waiting, 'gone' when the drop expired. */
export async function takePhotoDrop(token: string): Promise<Blob | null | 'gone'> {
  try {
    const response = await client.get<Blob>(`/photo-drops/${token}`, { responseType: 'blob', validateStatus: (s) => s === 200 || s === 204 })
    return response.status === 204 ? null : response.data
  } catch {
    return 'gone'
  }
}

const isLocal = (host: string) => host === 'localhost' || host === '127.0.0.1' || host === '[::1]'

/**
 * The API seen from the phone: when the app points at « localhost » but the phone opened it by the computer's network
 * address, « localhost » would be the phone itself; the dev server's /api proxy is used instead.
 */
export function phoneApiBase(): string {
  try {
    const api = new URL(API_BASE_URL, window.location.origin)
    if (isLocal(api.hostname) && !isLocal(window.location.hostname)) return `${window.location.origin}/api`
  } catch {
    // Keep the configured one.
  }
  return API_BASE_URL
}

/** True when the computer opened the app at « localhost »: a phone cannot open that address. */
export const openedLocally = () => isLocal(window.location.hostname)

/** From the phone, without logging in: sends the photo to the drop. Throws an Error with the message to show. */
export async function sendPhotoDrop(token: string, photo: Blob): Promise<void> {
  const form = new FormData()
  form.append('file', photo, 'photo.jpg')
  let response: Response
  try {
    response = await fetch(`${phoneApiBase()}/photo-drops/${encodeURIComponent(token)}/photo`, { method: 'POST', body: form })
  } catch {
    throw new Error('Pas de connexion avec MonProfIA. Vérifie le Wi-Fi et réessaie.')
  }
  if (response.ok) return
  const data = (await response.json().catch(() => null)) as { message?: string } | null
  throw new Error(data?.message ?? (response.status === 429 ? 'Trop d’envois : attends une minute.' : 'La photo n’a pas pu être envoyée.'))
}
