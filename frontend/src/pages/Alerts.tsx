import { useState } from 'react'
import { useFleet } from '../api/DataProvider'
import { ModelTag, SourceTag, expectedSource, isMl, reviewNote, whyFlagged } from '../components/Provenance'
import { Link } from 'react-router-dom'
import { alertIcon, alertTitle, isOpen, typeLabel } from '../components/alertMeta'
import { AlertStatusPill, SeverityTag } from '../components/ui/Badges'
import { Card } from '../components/ui/Card'
import { IconArrow, IconCheck, IconX, IconClock } from '../components/ui/icons'
import { KpiStrip, PageTitle, SearchBox, Segmented, btnGhost, td, th, tr } from '../components/ui/Page'
import { alerts as seed, driverById, minutesSince, vehicleById } from '../data/mock'
import type { Alert, AlertStatus, AlertType, Severity } from '../data/types'
import { clock, cn, dateShort, timeAgo } from '../lib/cn'

type StatusF = 'open' | AlertStatus | 'all'

/* Review workflow mirrors the backend: New → UnderReview → Confirmed | Dismissed.
   The UI calls start_review automatically before confirm/dismiss. */
export default function Alerts() {
  const fleet = useFleet()
  // Demo data: review actions are simulated locally. Live API: they go to the Fuel service.
  const [localEdits, setLocalEdits] = useState<Record<number, Partial<Alert>>>({})
  const [busy, setBusy] = useState(false)
  const [actionError, setActionError] = useState<string | null>(null)
  const items: Alert[] = seed.map(a => (fleet.live ? a : { ...a, ...localEdits[a.alertId] }))
  const [statusF, setStatusF] = useState<StatusF>('open')
  const [typeF, setTypeF] = useState<AlertType | 'all'>('all')
  const [sevF, setSevF] = useState<Severity | 'all'>('all')
  const [q, setQ] = useState('')
  const [sel, setSel] = useState<number | undefined>(seed[0]?.alertId)
  const [note, setNote] = useState('')

  const rows = items.filter(a =>
    (statusF === 'all' || (statusF === 'open' ? isOpen(a) : a.status === statusF)) &&
    (typeF === 'all' || a.type === typeF) &&
    (sevF === 'all' || a.severity === sevF) &&
    (!q || `${vehicleById(a.vehicleId).plate} ${driverById(a.driverId)?.name ?? ''} ${a.alertId}`.toLowerCase().includes(q.toLowerCase())),
  )

  const current = items.find(a => a.alertId === sel) ?? rows[0]
  const act = async (id: number, action: 'start_review' | 'confirm' | 'dismiss') => {
    const a = items.find(x => x.alertId === id)
    if (!a) return
    setActionError(null)
    if (fleet.live) {
      // backend: confirm/dismiss need UnderReview, so the provider calls start_review first when needed
      setBusy(true)
      try { await fleet.review(id, action, note || undefined, a.status) }
      catch (e) { setActionError(e instanceof Error ? e.message : String(e)); return }
      finally { setBusy(false) }
    } else {
      setLocalEdits(m => ({ ...m, [id]: {
        status: action === 'start_review' ? 'under_review' : action === 'confirm' ? 'confirmed' : 'dismissed',
        reviewedBy: 'Ganna', reviewedAt: new Date().toISOString(),
        note: note && action !== 'start_review' ? `${a.note} (Note: ${note})` : a.note,
      } }))
    }
    if (action !== 'start_review') setNote('')
  }

  const open = items.filter(isOpen)
  const typeCount = (t: AlertType) => items.filter(a => a.type === t && isOpen(a)).length

  return (
    <>
      <PageTitle eyebrow="Alerts · Fuel & OBD" title="Alerts"
        sub="Review open fuel and driving anomalies."
        actions={<button className={btnGhost}>Export CSV</button>} />

      <KpiStrip items={[
        { label: 'Open', value: String(open.length), note: `${items.filter(a => a.status === 'new').length} unreviewed` },
        { label: 'Fuel drops', value: String(typeCount('possible_fuel_loss')), unit: 'open', note: 'engine off' },
        { label: 'Driving', value: String(typeCount('driving_behavior')), unit: 'open', note: 'harsh events' },
        fleet.live
          ? (() => { const done = items.filter(a => a.status === 'confirmed' || a.status === 'dismissed'); const fp = items.filter(a => a.status === 'dismissed').length
              return { label: 'False positives', value: done.length ? String(Math.round((fp / done.length) * 100)) : '—', unit: done.length ? '%' : undefined, note: `${done.length} reviewed` } })()
          : { label: 'False positives', value: '18', unit: '%', delta: '−5', good: true, note: '30 d' },
      ]} />

      <div className="mb-3 mt-5 flex flex-wrap items-center gap-2">
        <Segmented value={statusF} onChange={setStatusF} options={[
          { value: 'open', label: 'Open' }, { value: 'new', label: 'New' }, { value: 'under_review', label: 'In review' },
          { value: 'confirmed', label: 'Confirmed' }, { value: 'dismissed', label: 'Dismissed' }, { value: 'all', label: 'All' },
        ]} />
        <select value={typeF} onChange={e => setTypeF(e.target.value as AlertType | 'all')}
          className="h-10 rounded-full bg-card px-4 text-[13px] font-medium outline-none">
          <option value="all">All types</option>
          {(Object.keys(typeLabel) as AlertType[]).map(t => <option key={t} value={t}>{typeLabel[t]}</option>)}
        </select>
        <select value={sevF} onChange={e => setSevF(e.target.value as Severity | 'all')}
          className="h-10 rounded-full bg-card px-4 text-[13px] font-medium outline-none">
          <option value="all">Any severity</option><option value="high">High</option><option value="medium">Medium</option><option value="low">Low</option>
        </select>
        <SearchBox value={q} onChange={setQ} placeholder="Plate, driver or alert #" className="ml-auto w-[260px]" />
      </div>

      <div className="grid grid-cols-1 gap-3 xl:grid-cols-[minmax(0,1fr)_360px]">
        <Card className="p-2">
          <div className="px-2 pt-1"><SourceTag svc="fuel" path="/api/v1/fuel/alerts" /></div>
          <div className="overflow-x-auto">
            <table className="w-full text-[13px]">
              <thead><tr className="border-b border-line">
                <th className={th}>Time</th><th className={th}>Alert</th><th className={th}>Vehicle · Driver</th>
                <th className={th}>Severity</th><th className={cn(th, 'text-right')}>Score</th><th className={th}>Status</th>
              </tr></thead>
              <tbody>
                {rows.map(a => {
                  const Icon = alertIcon(a)
                  const v = vehicleById(a.vehicleId)
                  const active = current?.alertId === a.alertId
                  return (
                    <tr key={a.alertId} onClick={() => setSel(a.alertId)}
                      className={cn(tr, 'cursor-pointer', active && '!bg-canvas')}>
                      <td className={cn(td, 'whitespace-nowrap font-mono text-[11.5px] text-ink-2')}>
                        {minutesSince(a.detectedAt) < 1440 ? clock(a.detectedAt) : dateShort(a.detectedAt)}
                        <span className="block text-[10px] text-ink-3">#{a.alertId}</span>
                      </td>
                      <td className={td}>
                        <span className="flex items-center gap-2.5">
                          <span className={cn('grid size-7 shrink-0 place-items-center rounded-full', a.type === 'possible_fuel_loss' ? 'bg-danger text-white' : 'bg-ink text-white')}>
                            <Icon className="size-3.5" />
                          </span>
                          <span className="min-w-0">
                            <span className="block font-semibold">{alertTitle(a)}</span>
                            <span className="block max-w-[230px] truncate text-[12px] text-ink-2">{a.note}</span>
                          </span>
                        </span>
                      </td>
                      <td className={td}>
                        <span className="block font-mono text-[12.5px] font-semibold">{v.plate}</span>
                        <span className="block text-[11.5px] text-ink-2">{driverById(a.driverId)?.name ?? '—'}</span>
                      </td>
                      <td className={td}><SeverityTag severity={a.severity} /></td>
                      <td className={cn(td, 'text-right font-mono')}>
                        {a.anomalyScore.toFixed(2)}
                        <span className="mt-0.5 block"><ModelTag a={a} compact /></span>
                      </td>
                      <td className={td}><AlertStatusPill status={a.status} /></td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
            {!rows.length && <p className="py-14 text-center text-[13px] text-ink-2">No alerts match these filters.</p>}
          </div>
        </Card>

        {current && <AlertDetail a={current} note={note} setNote={setNote} act={act} busy={busy} error={actionError} />}
        {!current && <Card className="h-fit"><p className="py-10 text-center text-[13px] text-ink-2">{fleet.live ? 'No alerts from the AI service yet. Run npm run seed to send OBD readings.' : 'Select an alert.'}</p></Card>}
      </div>
    </>
  )
}

function AlertDetail({ a, note, setNote, act, busy, error }: {
  a: Alert; note: string; setNote: (s: string) => void; act: (id: number, x: 'start_review' | 'confirm' | 'dismiss') => void
  busy: boolean; error: string | null
}) {
  const v = vehicleById(a.vehicleId)
  const d = driverById(a.driverId)
  const Icon = alertIcon(a)
  const ratio = a.expectedLp100 ? a.observedLp100 / a.expectedLp100 : 0
  const max = Math.max(a.observedLp100, a.expectedLp100, 1) * 1.15
  return (
    <Card className="h-fit xl:sticky xl:top-3">
      <div className="flex items-start gap-3">
        <span className={cn('grid size-10 shrink-0 place-items-center rounded-full', a.type === 'possible_fuel_loss' ? 'bg-danger text-white' : 'bg-ink text-white')}>
          <Icon className="size-4" />
        </span>
        <div className="min-w-0 flex-1">
          <p className="eyebrow">Alert #{a.alertId} · {typeLabel[a.type]}</p>
          <h2 className="mt-1 text-[18px] font-semibold tracking-tight">{alertTitle(a)}</h2>
        </div>
        <AlertStatusPill status={a.status} />
      </div>
      <div className="mt-3"><ModelTag a={a} /></div>
      <p className="mt-2.5 text-[13.5px] leading-relaxed"><span className="font-semibold">Why flagged: </span>{whyFlagged(a)}</p>
      {reviewNote(a) && <p className="mt-1.5 text-[12.5px] text-ink-2"><span className="font-medium text-ink">Review note: </span>{reviewNote(a)}</p>}

      <dl className="mt-4 grid grid-cols-2 gap-px overflow-hidden rounded-2xl bg-line text-[12.5px]">
        {[
          ['Vehicle', <Link to={`/vehicles/${a.vehicleId}`} className="font-mono font-semibold underline-offset-2 hover:underline">{v.plate}</Link>],
          ['Driver', d?.name ?? '—'],
          ['Detected', <span className="font-mono">{clock(a.detectedAt)} · {timeAgo(minutesSince(a.detectedAt))}</span>],
          ['Severity', <SeverityTag severity={a.severity} />],
          ['Anomaly score', <span className="font-mono">{a.anomalyScore.toFixed(2)}</span>],
          ['Detected by', <span className="font-mono">{isMl(a) ? 'Isolation Forest' : 'Rule engine'} <span className="text-ink-3">({a.modelVersion})</span></span>],
        ].map(([k, val], i) => (
          <div key={i} className="bg-card px-3 py-2.5"><dt className="text-[11px] text-ink-2">{k}</dt><dd className="mt-0.5">{val}</dd></div>
        ))}
      </dl>

      {/* evidence */}
      <div className="mt-4 rounded-2xl bg-canvas p-4">
        <p className="eyebrow mb-3">Evidence</p>
        {a.type === 'possible_fuel_loss' ? (
          <div>
            <p className="flex items-baseline gap-1.5"><span className="text-[30px] font-semibold leading-none tracking-tight">{a.parkedDropL.toFixed(1)}</span><span className="font-mono text-[12px] text-ink-2">L lost while parked</span></p>
            <p className="mt-2 text-[12px] text-ink-2">Rule threshold is 5 L with the engine off.</p>
            <div className="mt-2 h-1.5 rounded-full bg-card"><div className="h-full rounded-full bg-danger" style={{ width: `${Math.min(100, (a.parkedDropL / 20) * 100)}%` }} /></div>
            <p className="mt-3 text-[12px] text-ink-2">
              Expected <span className="font-mono font-semibold text-ink">{a.expectedLp100.toFixed(1)}</span> L/100 km ({expectedSource(a)})
              {' '}vs observed <span className="font-mono font-semibold text-ink">{a.observedLp100.toFixed(1)}</span>
            </p>
          </div>
        ) : (
          <div className="space-y-2.5 text-[12px]">
            {[['Observed', a.observedLp100, 'bg-ink'], ['Expected', a.expectedLp100, 'bg-chart-2']].map(([k, val, c]) => (
              <div key={k as string} className="grid grid-cols-[64px_1fr_64px] items-center gap-2">
                <span className="text-ink-2">{k}</span>
                <span className="h-3 rounded-[3px] bg-card"><span className={cn('block h-full rounded-[3px]', c as string)} style={{ width: `${((val as number) / max) * 100}%` }} /></span>
                <span className="text-right font-mono">{(val as number).toFixed(1)} L/100</span>
              </div>
            ))}
            <p className="text-[11px] text-ink-3">Expected from the {expectedSource(a)}</p>
            <p className="pt-1 text-ink-2">Ratio <span className="font-mono font-semibold text-ink">{ratio.toFixed(2)}×</span>{a.harshEvents ? <> · <span className="font-mono font-semibold text-ink">{a.harshEvents}</span> harsh events</> : null}</p>
          </div>
        )}
      </div>

      {/* review */}
      {a.status === 'confirmed' || a.status === 'dismissed' ? (
        <p className="mt-4 flex items-center gap-2 rounded-2xl border border-line px-4 py-3 text-[12.5px] text-ink-2">
          <IconCheck className="size-4 text-ink" />
          {a.status === 'confirmed' ? 'Confirmed' : 'Dismissed'} by <span className="font-medium text-ink">{a.reviewedBy}</span>
          {a.reviewedAt && <span className="font-mono">· {dateShort(a.reviewedAt)} {clock(a.reviewedAt)}</span>}
        </p>
      ) : (
        <div className="mt-4">
          {a.status === 'under_review' && (
            <p className="mb-2 flex items-center gap-1.5 text-[12px] text-ink-2"><IconClock className="size-3.5" />In review by {a.reviewedBy}</p>
          )}
          <textarea value={note} onChange={e => setNote(e.target.value)} rows={2} placeholder="Review note (optional)"
            className="w-full resize-none rounded-2xl border border-line bg-card px-3.5 py-2.5 text-[13px] outline-none focus:border-ink" />
          {error && <p className="mb-2 flex items-center gap-1.5 rounded-xl bg-danger-soft px-3 py-2 text-[12px] text-[#B42318]"><IconX className="size-3.5" />{error}</p>}
          <div className="mt-2 grid grid-cols-2 gap-2">
            <button disabled={busy} onClick={() => act(a.alertId, 'confirm')} className="flex h-10 items-center justify-center gap-1.5 rounded-full bg-ink text-[13px] font-medium text-white disabled:opacity-50">
              <IconCheck className="size-4" />Confirm
            </button>
            <button disabled={busy} onClick={() => act(a.alertId, 'dismiss')} className="flex h-10 items-center justify-center gap-1.5 rounded-full border border-line text-[13px] font-medium hover:bg-canvas disabled:opacity-50">
              <IconX className="size-4" />False positive
            </button>
          </div>
          {a.status === 'new' && (
            <button disabled={busy} onClick={() => act(a.alertId, 'start_review')} className="mt-2 flex w-full items-center justify-center gap-1 text-[12px] font-medium text-ink-2 hover:text-ink">
              Mark as in review <IconArrow className="size-3" />
            </button>
          )}
        </div>
      )}
    </Card>
  )
}
