import client from './client'

/** A notion on the way from a gap to what it blocks. */
export interface GapNotion {
  notionId: string
  title: string
  /** « 3ème » */
  level: string
  subject: string
  /** 0 to 1; null when never worked on. */
  mastery: number | null
}

/** An older notion he does not master, and what it blocks in his class. */
export interface KnowledgeGap {
  root: GapNotion
  /** From the gap to the first notion it blocks, both included. */
  path: GapNotion[]
  blocks: GapNotion[]
  /** The gap dates from an earlier class. */
  earlierClass: boolean
}

/** His gaps, the most blocking first; with a notion, the one behind it (none: an empty list). */
export async function getKnowledgeGaps(notionId?: string): Promise<KnowledgeGap[]> {
  return (await client.get<KnowledgeGap[]>('/knowledge-graph/gaps', { params: { notionId } })).data
}
