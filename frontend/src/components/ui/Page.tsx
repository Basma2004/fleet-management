import type { ReactNode } from 'react'
import { cn } from '../../lib/cn'
import { useI18n } from '../../lib/i18n'
import { IconDown, IconSearch, IconUp } from './icons'
import { Card } from './Card'

export function PageTitle({ eyebrow, title, sub, actions }: { eyebrow: string; title: ReactNode; sub?: ReactNode; actions?: ReactNode }) {
  const { t } = useI18n()
  return (
    <div className="mb-5 flex flex-wrap items-end justify-between gap-4">
      <div className="min-w-0">
        <p className="eyebrow">{t(eyebrow)}</p>
        <h1 className="mt-2 text-[30px] font-semibold leading-[1.15] tracking-[-0.02em]">{typeof title === 'string' ? t(title) : title}</h1>
        {sub && <p className="mt-1.5 max-w-[720px] text-[14px] text-ink-2">{sub}</p>}
      </div>
      {actions && <div className="flex flex-wrap items-center gap-2">{actions}</div>}
    </div>
  )
}

export function Segmented<T extends string>({ value, onChange, options, className }: {
  value: T; onChange: (v: T) => void; options: { value: T; label: ReactNode }[]; className?: string
}) {
  return (
    <div className={cn('flex w-fit flex-wrap items-center gap-0.5 rounded-full bg-card p-1', className)}>
      {options.map(o => (
        <button key={o.value} onClick={() => onChange(o.value)}
          className={cn('flex items-center gap-1.5 rounded-full px-3.5 py-1.5 text-[12.5px] font-medium',
            value === o.value ? 'bg-ink text-white' : 'text-ink-2 hover:text-ink')}>
          {o.label}
        </button>
      ))}
    </div>
  )
}

export function SearchBox({ value, onChange, placeholder, className }: { value: string; onChange: (v: string) => void; placeholder: string; className?: string }) {
  return (
    <label className={cn('flex h-10 items-center gap-2 rounded-full bg-card px-4 text-ink-2', className)}>
      <IconSearch className="size-4 shrink-0" />
      <input value={value} onChange={e => onChange(e.target.value)} placeholder={placeholder}
        className="w-full min-w-[160px] bg-transparent text-[13px] text-ink outline-none placeholder:text-ink-3" />
    </label>
  )
}

export const btnPrimary = 'flex h-10 items-center gap-2 rounded-full bg-ink px-4 text-[13px] font-medium text-white hover:bg-ink/90'
export const btnGhost = 'flex h-10 items-center gap-2 rounded-full bg-card px-4 text-[13px] font-medium hover:bg-white/70'

/* ---------- KPI strip ---------- */
export function MicroBars({ data, accent }: { data: number[]; accent?: boolean }) {
  const max = Math.max(...data, 1)
  return (
    <div className="flex h-8 items-end gap-[3px]" aria-hidden>
      {data.map((v, i) => (
        <span key={i} className={cn('w-[5px] rounded-t-[2px]', i === data.length - 1 ? (accent ? 'bg-mint' : 'bg-ink') : 'bg-chart-2')}
          style={{ height: `${Math.max(12, (v / max) * 100)}%` }} />
      ))}
    </div>
  )
}

export interface KpiProps { label: string; value: string; unit?: string; delta?: string; good?: boolean; note?: string; trend?: number[] }
export function Kpi({ label, value, unit, delta, good, note, trend }: KpiProps) {
  const Arrow = delta?.startsWith('+') ? IconUp : IconDown
  return (
    <div className="flex items-end justify-between gap-4 px-5 py-4.5">
      <div>
        <p className="eyebrow">{label}</p>
        <p className="num mt-2 flex items-baseline gap-1">
          <span className="text-[30px] font-semibold leading-none tracking-[-0.03em] text-ink">{value}</span>
          {unit && <span className="font-mono text-[12px] text-ink-2">{unit}</span>}
        </p>
        {(delta || note) && (
          <p className="mt-2 flex items-center gap-1.5 text-[12px]">
            {delta && (
              <span className={cn('num inline-flex items-center gap-0.5 rounded px-1.5 py-0.5 font-mono text-[11px] font-semibold',
                good ? 'bg-mint-soft text-mint-ink' : 'bg-danger-soft text-[#A62224]')}>
                <Arrow className="size-3" />{delta}
              </span>
            )}
            {note && <span className="text-ink-2">{note}</span>}
          </p>
        )}
      </div>
      {trend && <MicroBars data={trend} accent={good} />}
    </div>
  )
}

export function KpiStrip({ items }: { items: KpiProps[] }) {
  return (
    <Card className={cn('grid grid-cols-1 divide-y divide-line p-0 sm:grid-cols-2 xl:divide-x xl:divide-y-0',
      items.length === 3 ? 'xl:grid-cols-3' : 'xl:grid-cols-4')}>
      {items.map(k => <Kpi key={k.label} {...k} />)}
    </Card>
  )
}

/* ---------- tables ---------- */
export const th = 'px-3 py-2.5 text-left font-mono text-[10px] font-medium uppercase tracking-wider text-ink-2 whitespace-nowrap'
export const td = 'px-3 py-3 align-middle'
export const tr = 'border-b border-line last:border-0 hover:bg-canvas/60'

export function Empty({ children }: { children: ReactNode }) {
  return <p className="py-10 text-center text-[13px] text-ink-2">{children}</p>
}

export function Meter({ value, max = 100, tone }: { value: number; max?: number; tone?: 'ok' | 'warn' | 'danger' | 'ink' }) {
  const t = tone ?? (value / max >= 0.85 ? 'danger' : value / max >= 0.65 ? 'warn' : 'ink')
  const col = { ok: 'bg-mint', warn: 'bg-warn', danger: 'bg-danger', ink: 'bg-ink' }[t]
  return (
    <span className="block h-1.5 w-full rounded-full bg-canvas">
      <span className={cn('block h-full rounded-full', col)} style={{ width: `${Math.min(100, (value / max) * 100)}%` }} />
    </span>
  )
}

export function SampleBadge() {
  return <span className="rounded bg-canvas px-1.5 py-0.5 font-mono text-[10px] font-medium text-ink-2">Sample</span>
}
