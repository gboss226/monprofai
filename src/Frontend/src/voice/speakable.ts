/**
 * Turns the tutor's Markdown and LaTeX into text a voice can read, in French:
 * "$\frac{a}{b}$" → "a sur b", "x^2" → "x au carré", "\sqrt{2}" → "racine de 2", "**gras**" → "gras".
 * Good enough for school maths; anything unknown is read as plain text without its backslashes.
 */
const SYMBOLS: [RegExp, string][] = [
  [/\\(?:left|right|displaystyle|,|;|!|quad|qquad)/g, ' '],
  [/\\times|\\cdot/g, ' fois '],
  [/\\div/g, ' divisé par '],
  [/\\pm/g, ' plus ou moins '],
  [/\\leq?|≤/g, ' inférieur ou égal à '],
  [/\\geq?|≥/g, ' supérieur ou égal à '],
  [/\\neq|≠/g, ' différent de '],
  [/\\approx|≈/g, ' environ '],
  [/\\in\b/g, ' appartient à '],
  [/\\infty|∞/g, ' l’infini '],
  [/\\to\b|\\rightarrow|→/g, ' tend vers '],
  [/\\Rightarrow|⇒/g, ' donc '],
  [/\\pi\b|π/g, ' pi '],
  [/\\theta\b|θ/g, ' thêta '],
  [/\\alpha\b|α/g, ' alpha '],
  [/\\beta\b|β/g, ' bêta '],
  [/\\Delta\b|Δ/g, ' delta '],
  [/\\(?:cos)\b/g, ' cosinus '],
  [/\\(?:sin)\b/g, ' sinus '],
  [/\\(?:tan)\b/g, ' tangente '],
  [/\\ln\b/g, ' logarithme de '],
  [/\\(?:mathbb)\{R\}/g, ' R '],
  [/\\%|%/g, ' pour cent '],
  [/<=/g, ' inférieur ou égal à '],
  [/>=/g, ' supérieur ou égal à '],
  [/</g, ' inférieur à '],
  [/>/g, ' supérieur à '],
  [/=/g, ' égale '],
  [/\+/g, ' plus '],
  [/(\s|^)-(?=\s|\d|[a-z])/gi, '$1moins '],
  [/\*/g, ' fois '],
]

function latexToWords(tex: string): string {
  let s = tex
  // Nested structures first, innermost by repetition.
  for (let i = 0; i < 4; i++) {
    s = s
      .replace(/\\[dt]?frac\{([^{}]*)\}\{([^{}]*)\}/g, ' $1 sur $2 ')
      .replace(/\\sqrt\{([^{}]*)\}/g, ' racine de $1 ')
      .replace(/\\vec\{([^{}]*)\}|\\overrightarrow\{([^{}]*)\}/g, ' vecteur $1$2 ')
      .replace(/\\overline\{([^{}]*)\}/g, ' $1 barre ')
      .replace(/\|([^|]+)\|/g, ' module de $1 ')
      .replace(/\\text\{([^{}]*)\}|\\mathrm\{([^{}]*)\}/g, ' $1$2 ')
  }
  s = s
    .replace(/\^\{?2\}?/g, ' au carré ')
    .replace(/\^\{?3\}?/g, ' au cube ')
    .replace(/\^\{([^{}]*)\}|\^(\S)/g, ' puissance $1$2 ')
    .replace(/_\{([^{}]*)\}|_(\S)/g, ' indice $1$2 ')
    .replace(/(\d),(\d)/g, '$1 virgule $2')
    .replace(/\{,\}/g, ' virgule ')
  for (const [pattern, words] of SYMBOLS) s = s.replace(pattern, words)
  return s.replace(/\\[a-zA-Z]+/g, ' ').replace(/[{}\\]/g, ' ')
}

export function toSpeech(markdown: string): string {
  return markdown
    .replace(/\$\$([\s\S]*?)\$\$/g, (_, tex) => `. ${latexToWords(tex)}. `)
    .replace(/\$([^$]+)\$/g, (_, tex) => ` ${latexToWords(tex)} `)
    .replace(/\\\[([\s\S]*?)\\\]/g, (_, tex) => `. ${latexToWords(tex)}. `)
    .replace(/\\\(([\s\S]*?)\\\)/g, (_, tex) => ` ${latexToWords(tex)} `)
    .replace(/```[\s\S]*?```/g, ' ')
    .replace(/\[([^\]]+)\]\([^)]*\)/g, '$1') // links: keep the label
    .replace(/^#+\s*/gm, '')
    .replace(/^\s*[-*]\s+/gm, '')
    .replace(/^\s*\d+\.\s+/gm, '')
    .replace(/[*_`>]/g, '')
    .replace(/\s+([.,;:!?])/g, '$1')
    .replace(/\s+/g, ' ')
    .trim()
}

/**
 * Splits streamed text into complete sentences to speak as soon as each one ends, keeping the rest for later.
 * A formula between dollars is never cut in the middle.
 */
export function takeSentences(buffer: string): { sentences: string[]; rest: string } {
  const sentences: string[] = []
  let start = 0
  let inMath = false
  for (let i = 0; i < buffer.length; i++) {
    const c = buffer[i]
    if (c === '$') inMath = !inMath
    if (inMath) continue
    const end = c === '\n' || ((c === '.' || c === '!' || c === '?' || c === ':') && /\s/.test(buffer[i + 1] ?? ''))
    if (end) {
      const sentence = buffer.slice(start, i + 1).trim()
      if (sentence) sentences.push(sentence)
      start = i + 1
    }
  }
  return { sentences, rest: buffer.slice(start) }
}
