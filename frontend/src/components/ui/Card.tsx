import type { ReactNode } from 'react'
import { cn } from '../../lib/cn'

export function Card({ className, children }: { className?: string; children: ReactNode }) {
  return <section className={cn('rounded-[var(--radius-card)] border border-line/70 bg-card p-5', className)}>{children}</section>
}

/** Section title: mono eyebrow + title, optional right slot. No "…" menus. */
export function CardHeader({ eyebrow, title, action }: { eyebrow?: string; title: string; action?: ReactNode }) {
  return (
    <header className="mb-4 flex items-end justify-between gap-3">
      <div>
        {eyebrow && <p className="eyebrow mb-1">{eyebrow}</p>}
        <h2 className="text-[16px] font-semibold tracking-tight">{title}</h2>
      </div>
      {action}
    </header>
  )
}

export function IconButton({ label, children, dot, className }: { label: string; children: ReactNode; dot?: boolean; className?: string }) {
  return (
    <button aria-label={label} title={label} className={cn('relative grid size-10 place-items-center rounded-full bg-card text-ink hover:bg-white/70', className)}>
      {children}
      {dot && <span className="absolute right-2.5 top-2.5 size-2 rounded-full bg-danger ring-2 ring-card" />}
    </button>
  )
}
