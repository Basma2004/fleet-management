/* "System status" pill + popover in the Topbar: proof that every part is connected.
   - Pill: which data is on screen (Live API · Demo data · API offline) and how many parts answer.
   - Popover: the chain Frontend → Vite dev proxy → each .NET service → AI model sidecar → database &
     brokers, each with UP/DOWN and response time, checked every 10 s (GET /health through the proxy,
     read-only); "last data received" (newest GPS fix, newest alert); the Live API / Demo data switch;
     and "Show data sources", which highlights every widget's source tag for the demo. */
import { useEffect, useRef, useState } from 'react'
import { useFleet } from '../../api/DataProvider'
import { alerts, vehicles } from '../../data/mock'
import { cn } from '../../lib/cn'
import { useI18n } from '../../lib/i18n'
import { useSourceHighlight } from '../Provenance'

const PARTS = [
  { key: 'vehicle', label: 'Vehicle service', port: 5101 },
  { key: 'driver', label: 'Driver service', port: 5102 },
  { key: 'gps', label: 'GPS tracking (MQTT)', port: 5103 },
  { key: 'trip', label: 'Trip service', port: 5104 },
  { key: 'fuel', label: 'Fuel & OBD (AI alerts)', port: 5105 },
  { key: 'ml', label: 'AI model (iforest_v1)', port: 8001 },
] as const
type Check = { state: 'up' | 'down' | 'checking'; ms?: number }

async function ping(key: string): Promise<Check> {
  const t0 = performance.now()
  try {
    const ctrl = new AbortController()
    const timer = setTimeout(() => ctrl.abort(), 4000)
    const res = await fetch(`/svc/${key}/health`, { signal: ctrl.signal, cache: 'no-store' })
    clearTimeout(timer)
    return { state: res.ok ? 'up' : 'down', ms: Math.round(performance.now() - t0) }
  } catch {
    return { state: 'down' }
  }
}

const ago = (iso?: string) => {
  if (!iso) return '—'
  const s = Math.max(0, Math.round((Date.now() - new Date(iso).getTime()) / 1000))
  return s < 60 ? `${s} s ago` : s < 3600 ? `${Math.round(s / 60)} min ago` : `${Math.round(s / 3600)} h ago`
}

function Row({ label, port, check, indent }: { label: string; port?: string; check: Check; indent?: boolean }) {
  return (
    <li className={cn('flex items-center gap-2.5 text-[12.5px]', indent && 'ps-3')}>
      <span className={cn('size-2 shrink-0 rounded-full', check.state === 'up' ? 'bg-ok' : check.state === 'down' ? 'bg-danger' : 'animate-pulse bg-ink-3')} />
      <span className="min-w-0 flex-1 truncate">{label}</span>
      {port && <span className="font-mono text-[10.5px] text-ink-3">{port}</span>}
      <span className="w-12 text-end font-mono text-[10.5px] text-ink-2">{check.ms !== undefined && check.state === 'up' ? `${check.ms} ms` : ''}</span>
      <span className={cn('w-11 text-end font-mono text-[11px] font-semibold', check.state === 'up' ? 'text-[#15803D]' : check.state === 'down' ? 'text-[#B42318]' : 'text-ink-3')}>
        {check.state === 'up' ? 'UP' : check.state === 'down' ? 'DOWN' : '…'}
      </span>
    </li>
  )
}

export function SystemStatus() {
  const { source, live, offline, lastSync, error, setSource } = useFleet()
  const { t } = useI18n()
  const highlight = useSourceHighlight()
  const [open, setOpen] = useState(false)
  const [health, setHealth] = useState<Record<string, Check>>({})
  const [checkedAt, setCheckedAt] = useState<Date | null>(null)
  const ref = useRef<HTMLDivElement>(null)

  // poll while the popover is open, or always on live API (so the pill's x/6 count stays honest)
  useEffect(() => {
    if (!open && source !== 'api') return
    let alive = true
    const run = async () => {
      const results = await Promise.all(PARTS.map(p => ping(p.key)))
      if (!alive) return
      setHealth(Object.fromEntries(PARTS.map((p, i) => [p.key, results[i]])))
      setCheckedAt(new Date())
    }
    void run()
    const id = setInterval(run, 10000)
    return () => { alive = false; clearInterval(id) }
  }, [open, source])

  useEffect(() => {
    const onDown = (e: MouseEvent) => { if (ref.current && !ref.current.contains(e.target as Node)) setOpen(false) }
    document.addEventListener('mousedown', onDown)
    return () => document.removeEventListener('mousedown', onDown)
  }, [])

  const get = (k: string): Check => health[k] ?? { state: 'checking' }
  const upCount = PARTS.filter(p => get(p.key).state === 'up').length
  const anyUp = upCount > 0
  const proxy: Check = !checkedAt ? { state: 'checking' } : anyUp ? { state: 'up' } : { state: 'down' }
  // Postgres, RabbitMQ and Mosquitto have no port open to the browser: the services' /health covers them
  // (judged from two services, so stopping one service for the demo doesn't paint the infrastructure red)
  const infra: Check = !checkedAt ? { state: 'checking' } : ['vehicle', 'fuel'].some(k => get(k).state === 'up') ? { state: 'up' } : { state: 'down' }

  const state = source === 'mock' ? 'demo' : live && !offline ? 'live' : offline ? 'offline' : 'connecting'
  const label = { live: t('Live API'), demo: t('Demo data'), offline: t('Demo data (API offline)'), connecting: t('Connecting…') }[state]
  const dot = { live: 'bg-ok', demo: 'bg-parked', offline: 'bg-warn', connecting: 'bg-mint animate-pulse' }[state]

  const lastGps = live ? vehicles.map(v => v.obd.ts).filter(Boolean).sort().at(-1) : undefined
  const lastAlert = live ? alerts.map(a => a.detectedAt).sort().at(-1) : undefined

  return (
    <div ref={ref} className="relative">
      <button type="button" onClick={() => setOpen(o => !o)} aria-expanded={open} aria-haspopup="dialog" title={t('System status')}
        className={cn('flex h-10 items-center gap-2 whitespace-nowrap rounded-full border px-3.5 text-[12.5px] font-medium transition-colors',
          state === 'offline' ? 'border-warn/40 bg-warn-soft text-[#B45309]' : 'border-line/70 bg-card hover:border-ink-3')}>
        <span className={cn('size-2 rounded-full', dot)} />
        {label}
        {source === 'api' && checkedAt && (
          <span className={cn('font-mono text-[11px]', upCount === PARTS.length ? 'text-ink-2' : 'font-semibold text-[#B42318]')}>{upCount}/{PARTS.length}</span>
        )}
      </button>

      {open && (
        <div role="dialog" aria-label={t('System status')}
          className="absolute end-0 top-[calc(100%+8px)] z-[1100] w-[340px] rounded-2xl border border-line/80 bg-card p-4 shadow-lg">
          <div className="flex items-baseline justify-between">
            <p className="eyebrow">{t('System status')}</p>
            <span className="font-mono text-[10.5px] text-ink-3">{checkedAt ? `${t('checked')} ${checkedAt.toLocaleTimeString('en-GB')}` : ''}</span>
          </div>
          <ul className="mt-3 space-y-1.5">
            <Row label={t('Frontend (React dashboard)')} port=":5173" check={{ state: 'up' }} />
            <Row label={t('Vite dev proxy → backend')} port="/svc/*" check={proxy} />
            {PARTS.map(p => <Row key={p.key} label={t(p.label)} port={`:${p.port}`} check={get(p.key)} indent />)}
            <Row label={t('PostgreSQL · RabbitMQ · MQTT')} port={t('via /health')} check={infra} indent />
          </ul>

          <div className="mt-3 space-y-0.5 rounded-xl bg-canvas px-3 py-2 font-mono text-[10.5px] text-ink-2">
            <p>{t('Last GPS fix')}: <span className="text-ink">{ago(lastGps)}</span></p>
            <p>{t('Last AI alert')}: <span className="text-ink">{ago(lastAlert)}</span></p>
            <p>
              {source === 'api'
                ? live ? `${t('Data refresh')}: ${lastSync?.toLocaleTimeString('en-GB') ?? '—'} (${t('every 5 s')})` : error ? `${t('Backend not reachable')}: ${error}` : t('Connecting…')
                : t('Showing demo data.')}
            </p>
          </div>

          <label className="mt-3 flex cursor-pointer items-center justify-between gap-2 text-[12.5px]">
            <span>{t('Show data sources')}</span>
            <input type="checkbox" checked={highlight.on} onChange={e => highlight.set(e.target.checked)} className="size-4 accent-[#141517]" />
          </label>

          <div className="mt-3 grid grid-cols-2 gap-1 rounded-full bg-canvas p-1">
            {(['api', 'mock'] as const).map(s => (
              <button key={s} type="button" onClick={() => setSource(s)}
                className={cn('rounded-full py-1.5 text-[12px] font-medium', source === s ? 'bg-ink text-white' : 'text-ink-2 hover:text-ink')}>
                {s === 'api' ? t('Live API') : t('Demo data')}
              </button>
            ))}
          </div>
        </div>
      )}
    </div>
  )
}
