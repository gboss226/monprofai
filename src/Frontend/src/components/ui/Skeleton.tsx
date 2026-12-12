/** A grey block that pulses while the page loads, in place of « Chargement… ». */
export function Skeleton({ className = 'h-14' }: { className?: string }) {
  return <div className={`animate-pulse rounded-xl bg-slate-100 ${className}`} aria-hidden />
}

/** A few skeleton blocks, announced once to screen readers. */
export function SkeletonList({ count = 3, className = 'h-14', gap = 'space-y-3' }: { count?: number; className?: string; gap?: string }) {
  return (
    <div className={gap} role="status" aria-label="Chargement">
      {Array.from({ length: count }, (_, i) => (
        <Skeleton key={i} className={className} />
      ))}
    </div>
  )
}

/** While a page's code loads: the shape of a page (title, then cards), on white like the frame. */
export function PageSkeleton() {
  return (
    <div className="mx-auto max-w-6xl space-y-4 px-4 py-8 sm:px-8 lg:pl-72" role="status" aria-label="Chargement">
      <Skeleton className="h-9 w-64" />
      <Skeleton className="h-5 w-80 max-w-full" />
      <div className="grid gap-4 pt-4 sm:grid-cols-2">
        <Skeleton className="h-36 rounded-2xl" />
        <Skeleton className="h-36 rounded-2xl" />
      </div>
      <Skeleton className="h-48 rounded-2xl" />
    </div>
  )
}
