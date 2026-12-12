const fr = 'fr-FR'

/** « jeudi 11 décembre » from AAAA-MM-JJ. */
export const longDay = (date: string) =>
  new Date(`${date}T12:00:00`).toLocaleDateString(fr, { weekday: 'long', day: 'numeric', month: 'long' })

/** « lun. », « mar. »… */
export const shortDay = (date: string) => new Date(`${date}T12:00:00`).toLocaleDateString(fr, { weekday: 'short' })

/** « aujourd'hui à 14:05 », « hier à 02:14 », « lundi à 18:30 », « 2 déc. ». */
export function when(iso: string, now = new Date()): string {
  const at = new Date(iso)
  const time = at.toLocaleTimeString(fr, { hour: '2-digit', minute: '2-digit' })
  const day = (d: Date) => new Date(d.getFullYear(), d.getMonth(), d.getDate()).getTime()
  const days = Math.round((day(now) - day(at)) / 86_400_000)
  if (days === 0) return `aujourd’hui à ${time}`
  if (days === 1) return `hier à ${time}`
  if (days > 1 && days < 7) return `${at.toLocaleDateString(fr, { weekday: 'long' })} à ${time}`
  return at.toLocaleDateString(fr, { day: 'numeric', month: 'short' })
}
