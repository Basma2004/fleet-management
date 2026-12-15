/* Toast when a new alert arrives from the backend while the dashboard is open, e.g.
   "New AI alert from Isolation Forest · RBN 6602 · Possible fuel loss". Live API only; the first load
   and data-source switches are not announced. */
import { useEffect, useRef, useState } from 'react'
import { Link } from 'react-router-dom'
import { useFleet } from '../../api/DataProvider'
import { alerts, vehicleById } from '../../data/mock'
import type { Alert } from '../../data/types'
import { cn } from '../../lib/cn'
import { alertTitle } from '../alertMeta'
import { ModelTag, isMl } from '../Provenance'
import { IconX } from '../ui/icons'

interface Toast { id: number; a: Alert; plate: string }

export function AlertToasts() {
  const { live, version } = useFleet()
  const seen = useRef<Set<number> | null>(null)
  const [toasts, setToasts] = useState<Toast[]>([])

  useEffect(() => {
    if (!live) { seen.current = null; return } // demo data / offline: reset, next live load is a baseline
    const ids = new Set(alerts.map(a => a.alertId))
    if (!seen.current) { seen.current = ids; return } // first live load: just remember what exists
    const fresh = alerts.filter(a => !seen.current!.has(a.alertId))
    seen.current = ids
    if (!fresh.length) return
    // AI-model alerts first, newest first, at most 3 on screen
    const next = [...fresh].sort((a, b) => Number(isMl(b)) - Number(isMl(a)) || b.detectedAt.localeCompare(a.detectedAt))
      .map(a => ({ id: a.alertId, a, plate: vehicleById(a.vehicleId).plate }))
    setToasts(ts => [...next, ...ts].slice(0, 3))
    for (const t of next) setTimeout(() => setToasts(ts => ts.filter(x => x.id !== t.id)), 9000)
  }, [live, version])

  if (!toasts.length) return null
  return (
    <div className="pointer-events-none fixed bottom-4 end-4 z-[1000] flex w-[360px] flex-col gap-2" aria-live="polite">
      {toasts.map(({ id, a, plate }) => (
        <div key={id} className={cn('pointer-events-auto rounded-2xl border bg-card p-3.5 shadow-lg',
          isMl(a) ? 'border-mint/60' : 'border-line')}>
          <div className="flex items-start gap-2">
            <div className="min-w-0 flex-1">
              <p className="text-[13px] font-semibold">
                {isMl(a) ? 'New AI alert from Isolation Forest' : 'New alert from the rule engine'}
              </p>
              <p className="mt-0.5 truncate text-[12px] text-ink-2">
                <span className="font-mono font-semibold text-ink">{plate}</span> · {alertTitle(a)} · #{a.alertId}
              </p>
              <div className="mt-2 flex items-center justify-between gap-2">
                <ModelTag a={a} compact />
                <Link to="/alerts" onClick={() => setToasts(ts => ts.filter(x => x.id !== id))}
                  className="rounded-full bg-ink px-3 py-1 text-[11.5px] font-medium text-white hover:bg-ink/90">Review</Link>
              </div>
            </div>
            <button type="button" aria-label="Dismiss" onClick={() => setToasts(ts => ts.filter(x => x.id !== id))}
              className="grid size-6 place-items-center rounded-full text-ink-3 hover:bg-canvas hover:text-ink">
              <IconX className="size-3.5" />
            </button>
          </div>
        </div>
      ))}
    </div>
  )
}
