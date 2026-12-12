import { MathMarkdown } from './MathMarkdown'
import { HelpIcon } from './icons'

/**
 * Splits a tutor message into its blocks (paragraphs, lists, display formulas), keeping a $$…$$ formula whole even
 * when it spans blank lines.
 */
export function splitBlocks(content: string): string[] {
  const blocks: string[] = []
  let pending = ''
  for (const part of content.split(/\n\s*\n/)) {
    pending = pending ? `${pending}\n\n${part}` : part
    // An odd number of $$ means a display formula is still open.
    if ((pending.match(/\$\$/g)?.length ?? 0) % 2 === 0) {
      if (pending.trim()) blocks.push(pending.trim())
      pending = ''
    }
  }
  if (pending.trim()) blocks.push(pending.trim())
  return blocks
}

/** The words of a block to quote back to the tutor, shortened. */
export function excerpt(block: string, max = 280) {
  const text = block.replace(/\s+/g, ' ').trim()
  return text.length <= max ? text : `${text.slice(0, max)}…`
}

export const notUnderstoodMessage = (block: string) =>
  `Je n'ai pas compris ce passage : « ${excerpt(block)} ». Tu peux me l'expliquer autrement ?`

/**
 * A finished tutor message, block by block, each with a discreet « Je n'ai pas compris » button (always visible on
 * touch screens, on hover elsewhere) that asks the tutor to explain that block again, differently.
 */
export function ExplainableBlocks({ content, onNotUnderstood }: { content: string; onNotUnderstood?: (block: string) => void }) {
  const blocks = splitBlocks(content)
  if (!onNotUnderstood || blocks.length === 0) return <MathMarkdown content={content} />
  return (
    <div className="space-y-1">
      {blocks.map((block, i) => (
        <div key={i} className="group relative -mx-2 rounded-lg px-2 hover:bg-amber-50/60 focus-within:bg-amber-50/60">
          <MathMarkdown content={block} />
          <div className="flex justify-end">
            <button
              type="button"
              onClick={() => onNotUnderstood(block)}
              className="not-understood mb-1 rounded-full border border-amber-200 bg-white px-2.5 py-0.5 text-xs font-medium text-amber-800 hover:bg-amber-100 focus:opacity-100"
              title="Demander au prof de réexpliquer ce passage"
            >
              <HelpIcon size={13} className="mr-1 inline align-[-2px]" />
              Je n'ai pas compris
            </button>
          </div>
        </div>
      ))}
    </div>
  )
}
