import { useFleet } from '../api/DataProvider'
import { ModelTag, SourceTag } from '../components/Provenance'
import { useLayoutEffect, useRef, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { VehicleArt } from '../components/art/VehicleArt'
import { FleetMap } from '../components/FleetMap'
import { Telemetry } from '../components/Telemetry'
import { alertIcon, alertTitle, statusLabel as alertStatusText } from '../components/alertMeta'
import { Avatar } from '../components/ui/Avatar'
import { SeverityTag, StatusPill } from '../components/ui/Badges'
import { Card, CardHeader } from '../components/ui/Card'
import { IconArrow, IconCheck, IconMap, IconPin, IconWarn, type Icon } from '../components/ui/icons'
import { Empty, Meter, MicroBars, Segmented, btnGhost, btnPrimary, td, th, tr } from '../components/ui/Page'
import {
  NOW, alertsForVehicle, dailyKmForVehicle, dataSource, driverById, dtcForVehicle, healthForVehicle, maintenanceForVehicle,
  minutesSince, serviceScheduleForVehicle, tripByVehicle, tripsForVehicle, vehicleKpis, vehicles,
} from '../data/mock'
import type { Driver, DriverStatus, Vehicle } from '../data/types'
import { clock, cn, dateShort, fmt, timeAgo } from '../lib/cn'
import { Spark } from './Drivers'

const dateLong = (iso: string) =>
  new Date(iso).toLocaleDateString('en-GB', { timeZone: 'Africa/Cairo', day: 'numeric', month: 'short', year: 'numeric' })
const duration = (min: number) => (min < 60 ? `${min} min` : `${Math.floor(min / 60)} h ${String(min % 60).padStart(2, '0')} min`)
const tel = (phone: string) => `tel:${phone.replace(/\s/g, '')}`
const toneText = { ok: 'text-mint-ink', warn: 'text-[#8F5500]', danger: 'text-[#A62224]' } as const
const toneSoft = { ok: 'bg-mint-soft', warn: 'bg-warn-soft', danger: 'bg-danger-soft' } as const
const toneBg = { ok: 'bg-mint', warn: 'bg-warn', danger: 'bg-danger' } as const

/* ---------- 1. page header ---------- */
function Header({ v, d }: { v: Vehicle; d?: Driver }) {
  const t = tripByVehicle(v.id)
  return (
    <div className="mb-4 flex flex-wrap items-end justify-between gap-4">
      <div className="min-w-0">
        <nav aria-label="Breadcrumb" className="eyebrow flex flex-wrap items-center gap-1.5">
          <span>Fleet</span><span className="text-ink-3">/</span>
          <Link to="/vehicles" className="hover:text-ink">Vehicles</Link><span className="text-ink-3">/</span>
          <span className="text-ink">{v.plate} · {v.make} {v.model} {v.year}</span>
        </nav>
        <div className="mt-2 flex flex-wrap items-center gap-3">
          <h1 className="font-mono text-[30px] font-semibold leading-[1.15] tracking-[-0.02em]">{v.plate}</h1>
          <SourceTag svc="vehicle" path={`/api/v1/vehicles/${v.id}`} also={['gps', 'trip', 'fuel']} />
          <StatusPill status={v.status} />
          {t && (
            <span className="inline-flex items-center gap-1.5 rounded-full bg-card px-3 py-1 text-[12px] font-medium">
              <IconPin className="size-3.5 text-ink-2" />{t.origin.name} <IconArrow className="size-3 text-ink-3" /> {t.destination.name}
            </span>
          )}
        </div>
      </div>
      <div className="flex flex-wrap items-center gap-2">
        {d
          ? <a href={tel(d.phone)} className={btnGhost}>Call driver</a>
          : <span className={cn(btnGhost, 'cursor-not-allowed text-ink-3')} title="No driver assigned">Call driver</span>}
        <Link to={`/live?v=${v.id}`} className={btnPrimary}><IconMap className="size-4" />Open in live tracking</Link>
      </div>
    </div>
  )
}

/* ---------- 2. hero ---------- */
function Spec({ label, value, mono = true }: { label: string; value: string; mono?: boolean }) {
  return (
    <div className="min-w-0">
      <dt className="text-[10.5px] text-ink-3">{label}</dt>
      <dd className={cn('mt-0.5 truncate text-[13px] font-medium', mono && 'font-mono')}>{value}</dd>
    </div>
  )
}

const lifecycleText = { active: 'Active', maintenance: 'In maintenance', retired: 'Retired' } as const

function Hero({ v, d }: { v: Vehicle; d?: Driver }) {
  return (
    <Card className="flex flex-col lg:col-span-2">
      <div className="grid flex-1 grid-cols-1 items-center gap-5 sm:grid-cols-[minmax(0,1fr)_minmax(0,1.15fr)]">
        <div className="min-w-0">
          <p className="eyebrow">Vehicle · {v.type}</p>
          <p className="mt-2 font-mono text-[34px] font-semibold leading-none tracking-[-0.02em]">{v.plate}</p>
          <p className="mt-2 text-[13.5px] text-ink-2">{v.make} · {v.model} · {v.year} · {v.type}</p>
          <span className={cn('mt-3 inline-flex rounded-full px-2.5 py-1 text-[11.5px] font-medium',
            v.lifecycle === 'active' ? 'bg-ok-soft' : v.lifecycle === 'maintenance' ? 'bg-warn-soft text-[#B45309]' : 'bg-canvas text-ink-2')}>
            {lifecycleText[v.lifecycle]}
          </span>

          <div className="mt-5 flex items-center gap-3 rounded-2xl bg-canvas p-3">
            <Avatar driver={d} className="size-11 text-[13px]" />
            <div className="min-w-0 flex-1">
              <p className="truncate text-[14px] font-semibold">{d?.name ?? 'No driver assigned'}</p>
              {d
                ? <a href={tel(d.phone)} className="mt-1 inline-flex whitespace-nowrap rounded-full bg-card px-2.5 py-1 font-mono text-[11px] font-medium hover:bg-white/70">{d.phone}</a>
                : <p className="text-[11.5px] text-ink-2">Assign a driver to start a trip</p>}
            </div>
          </div>
        </div>
        {/* the art keeps its own aspect ratio: never clipped */}
        <div className="flex items-center justify-center rounded-[20px] bg-canvas px-6 py-8">
          <VehicleArt type={v.type} className="w-full max-w-[420px]" />
        </div>
      </div>

      <dl className="mt-5 grid grid-cols-2 gap-x-4 gap-y-3 border-t border-line pt-4 sm:grid-cols-5">
        <Spec label="Odometer" value={`${fmt(v.obd.odometerKm)} km`} />
        <Spec label="Fuel type" value={v.fuelType} mono={false} />
        <Spec label="VIN" value={v.vin} />
        <Spec label="Engine hours" value={`${fmt(v.engineHours)} h`} />
        <Spec label="First registered" value={dateLong(v.registeredAt)} mono={false} />
      </dl>
    </Card>
  )
}

/* ---------- 3. KPI tiles ---------- */
function Tile({ label, value, unit, note, noteTone, trend }: { label: string; value: string; unit?: string; note: string; noteTone?: 'ok' | 'warn' | 'danger'; trend: number[] }) {
  return (
    <div className="flex min-w-0 flex-col justify-between gap-3 bg-card p-4">
      <div className="flex items-start justify-between gap-2">
        <p className="eyebrow">{label}</p>
        <div className="shrink-0 scale-75 origin-top-right"><MicroBars data={trend} /></div>
      </div>
      <p className="flex min-w-0 items-baseline gap-1">
        <span className="text-[26px] font-semibold leading-none tracking-[-0.03em]">{value}</span>
        {unit && <span className="whitespace-nowrap font-mono text-[11px] text-ink-2">{unit}</span>}
      </p>
      <p className={cn('text-[11.5px]', noteTone ? cn('font-medium', toneText[noteTone]) : 'text-ink-2')}>{note}</p>
    </div>
  )
}

function KpiTiles({ v }: { v: Vehicle }) {
  const k = vehicleKpis(v)
  const ratio = k.expectedLp100 ? k.lp100 / k.expectedLp100 : 1
  const seq = (base: number, n = 7) => Array.from({ length: n }, (_, i) => Math.max(0, base * (0.8 + ((i * 37 + Math.round(base)) % 9) / 20)))
  const s = dataSource.current === 'api' ? ' · sample' : '' // no fuel/trip summary endpoints yet
  return (
    // plain section (not Card): Card's own p-5 / bg-card would win over p-0 / bg-line
    <section className="grid grid-cols-2 gap-px overflow-hidden rounded-[var(--radius-card)] bg-line lg:col-span-2 lg:grid-cols-4 xl:col-span-1 xl:grid-cols-2">
      <Tile label="Fuel efficiency" value={String(k.lp100)} unit="L/100 km" trend={seq(k.lp100)}
        note={`${ratio.toFixed(2)}× expected ${k.expectedLp100}${s}`} noteTone={ratio >= 1.15 ? 'danger' : ratio >= 1.05 ? 'warn' : undefined} />
      <Tile label="Trips this week" value={String(k.tripsWeek)} trend={k.weekKm} note={`${fmt(k.weekKm.reduce((a, n) => a + n, 0))} km driven${s}`} />
      <Tile label="Utilization" value={String(k.utilization)} unit="%" trend={seq(k.utilization)} note={`of 10 working hours a day${s}`} />
      <Tile label="Cost per km" value={k.costPerKm.toFixed(2)} unit="EGP" trend={seq(k.costPerKm)} note={`Fuel + service · ${v.fuelType.toLowerCase()}${s}`} />
    </section>
  )
}

/* ---------- 4. maintenance ---------- */
function MaintenanceCard({ v }: { v: Vehicle }) {
  const schedule = serviceScheduleForVehicle(v)
  const history = maintenanceForVehicle(v.id)
  const dtc = dtcForVehicle(v.id)
  return (
    <Card className="lg:col-span-2">
      <CardHeader eyebrow="Maintenance overview" title="Service and fault codes"
        action={<Link to="/maintenance" className="flex items-center gap-1 text-[12px] font-medium text-ink-2 hover:text-ink">Maintenance <IconArrow className="size-3" /></Link>} />
      <div className="grid grid-cols-1 gap-6 md:grid-cols-2">
        <div>
          <p className="eyebrow mb-3">Scheduled service</p>
          <ul className="space-y-3">
            {schedule.map(s => {
              const tone = s.overdue ? 'danger' : s.soon ? 'warn' : undefined
              const due = s.dueKm !== undefined
                ? (s.dueKm < 0 ? `${fmt(-s.dueKm)} km overdue` : `Due in ${fmt(s.dueKm)} km`)
                : `Due in ${s.dueDays} days`
              return (
                <li key={s.label} className="rounded-2xl border border-line p-3">
                  <div className="flex items-baseline justify-between gap-3">
                    <span className="text-[13px] font-semibold">{s.label}</span>
                    <span className={cn('whitespace-nowrap font-mono text-[12px]', tone ? cn('font-semibold', toneText[tone]) : 'text-ink-2')}>{due}</span>
                  </div>
                  <p className="mt-0.5 text-[11.5px] text-ink-2">{s.detail}</p>
                  {s.dueKm !== undefined && s.label.startsWith('Oil') && (
                    <div className="mt-2"><Meter value={v.serviceIntervalKm - s.dueKm} max={v.serviceIntervalKm} /></div>
                  )}
                </li>
              )
            })}
          </ul>

          <p className="eyebrow mb-3 mt-5">Fault codes (DTC)</p>
          {dtc.length ? (
            <ul className="space-y-2">
              {dtc.map(c => (
                <li key={c.code} className="flex items-center gap-3">
                  <span className="rounded-lg bg-ink px-2 py-1 font-mono text-[12px] font-semibold text-white">{c.code}</span>
                  <span className="min-w-0 flex-1 truncate text-[12.5px]">{c.description}</span>
                  <SeverityTag severity={c.severity} />
                </li>
              ))}
            </ul>
          ) : <p className="flex items-center gap-1.5 text-[12.5px] text-ink-2"><IconCheck className="size-3.5 text-ok" />No active fault codes</p>}
        </div>

        <div>
          <p className="eyebrow mb-3">Service history</p>
          {history.length ? (
            <ol className="relative space-y-4 pl-5 before:absolute before:bottom-1 before:left-[5px] before:top-1 before:w-px before:bg-line">
              {history.map((r, i) => (
                <li key={r.id} className="relative">
                  <span className={cn('absolute -left-5 top-1 size-[11px] rounded-full border-2', i === 0 ? 'border-ink bg-ink' : 'border-ink-3 bg-white')} />
                  <div className="flex items-baseline justify-between gap-3">
                    <span className="text-[13px] font-medium">{r.serviceType}</span>
                    <span className="whitespace-nowrap font-mono text-[12px]">{r.cost ? `${fmt(r.cost)} EGP` : 'Warranty'}</span>
                  </div>
                  <p className="text-[11.5px] text-ink-2"><span className="font-mono">{dateLong(r.serviceDate)}</span>{r.notes && ` · ${r.notes}`}</p>
                </li>
              ))}
            </ol>
          ) : <Empty>No service records yet.</Empty>}
        </div>
      </div>
    </Card>
  )
}

/* ---------- 5. trip performance ---------- */
function useWidth<T extends HTMLElement>() {
  const ref = useRef<T>(null)
  const [w, setW] = useState(600)
  useLayoutEffect(() => {
    const el = ref.current
    if (!el) return
    const ro = new ResizeObserver(([e]) => setW(Math.round(e.contentRect.width)))
    ro.observe(el)
    return () => ro.disconnect()
  }, [])
  return [ref, w] as const
}

/** Daily km: one ink line over a soft mint area, light grid, mono axis labels. */
function KmChart({ data }: { data: { date: string; km: number }[] }) {
  const [ref, W] = useWidth<HTMLDivElement>()
  const H = 180, padL = 34, padR = 8, padT = 10, padB = 22
  const max = Math.max(50, ...data.map(d => d.km))
  const top = Math.ceil(max / 50) * 50
  const x = (i: number) => padL + (i / Math.max(1, data.length - 1)) * (W - padL - padR)
  const y = (km: number) => padT + (1 - km / top) * (H - padT - padB)
  const line = data.map((d, i) => `${i ? 'L' : 'M'}${x(i).toFixed(1)},${y(d.km).toFixed(1)}`).join('')
  const area = `${line}L${x(data.length - 1)},${y(0)}L${x(0)},${y(0)}Z`
  const ticks = [0, top / 2, top]
  const labelEvery = data.length > 10 ? 5 : 1
  const last = data[data.length - 1]
  return (
    <div ref={ref} className="w-full">
      <svg width={W} height={H} role="img" aria-label={`Daily km driven, ${data.length} days: ${data.map(d => d.km).join(', ')}`}>
        {ticks.map(t => (
          <g key={t}>
            <line x1={padL} x2={W - padR} y1={y(t)} y2={y(t)} stroke="#E7E9ED" />
            <text x={padL - 6} y={y(t) + 3} textAnchor="end" className="fill-ink-3 font-mono text-[9.5px]">{t}</text>
          </g>
        ))}
        <path d={area} fill="#5ED3D1" fillOpacity="0.16" />
        <path d={line} fill="none" stroke="#141517" strokeWidth="2" strokeLinejoin="round" strokeLinecap="round" />
        {data.map((d, i) => (i % labelEvery === (data.length - 1) % labelEvery) && (
          <text key={d.date} x={x(i)} y={H - 6} textAnchor="middle" className="fill-ink-3 font-mono text-[9.5px]">
            {data.length > 10 ? dateShort(d.date) : new Date(d.date).toLocaleDateString('en-GB', { weekday: 'short', timeZone: 'UTC' })}
          </text>
        ))}
        <circle cx={x(data.length - 1)} cy={y(last.km)} r="4" fill="#141517" stroke="#fff" strokeWidth="2" />
      </svg>
    </div>
  )
}

function TripPerformance({ v, d }: { v: Vehicle; d?: Driver }) {
  const [range, setRange] = useState<'7' | '30'>('7')
  const data = dailyKmForVehicle(v.id, range === '7' ? 7 : 30)
  const total = data.reduce((s, x) => s + x.km, 0)
  const trips = tripsForVehicle(v.id)
  return (
    <Card className="min-w-0 lg:col-span-2">
      <CardHeader eyebrow="Trip performance" title="Distance driven"
        action={<Segmented value={range} onChange={setRange} className="bg-canvas" options={[{ value: '7', label: '7 days' }, { value: '30', label: '30 days' }]} />} />
      <p className="mb-2 flex items-baseline gap-2">
        <span className="text-[26px] font-semibold leading-none tracking-[-0.03em]">{fmt(total)}</span>
        <span className="font-mono text-[11px] text-ink-2">km · avg {fmt(total / data.length)} km/day</span>
      </p>
      {total > 0 ? <KmChart data={data} /> : <Empty>No driving recorded in this period.</Empty>}

      {d && d.events.harshBraking > 0 && (
        <p className={cn('mt-3 flex items-center gap-2 rounded-xl px-3 py-2.5 text-[12.5px]', d.events.harshBraking >= 5 ? 'bg-danger-soft text-[#B42318]' : 'bg-warn-soft text-[#B45309]')}>
          <IconWarn className="size-4 shrink-0" />
          <span className="flex-1">{d.name} had <span className="font-mono font-semibold">{d.events.harshBraking}</span> harsh braking events this week.</span>
          <Link to="/alerts" className="whitespace-nowrap font-medium underline-offset-2 hover:underline">View alerts</Link>
        </p>
      )}

      <p className="eyebrow mb-1 mt-5">Recent trips</p>
      {trips.length ? (
        <div className="overflow-x-auto">
          <table className="w-full text-[13px]">
            <thead><tr className="border-b border-line">
              <th className={th}>Route</th><th className={th}>Started</th><th className={cn(th, 'text-right')}>Distance</th>
              <th className={cn(th, 'text-right')}>Duration</th><th className={cn(th, 'text-right')}>Fuel used</th>
            </tr></thead>
            <tbody>
              {trips.map(t => (
                <tr key={t.id} className={tr}>
                  <td className={td}><span className="whitespace-nowrap font-medium">{t.from} <IconArrow className="inline size-3 text-ink-3" /> {t.to}</span></td>
                  <td className={cn(td, 'whitespace-nowrap font-mono text-[12px] text-ink-2')}>{dateShort(t.startedAt)} · {clock(t.startedAt)}</td>
                  <td className={cn(td, 'text-right font-mono')}>{t.distanceKm} km</td>
                  <td className={cn(td, 'whitespace-nowrap text-right font-mono')}>{duration(t.durationMin)}</td>
                  <td className={cn(td, 'text-right font-mono')}>{t.fuelUsedL} L</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      ) : <Empty>No completed trips in the last 30 days.</Empty>}
    </Card>
  )
}

/* ---------- 6. health ---------- */
function Gauge({ value, tone }: { value: number; tone: 'ok' | 'warn' | 'danger' }) {
  const r = 70, cx = 90, cy = 84, len = Math.PI * r
  const col = { ok: '#5ED3D1', warn: '#C27803', danger: '#D9383A' }[tone]
  const d = `M${cx - r},${cy} A${r},${r} 0 0 1 ${cx + r},${cy}`
  return (
    <svg viewBox="0 0 180 96" className="mx-auto w-full max-w-[240px]" role="img" aria-label={`Health score ${value} of 100`}>
      <path d={d} stroke="#EEF0F3" strokeWidth="14" fill="none" strokeLinecap="round" />
      <path d={d} stroke={col} strokeWidth="14" fill="none" strokeLinecap="round" strokeDasharray={`${(value / 100) * len} ${len}`} />
      <text x={cx} y={cy - 12} textAnchor="middle" className="fill-ink font-mono text-[34px] font-semibold">{value}</text>
      <text x={cx} y={cy + 6} textAnchor="middle" className="fill-ink-3 font-mono text-[9px] tracking-widest">/ 100</text>
    </svg>
  )
}

function InfoRow({ icon: I, tone, title, sub }: { icon: Icon; tone: 'ok' | 'warn' | 'danger'; title: string; sub: string }) {
  return (
    <li className="flex items-start gap-3 py-2.5">
      <span className={cn('mt-0.5 grid size-7 shrink-0 place-items-center rounded-full', toneSoft[tone], toneText[tone])}><I className="size-3.5" /></span>
      <div className="min-w-0"><p className="text-[12.5px] font-medium">{title}</p><p className="text-[11.5px] text-ink-2">{sub}</p></div>
    </li>
  )
}

function HealthCard({ v }: { v: Vehicle }) {
  const h = healthForVehicle(v)
  const list = alertsForVehicle(v.id).slice(0, 4)
  const o = v.obd
  const live = v.status !== 'offline'
  return (
    <Card className="min-w-0">
      <CardHeader eyebrow="Vehicle health" title="Health score" />
      <Gauge value={h.score} tone={h.tone} />
      <p className="mt-1 text-center">
        <span className={cn('rounded-full px-2.5 py-1 text-[12px] font-semibold', toneSoft[h.tone], toneText[h.tone])}>{h.label}</span>
      </p>
      <p className="mt-2 text-center text-[11.5px] text-ink-2">{h.reasons.length ? h.reasons.join(' · ') : 'No faults, service on schedule'}</p>

      <p className="eyebrow mb-1 mt-5">AI diagnostics</p>
      <ul className="divide-y divide-line">
        {list.map(a => {
          const I = alertIcon(a)
          return (
            <li key={a.alertId}>
              <Link to="/alerts" className="flex items-start gap-3 py-2.5 hover:bg-canvas/60">
                <span className="mt-0.5 grid size-7 shrink-0 place-items-center rounded-full bg-canvas"><I className="size-3.5" /></span>
                <div className="min-w-0 flex-1">
                  <p className="flex flex-wrap items-center gap-1.5 text-[12.5px] font-medium">{alertTitle(a)} <SeverityTag severity={a.severity} /> <ModelTag a={a} compact /></p>
                  <p className="truncate text-[11.5px] text-ink-2">{alertStatusText[a.status]} · {timeAgo(minutesSince(a.detectedAt))}</p>
                </div>
              </Link>
            </li>
          )
        })}
        {live ? (
          <InfoRow icon={o.coolantC > 95 ? IconWarn : IconCheck} tone={o.coolantC > 95 ? 'warn' : 'ok'}
            title={o.coolantC > 95 ? 'Engine running hot' : 'Engine temperature stable'} sub={`Coolant ${o.coolantC} °C`} />
        ) : <InfoRow icon={IconWarn} tone="warn" title="No live OBD data" sub="Readings from the last sync" />}
        <InfoRow icon={o.batteryV >= 12.2 ? IconCheck : IconWarn} tone={o.batteryV >= 12.2 ? 'ok' : 'warn'}
          title={o.batteryV >= 12.2 ? 'Battery healthy' : 'Battery low'} sub={`${o.batteryV.toFixed(1)} V`} />
        {o.fuelLevelPct < 20 && <InfoRow icon={IconWarn} tone="warn" title="Low fuel" sub={`Tank at ${o.fuelLevelPct}%`} />}
      </ul>
    </Card>
  )
}

/* ---------- 8. driver ---------- */
const driverStatusText: Record<DriverStatus, string> = { OnTrip: 'On trip', Available: 'Available', OffDuty: 'Off duty', Unavailable: 'Unavailable' }
const riskTone = (s: number) => (s >= 70 ? 'danger' : s >= 45 ? 'warn' : 'ok') as 'ok' | 'warn' | 'danger'
const riskWord = (s: number) => (s >= 70 ? 'High risk' : s >= 45 ? 'Watch' : 'Safe')

function DriverCard({ d }: { d?: Driver }) {
  if (!d) {
    return (
      <Card className="lg:col-span-2">
        <CardHeader eyebrow="Driver" title="No driver assigned" />
        <div className="flex flex-col items-center gap-3 rounded-2xl bg-canvas py-10 text-center">
          <Avatar className="size-14 text-[15px]" fallbackClass="bg-card text-ink-3" />
          <p className="max-w-[320px] text-[13px] text-ink-2">This vehicle has no driver right now. Assign one to start a trip.</p>
          <Link to="/drivers" className={btnPrimary}>Choose a driver</Link>
        </div>
      </Card>
    )
  }
  const days = Math.round((new Date(d.licenseExpiry).getTime() - NOW.getTime()) / 86400000)
  const tone = riskTone(d.riskScore)
  const segs = Math.round(d.riskScore / 10)
  return (
    <Card className="lg:col-span-2">
      <CardHeader eyebrow="Driver" title="Driver details"
        action={<Link to="/drivers" className="flex items-center gap-1 text-[12px] font-medium text-ink-2 hover:text-ink">All drivers <IconArrow className="size-3" /></Link>} />
      <div className="grid grid-cols-1 gap-6 md:grid-cols-2">
        <div>
          <div className="flex items-center gap-4">
            <Avatar driver={d} className="size-16 text-[16px]" />
            <div className="min-w-0">
              <p className="truncate text-[18px] font-semibold">{d.name}</p>
              <span className="mt-1 inline-flex rounded-full bg-canvas px-2.5 py-1 text-[11.5px] font-medium">{driverStatusText[d.status]}</span>
            </div>
          </div>
          <dl className="mt-4 grid grid-cols-2 gap-x-4 gap-y-3">
            <Spec label="License number" value={d.licenseNumber} />
            <div>
              <dt className="text-[10.5px] text-ink-3">License expiry</dt>
              <dd className={cn('mt-0.5 text-[13px] font-medium', days < 60 && 'text-[#B45309]')}>
                {dateLong(d.licenseExpiry)}{days < 60 && <span className="ml-1 font-mono text-[11px]">({days} d)</span>}
              </dd>
            </div>
            <div className="col-span-2">
              <dt className="text-[10.5px] text-ink-3">Phone</dt>
              <dd className="mt-0.5"><a href={tel(d.phone)} className="font-mono text-[13px] font-medium underline-offset-2 hover:underline">{d.phone}</a></dd>
            </div>
          </dl>
          {days < 60 && (
            <p className="mt-3 flex items-center gap-1.5 rounded-xl bg-warn-soft px-3 py-2 text-[12px] text-[#B45309]">
              <IconWarn className="size-3.5" />License expires in {days} days
            </p>
          )}
        </div>

        <div>
          <div className="flex items-end justify-between">
            <div>
              <p className="eyebrow">AI risk score</p>
              <p className="mt-1.5 flex items-baseline gap-2">
                <span className="text-[34px] font-semibold leading-none tracking-[-0.03em]">{d.riskScore}</span>
                <span className={cn('text-[12px] font-medium', toneText[tone])}>{riskWord(d.riskScore)}</span>
              </p>
            </div>
            <Spark data={d.riskTrend} />
          </div>
          <div className="mt-2.5 flex gap-[2px]">
            {Array.from({ length: 10 }, (_, k) => <span key={k} className={cn('h-2 flex-1 rounded-[1.5px]', k < segs ? toneBg[tone] : 'bg-canvas')} />)}
          </div>
          <p className="mt-1 text-[10.5px] text-ink-3">Last 8 weeks</p>

          <dl className="mt-3 grid grid-cols-4 gap-2 text-center">
            {[['Overspeed', d.events.overspeed], ['Harsh brake', d.events.harshBraking], ['High RPM', d.events.highRpm], ['Idle min', d.events.idleMin]].map(([k, n]) => (
              <div key={k} className="rounded-xl bg-canvas px-1 py-2">
                <dd className="font-mono text-[15px] font-semibold">{n}</dd>
                <dt className="text-[10.5px] text-ink-2">{k}</dt>
              </div>
            ))}
          </dl>
          <p className="mt-3 text-[12px] text-ink-2">
            <span className="font-mono font-semibold text-ink">{d.tripsThisWeek}</span> trips · <span className="font-mono font-semibold text-ink">{fmt(d.kmThisWeek)}</span> km this week
          </p>
        </div>
      </div>
    </Card>
  )
}

/* ---------- 9. mini map ---------- */
function MapCard({ v }: { v: Vehicle }) {
  const t = tripByVehicle(v.id)
  return (
    <Card className="flex min-h-[300px] flex-col lg:col-span-2 xl:col-span-1">
      <CardHeader eyebrow="Position" title={t ? `On trip ${t.id}` : v.status === 'offline' ? 'Last known position' : 'Current position'} />
      <div className="relative min-h-[220px] flex-1 overflow-hidden rounded-[18px]">
        <div className="absolute inset-0">
          <FleetMap vehicles={[v]} selected={v.id} onSelect={() => {}} alertIds={new Set()} trip={t} zoom={12} mini padLeft={14} follow />
        </div>
        {t && (
          <p className="absolute bottom-3 left-3 z-[500] rounded-full bg-white px-3 py-1.5 font-mono text-[11px] shadow-sm">
            <span className="font-semibold">{Math.round(t.progress * t.distanceKm)}</span>/{t.distanceKm} km · ETA {t.eta ? clock(t.eta) : '—'}
          </p>
        )}
      </div>
    </Card>
  )
}

/* ---------- page ---------- */
export default function VehicleDetail() {
  useFleet() // re-render on every data refresh (live API or demo)
  const { id } = useParams()
  const v = vehicles.find(x => x.id === id)
  if (!v) {
    return (
      <Card className="mx-auto mt-10 max-w-[520px] text-center">
        <p className="eyebrow">Vehicles</p>
        <h1 className="mt-2 text-[22px] font-semibold">Vehicle not found</h1>
        <Empty>There is no vehicle with the id “{id}”.</Empty>
        <Link to="/vehicles" className={cn(btnPrimary, 'mx-auto w-fit')}>Back to vehicles</Link>
      </Card>
    )
  }
  const d = driverById(v.driverId)
  return (
    <>
      <Header v={v} d={d} />
      {/* 3 columns on wide screens, 2 on laptops (dense packing fills the gaps), 1 on narrow */}
      <div className="grid grid-cols-1 gap-3 lg:grid-flow-row-dense lg:grid-cols-2 xl:grid-cols-3">
        <Hero v={v} d={d} />
        <KpiTiles v={v} />
        <TripPerformance v={v} d={d} />
        <HealthCard v={v} />
        <MaintenanceCard v={v} />
        <section className="min-w-0 rounded-[var(--radius-card)] bg-card p-3"><Telemetry id={v.id} compact fluid /></section>
        <DriverCard d={d} />
        <MapCard v={v} />
      </div>
    </>
  )
}
