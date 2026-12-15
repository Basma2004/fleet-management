import type { VehicleStatus } from '../../data/types'
import { statusDot, statusLabel } from '../ui/Badges'
import { cn } from '../../lib/cn'

/** Tall segmented bar: one whole (fleet) split by live status. */
export function StatusBar({ counts, total }: { counts: Record<VehicleStatus, number>; total: number }) {
  const order: VehicleStatus[] = ['moving', 'idle', 'parked', 'offline']
  return (
    <div>
      <div className="flex h-7 gap-[2px]" role="img" aria-label={order.map(s => `${statusLabel(s)} ${counts[s]}`).join(', ')}>
        {order.map(s => {
          const share = counts[s] / total
          return (
            <div key={s} title={`${statusLabel(s)}: ${counts[s]} (${Math.round(share * 100)}%)`}
              className={cn('num flex items-center rounded-[4px] px-2 font-mono text-[11px] font-semibold', statusDot(s), s === 'offline' || s === 'idle' ? 'text-white' : 'text-ink')}
              style={{ width: `${share * 100}%` }}>
              {share > 0.1 && `${Math.round(share * 100)}%`}
            </div>
          )
        })}
      </div>
      <ul className="mt-4 grid grid-cols-2 gap-x-4 gap-y-2.5">
        {order.map(s => (
          <li key={s} className="flex items-center gap-2 text-[13px]">
            <span className={cn('size-2.5 rounded-full', statusDot(s))} />
            <span className="text-ink-2">{statusLabel(s)}</span>
            <span className="ml-auto font-mono font-semibold">{counts[s]}</span>
          </li>
        ))}
      </ul>
    </div>
  )
}
