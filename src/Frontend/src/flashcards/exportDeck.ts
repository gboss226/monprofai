import { Flashcard } from '../api/flashcards'

/** A file name without accents or spaces. */
export function fileName(title: string, extension: string) {
  const slug = title
    .normalize('NFD')
    .replace(/[̀-ͯ]/g, '')
    .replace(/[^a-zA-Z0-9]+/g, '-')
    .replace(/^-|-$/g, '')
    .toLowerCase()
  return `flashcards-${slug || 'monprofai'}.${extension}`
}

function download(blob: Blob, name: string) {
  const url = URL.createObjectURL(blob)
  const a = document.createElement('a')
  a.href = url
  a.download = name
  document.body.appendChild(a)
  a.click()
  a.remove()
  setTimeout(() => URL.revokeObjectURL(url), 1000)
}

/** Our Markdown + $...$ to Anki's HTML + MathJax (\(...\) and \[...\]). */
export function toAnkiHtml(text: string) {
  return text
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/\$\$([\s\S]+?)\$\$/g, (_, f) => `\\[${f}\\]`)
    .replace(/\$([^$\n]+?)\$/g, (_, f) => `\\(${f}\\)`)
    .replace(/\*\*(.+?)\*\*/g, '<b>$1</b>')
    .replace(/\t/g, ' ')
    .replace(/\r?\n/g, '<br>')
}

/**
 * A text file that Anki imports directly (Fichier → Importer): one note per line, front, back and tags separated by
 * tabs, formulas rendered by Anki's MathJax.
 */
export function exportAnki(cards: Flashcard[], title: string) {
  const tag = (s: string) => s.normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/[^a-zA-Z0-9]+/g, '_')
  const lines = [
    '#separator:tab',
    '#html:true',
    '#notetype:Basic',
    `#deck:MonProfIA::${title.replace(/[\t\n]/g, ' ')}`,
    '#tags column:3',
    ...cards.map((c) => [toAnkiHtml(c.front), toAnkiHtml(c.back), `MonProfIA ${tag(c.notionTitle)} ${c.kind}`].join('\t')),
  ]
  download(new Blob([lines.join('\n') + '\n'], { type: 'text/plain;charset=utf-8' }), fileName(title, 'txt'))
}

/** Card size in the PDF, in millimetres, and the grid of an A4 page. */
const CARD_W = 90
const CARD_H = 60
const COLS = 2
const ROWS = 4
const GAP_X = 10
const GAP_Y = 8

/**
 * Builds a printable A4 PDF: a page of fronts, then the matching page of backs, mirrored so that printing on both
 * sides (long edge) puts each answer behind its question. Each face is captured from the page as an image, so
 * formulas look exactly as on screen.
 *
 * @param faces For each card, its rendered front and back elements.
 */
export async function exportPdf(faces: { front: HTMLElement; back: HTMLElement }[], title: string) {
  const [{ jsPDF }, { toJpeg }] = await Promise.all([import('jspdf'), import('html-to-image')])
  const pdf = new jsPDF({ unit: 'mm', format: 'a4', orientation: 'portrait', compress: true })
  const pageW = 210
  const pageH = 297
  const left = (pageW - (COLS * CARD_W + (COLS - 1) * GAP_X)) / 2
  const top = (pageH - (ROWS * CARD_H + (ROWS - 1) * GAP_Y)) / 2
  const perPage = COLS * ROWS
  // JPEG at about 400 dpi: sharp formulas once printed, a few megabytes for a whole deck.
  const capture = (el: HTMLElement) =>
    toJpeg(el, { canvasWidth: 1440, canvasHeight: 960, pixelRatio: 1, quality: 0.9, cacheBust: true, backgroundColor: '#ffffff' })

  let firstPage = true
  for (let start = 0; start < faces.length; start += perPage) {
    const chunk = faces.slice(start, start + perPage)
    for (const side of ['front', 'back'] as const) {
      if (!firstPage) pdf.addPage()
      firstPage = false
      pdf.setFontSize(8)
      pdf.setTextColor(150)
      pdf.text(`${title} - ${side === 'front' ? 'questions' : 'réponses (imprimer en recto verso)'}`, left, top - 5)
      for (let i = 0; i < chunk.length; i++) {
        const row = Math.floor(i / COLS)
        const col = side === 'front' ? i % COLS : COLS - 1 - (i % COLS)
        const x = left + col * (CARD_W + GAP_X)
        const y = top + row * (CARD_H + GAP_Y)
        const image = await capture(chunk[i][side])
        pdf.addImage(image, 'JPEG', x, y, CARD_W, CARD_H, undefined, 'FAST')
        // Light cut marks around the card.
        pdf.setDrawColor(210)
        pdf.setLineDashPattern([1, 1.5], 0)
        pdf.rect(x - 1, y - 1, CARD_W + 2, CARD_H + 2)
      }
    }
  }
  pdf.save(fileName(title, 'pdf'))
}
