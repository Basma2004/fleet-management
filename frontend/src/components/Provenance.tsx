/* "Where does this come from?" labels, used to prove the wiring during the demo.
   - ModelTag: which detector raised an alert: the AI model (Isolation Forest, iforest_v1) or the rule engine (rule-v1).
   - SourceTag: which backend service a widget's data comes from (only shown on live API data).
   Both are subtle mono eyebrows; the System status panel's "Show data sources" switch makes them stand out. */
import { createContext, useContext, useState, type ReactNode } from 'react'
import { useFleet } from '../api/DataProvider'
import type { Alert } from '../data/types'
import { cn } from '../lib/cn'

/* ---------- AI vs rules ---------- */
export const isMl = (a: Pick<Alert, 'modelVersion'>) => a.modelVersion === 'iforest_v1'

function Sparkle({ className }: { className?: string }) {
  return (
    <svg viewBox="0 0 16 16" fill="currentColor" aria-hidden className={className}>
      <path d="M8 1.5 9.3 5.4 13.2 6.7 9.3 8 8 11.9 6.7 8 2.8 6.7 6.7 5.4Z" />
      <path d="M12.6 10.4l.55 1.6 1.6.55-1.6.55-.55 1.6-.55-1.6-1.6-.55 1.6-.55Z" opacity=".75" />
    </svg>
  )
}

/** "AI model · Isolation Forest (iforest_v1) · score 0.74" or "Rule engine (rule-v1)". */
export function ModelTag({ a, compact, className }: { a: Pick<Alert, 'modelVersion' | 'anomalyScore'>; compact?: boolean; className?: string }) {
  const ml = isMl(a)
  return (
    <span title={ml ? 'Raised by the machine-learning model (Isolation Forest) running in the ML sidecar' : 'Raised by the fixed rule engine in the Fuel service'}
      className={cn('inline-flex items-center gap-1 whitespace-nowrap rounded-md px-1.5 py-0.5 font-mono text-[10px] font-semibold',
        ml ? 'bg-mint-soft text-[#0F766E]' : 'bg-canvas text-ink-2', className)}>
      {ml && <Sparkle className="size-3 text-mint" />}
      {ml ? (compact ? 'AI · iforest' : 'AI model · Isolation Forest (iforest_v1)') : compact ? 'Rules · rule-v1' : 'Rule engine (rule-v1)'}
      {!compact && <span className="font-normal opacity-70">· score {a.anomalyScore.toFixed(2)}</span>}
    </span>
  )
}

/** Where the "expected" consumption comes from for this alert. */
export const expectedSource = (a: Pick<Alert, 'modelVersion'>) =>
  isMl(a) ? 'Gradient Boosting model' : 'rule formula (speed, load, idling)'

type WhyInput = Pick<Alert, 'note' | 'type' | 'status' | 'parkedDropL' | 'observedLp100' | 'expectedLp100' | 'harshEvents'>

/** The review note, once an alert was confirmed/dismissed: the backend stores it in the same `note` field,
    replacing the detector's original note. */
export const reviewNote = (a: WhyInput) => (a.status === 'confirmed' || a.status === 'dismissed') && a.note ? a.note : null

/** One-line reason: the detector's own note while the alert is open; rebuilt from the values after review. */
export function whyFlagged(a: WhyInput) {
  if (!reviewNote(a) && a.note) return a.note.replace(/\s*—\s*/g, ': ').split(/(?<=\.)\s/)[0]
  if (a.type === 'possible_fuel_loss') return `Fuel dropped ${a.parkedDropL.toFixed(1)} L while parked with the engine off.`
  if (a.type === 'driving_behavior') return `${a.harshEvents ?? 'Several'} harsh driving events on one trip.`
  if (a.type === 'sensor_check') return `Reported consumption ${a.observedLp100.toFixed(1)} is far from the expected ${a.expectedLp100.toFixed(1)} L/100 km: check the fuel sensor.`
  return `Consumption ${a.observedLp100.toFixed(1)} vs expected ${a.expectedLp100.toFixed(1)} L/100 km.`
}

/* ---------- data sources ---------- */
const SERVICES = {
  vehicle: { name: 'Vehicle service', port: 5101 },
  driver: { name: 'Driver service', port: 5102 },
  gps: { name: 'GPS service', port: 5103 },
  trip: { name: 'Trip service', port: 5104 },
  fuel: { name: 'Fuel & AI service', port: 5105 },
} as const
export type ServiceKey = keyof typeof SERVICES

const HighlightCtx = createContext<{ on: boolean; set: (v: boolean) => void }>({ on: false, set: () => {} })
export function SourceHighlightProvider({ children }: { children: ReactNode }) {
  const [on, set] = useState(false)
  return <HighlightCtx.Provider value={{ on, set }}>{children}</HighlightCtx.Provider>
}
export const useSourceHighlight = () => useContext(HighlightCtx)

/** "API · Vehicle service :5101"; tooltip with the exact request and time. Hidden on demo data. */
export function SourceTag({ svc, path, also, className }: { svc: ServiceKey; path: string; also?: ServiceKey[]; className?: string }) {
  const { live, lastSync } = useFleet()
  const { on } = useSourceHighlight()
  if (!live) return null
  const s = SERVICES[svc]
  const extra = (also ?? []).map(k => `${SERVICES[k].name.split(' ')[0]} :${SERVICES[k].port}`)
  const time = lastSync?.toLocaleTimeString('en-GB') ?? '—'
  return (
    <span data-source={svc} title={`Fetched from GET ${path} (${s.name}, port ${s.port}) through the dev proxy /svc/${svc} at ${time}`}
      className={cn('inline-flex items-center gap-1 whitespace-nowrap rounded font-mono text-[9.5px] uppercase tracking-wider transition-colors',
        on ? 'bg-ink px-1.5 py-0.5 text-white ring-2 ring-mint' : 'text-ink-3', className)}>
      <span className={cn('size-1.5 rounded-full', on ? 'bg-mint' : 'bg-ok')} />
      API · {s.name} :{s.port}{extra.length ? ` + ${extra.join(' + ')}` : ''}
    </span>
  )
}
