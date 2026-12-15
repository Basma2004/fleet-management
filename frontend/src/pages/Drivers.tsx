import { useFleet } from '../api/DataProvider'
import { SourceTag } from '../components/Provenance'
import { useState, type ReactNode } from 'react'
import { Link } from 'react-router-dom'
import { VehicleArt } from '../components/art/VehicleArt'
import { AddDriverModal } from '../components/modals/AddEntityModals'
import { alertTitle } from '../components/alertMeta'
import { Avatar } from '../components/ui/Avatar'
import { SeverityTag } from '../components/ui/Badges'
import { Card, CardHeader } from '../components/ui/Card'
import { IconArrow, IconPlus, IconTruck, IconWarn } from '../components/ui/icons'
import { PageTitle, SearchBox, Segmented, btnPrimary, SampleBadge } from '../components/ui/Page'
import {
  NOW, alertsForDriver, dataSource, driverCode, drivers, minutesSince, tripForDriver, vehicleForDriver, weeklyKmForDriver,
} from '../data/mock'
import type { Driver, DriverStatus } from '../data/types'
import { clock, cn, fmt, timeAgo } from '../lib/cn'
import { RouteProgress } from './LiveTracking'

type Tab = 'all' | 'Available' | 'OnTrip' | 'OffDuty'
type Sort = 'risk' | 'trips' | 'name'

const tabOf = (s: DriverStatus): Exclude<Tab, 'all'> => (s === 'Unavailable' ? 'OffDuty' : s)

/* Driver status pill: same shape as the vehicle StatusPill (dot + label, never colour alone). */
const statusMeta: Record<DriverStatus, { label: string; dot: string; bg: string; text?: string }> = {
  OnTrip:      { label: 'On trip',     dot: 'bg-mint',   bg: 'bg-mint-soft', text: 'text-mint-ink' },
  Available:   { label: 'Available',   dot: 'bg-ink',    bg: 'bg-canvas',    text: 'text-ink' },
  OffDuty:     { label: 'Off duty',    dot: 'bg-parked', bg: 'bg-parked-soft', text: 'text-ink-2' },
  Unavailable: { label: 'Unavailable', dot: 'bg-ink-3',  bg: 'bg-parked-soft', text: 'text-ink-2' },
}
function DriverStatusPill({ status }: { status: DriverStatus }) {
  const m = statusMeta[status]
  return (
    <span className={cn('inline-flex items-center gap-1.5 whitespace-nowrap rounded-full px-2.5 py-0.5 text-[11.5px] font-medium', m.bg, m.text ?? 'text-ink')}>
      <span className={cn('size-1.5 rounded-full', m.dot)} />{m.label}
    </span>
  )
}

const riskTone = (s: number) => (s >= 70 ? 'danger' : s >= 45 ? 'warn' : 'ok') as 'ok' | 'warn' | 'danger'
const riskWord = (s: number) => (s >= 70 ? 'High risk' : s >= 45 ? 'Watch' : 'Safe')
const toneBg = { ok: 'bg-mint', warn: 'bg-warn', danger: 'bg-danger' } as const
const toneText = { ok: 'text-mint-ink', warn: 'text-[#8F5500]', danger: 'text-[#A62224]' } as const
const tel = (phone: string) => `tel:${phone.replace(/\s/g, '')}`
const licenseDays = (d: Driver) => Math.round((new Date(d.licenseExpiry).getTime() - NOW.getTime()) / 86400000)

function RiskSegments({ score }: { score: number }) {
  const segs = Math.round(score / 10)
  return (
    <div className="flex gap-[2px]" aria-hidden>
      {Array.from({ length: 10 }, (_, k) => <span key={k} className={cn('h-2 flex-1 rounded-[1.5px]', k < segs ? toneBg[riskTone(score)] : 'bg-canvas')} />)}
    </div>
  )
}

export function Spark({ data }: { data: number[] }) {
  const W = 96, H = 28, min = Math.min(...data) - 4, max = Math.max(...data) + 4
  const pts = data.map((v, i) => `${(i / (data.length - 1)) * W},${H - ((v - min) / (max - min)) * H}`).join(' ')
  const [lx, ly] = pts.split(' ').at(-1)!.split(',').map(Number)
  return (
    <svg width={W} height={H} className="overflow-visible" aria-label={`Risk trend, last 8 weeks: ${data.join(', ')}`}>
      <polyline points={pts} fill="none" stroke="#141517" strokeWidth="2" strokeLinejoin="round" strokeLinecap="round" />
      <circle cx={lx} cy={ly} r="4" fill="#141517" stroke="#fff" strokeWidth="2" />
    </svg>
  )
}

/* ---------- card ---------- */
function DriverCard({ d, active, onClick }: { d: Driver; active: boolean; onClick: () => void }) {
  const v = vehicleForDriver(d.id)
  const tone = riskTone(d.riskScore)
  return (
    <button onClick={onClick} aria-pressed={active}
      className={cn('flex flex-col rounded-[20px] border bg-card p-4 text-left transition',
        active ? 'border-ink ring-1 ring-ink' : 'border-transparent hover:border-ink-3')}>
      <div className="flex flex-col items-center text-center">
        <Avatar driver={d} className="size-16 text-[16px]" />
        <p className="mt-2.5 max-w-full truncate text-[15px] font-semibold">{d.name}</p>
        <div className="mt-1.5 flex flex-wrap items-center justify-center gap-1.5">
          <span className="rounded-md bg-canvas px-1.5 py-0.5 font-mono text-[11px] font-medium text-ink-2">{driverCode(d.id)}</span>
          <DriverStatusPill status={d.status} />
        </div>
      </div>

      <dl className="mt-4 space-y-1.5 border-t border-line pt-3 text-[12px]">
        <div className="flex items-center justify-between gap-2"><dt className="text-ink-2">Phone</dt><dd className="truncate font-mono">{d.phone}</dd></div>
        <div className="flex items-center justify-between gap-2"><dt className="text-ink-2">License</dt><dd className="truncate font-mono">{d.licenseNumber}</dd></div>
        <div className="flex items-center justify-between gap-2 pt-1">
          <dt className="text-ink-2">Risk</dt>
          <dd className="flex items-center gap-2">
            <span className="w-[72px]"><RiskSegments score={d.riskScore} /></span>
            <span className={cn('w-6 text-right font-mono font-semibold', toneText[tone])}>{d.riskScore}</span>
          </dd>
        </div>
      </dl>

      <div className="mt-3 flex min-h-[52px] items-center gap-3 rounded-2xl bg-canvas px-3 py-2">
        {v ? (
          <>
            <VehicleArt type={v.type} className="w-[56px] shrink-0" />
            <div className="min-w-0">
              <p className="truncate text-[12px] font-medium">{v.make} {v.model}</p>
              <p className="truncate text-[11.5px] text-ink-2"><span className="font-mono font-semibold text-ink">{v.plate}</span> · {v.type}</p>
            </div>
          </>
        ) : (
          <p className="flex items-center gap-2 text-[12px] text-ink-3"><IconTruck className="size-4" />No assigned vehicle</p>
        )}
      </div>
    </button>
  )
}

/* ---------- side panel ---------- */
function Section({ title, action, children }: { title: string; action?: ReactNode; children: ReactNode }) {
  return (
    <section className="border-t border-line px-5 py-4">
      <div className="mb-3 flex items-baseline justify-between gap-2"><p className="eyebrow">{title}</p>{action}</div>
      {children}
    </section>
  )
}
const linkCls = 'flex items-center gap-1 text-[12px] font-medium text-ink-2 hover:text-ink'

function DriverPanel({ d }: { d: Driver }) {
  const t = tripForDriver(d.id)
  const v = vehicleForDriver(d.id)
  const week = weeklyKmForDriver(d)
  const maxKm = Math.max(1, ...week.map(x => x.km))
  const recent = alertsForDriver(d.id).slice(0, 4)
  const days = licenseDays(d)
  const tone = riskTone(d.riskScore)
  const ev = [
    { k: 'Overspeed', n: d.events.overspeed, cls: 'bg-ink' },
    { k: 'Harsh braking', n: d.events.harshBraking, cls: 'bg-mint' },
    { k: 'High RPM', n: d.events.highRpm, cls: 'bg-chart-2' },
  ]
  const evTotal = ev.reduce((s, e) => s + e.n, 0)

  return (
    // plain section (not Card) so p-0 isn't overridden; scrolls on its own, independent of the card list
    <aside aria-label="Driver details" className="h-fit rounded-[var(--radius-card)] bg-card lg:sticky lg:top-3 lg:max-h-[calc(100vh-24px)] lg:overflow-y-auto">
      <div className="px-5 pb-4 pt-5">
        <CardHeader title="Driver details" eyebrow={driverCode(d.id)} />
        <div className="flex items-center gap-3">
          <Avatar driver={d} className="size-12 text-[14px]" />
          <div className="min-w-0 flex-1">
            <p className="truncate text-[15px] font-semibold">{d.name}</p>
            <div className="mt-1"><DriverStatusPill status={d.status} /></div>
          </div>
        </div>
      </div>

      {/* 1. current trip */}
      {t && (
        <Section title={`Current trip · ${t.id}`} action={<Link to={`/live?v=${t.vehicleId}`} className={linkCls}>Live <IconArrow className="size-3" /></Link>}>
          <p className="mb-2 flex items-center justify-between text-[12.5px]">
            <span className="font-medium">{t.origin.name} <IconArrow className="inline size-3 text-ink-3" /> {t.destination.name}</span>
            <span className="rounded-full bg-ok-soft px-2 py-0.5 text-[11px] font-medium">In progress</span>
          </p>
          <RouteProgress trip={t} />
          <p className="mt-2 flex justify-between font-mono text-[11.5px] text-ink-2">
            <span>{t.actualStart ? clock(t.actualStart) : '—'}</span>
            <span><span className="font-semibold text-ink">{Math.round(t.progress * t.distanceKm)}</span>/{t.distanceKm} km</span>
            <span>{t.eta ? `ETA ${clock(t.eta)}` : 'Waiting'}</span>
          </p>
        </Section>
      )}

      {/* 2. weekly activity */}
      <Section title="This week" action={dataSource.current === 'api' ? <SampleBadge /> : undefined}>
        <p className="mb-3 text-[12px] text-ink-2">
          <span className="font-mono font-semibold text-ink">{d.tripsThisWeek}</span> trips · <span className="font-mono font-semibold text-ink">{fmt(d.kmThisWeek)}</span> km
        </p>
        {d.kmThisWeek > 0 ? (
          <div className="flex h-[92px] items-end gap-2" role="img" aria-label={`km per day: ${week.map(w => `${w.day} ${w.km}`).join(', ')}`}>
            {week.map((w, i) => (
              <div key={w.day} className="flex h-full flex-1 flex-col items-center justify-end gap-1">
                <span className="font-mono text-[9.5px] text-ink-2">{w.km}</span>
                <span className={cn('w-full rounded-t-[3px]', i === week.length - 1 ? 'bg-ink' : 'bg-chart-2')} style={{ height: `${Math.max(4, (w.km / maxKm) * 56)}px` }} />
                <span className="font-mono text-[9.5px] text-ink-3">{w.day}</span>
              </div>
            ))}
          </div>
        ) : <p className="rounded-xl bg-canvas px-3 py-2.5 text-[12px] text-ink-2">No driving this week.</p>}
      </Section>

      {/* 3. performance */}
      <Section title="Performance" action={dataSource.current === 'api' ? <SampleBadge /> : undefined}>
        <div className="flex items-end justify-between">
          <p className="flex items-baseline gap-2">
            <span className="text-[30px] font-semibold leading-none tracking-[-0.03em]">{d.riskScore}</span>
            <span className={cn('text-[12px] font-medium', toneText[tone])}>{riskWord(d.riskScore)}</span>
          </p>
          <Spark data={d.riskTrend} />
        </div>
        <div className="mt-2"><RiskSegments score={d.riskScore} /></div>
        <p className="mt-1 text-[10.5px] text-ink-3">AI risk score · trend over 8 weeks</p>

        <dl className="mt-3 grid grid-cols-4 gap-1.5 text-center">
          {[['Overspeed', d.events.overspeed], ['Harsh brake', d.events.harshBraking], ['High RPM', d.events.highRpm], ['Idle min', d.events.idleMin]].map(([k, n]) => (
            <div key={k} className="rounded-xl bg-canvas px-1 py-2">
              <dd className="font-mono text-[14px] font-semibold">{n}</dd>
              <dt className="text-[10px] leading-tight text-ink-2">{k}</dt>
            </div>
          ))}
        </dl>

        <p className="eyebrow mb-1.5 mt-4">Behaviour breakdown</p>
        {evTotal > 0 ? (
          <>
            <div className="flex h-2.5 overflow-hidden rounded-full bg-canvas">
              {ev.map(e => e.n > 0 && <span key={e.k} className={e.cls} style={{ width: `${(e.n / evTotal) * 100}%` }} title={`${e.k}: ${e.n}`} />)}
            </div>
            <ul className="mt-2 flex flex-wrap gap-x-3 gap-y-1 text-[11px] text-ink-2">
              {ev.map(e => (
                <li key={e.k} className="flex items-center gap-1.5">
                  <span className={cn('size-2 rounded-[2px]', e.cls)} />{e.k} <span className="font-mono text-ink">{Math.round((e.n / evTotal) * 100)}%</span>
                </li>
              ))}
            </ul>
          </>
        ) : <p className="text-[12px] text-ink-2">No risky events this week.</p>}
      </Section>

      {/* 4. licence */}
      <Section title="Licence & contact">
        <dl className="space-y-2 text-[12.5px]">
          <div className="flex justify-between gap-2"><dt className="text-ink-2">Number</dt><dd className="font-mono">{d.licenseNumber}</dd></div>
          <div className="flex justify-between gap-2"><dt className="text-ink-2">Expires</dt>
            <dd className={cn('font-mono', days < 60 && 'font-semibold text-[#B45309]')}>{d.licenseExpiry}</dd></div>
          <div className="flex justify-between gap-2"><dt className="text-ink-2">Phone</dt>
            <dd><a href={tel(d.phone)} className="font-mono underline-offset-2 hover:underline">{d.phone}</a></dd></div>
        </dl>
        {days < 60 && (
          <p className="mt-2.5 flex items-center gap-1.5 rounded-xl bg-warn-soft px-3 py-2 text-[12px] text-[#B45309]">
            <IconWarn className="size-3.5" />License expires in {days} days
          </p>
        )}
      </Section>

      {/* 5. alerts */}
      <Section title="Recent alerts" action={<Link to="/alerts" className={linkCls}>All alerts <IconArrow className="size-3" /></Link>}>
        {recent.length ? (
          <ul className="divide-y divide-line">
            {recent.map(a => (
              <li key={a.alertId} className="flex items-center justify-between gap-2 py-2 text-[12.5px]">
                <span className="flex min-w-0 items-center gap-2"><span className="truncate font-medium">{alertTitle(a)}</span><SeverityTag severity={a.severity} /></span>
                <span className="whitespace-nowrap font-mono text-[11px] text-ink-2">{timeAgo(minutesSince(a.detectedAt))}</span>
              </li>
            ))}
          </ul>
        ) : <p className="text-[12px] text-ink-2">No alerts for this driver.</p>}
      </Section>

      {/* 6. vehicle */}
      <Section title="Assigned vehicle">
        {v ? (
          <Link to={`/vehicles/${v.id}`} className="flex items-center gap-3 rounded-2xl bg-canvas px-3 py-2.5 hover:bg-line">
            <VehicleArt type={v.type} className="w-[72px] shrink-0" />
            <div className="min-w-0 flex-1">
              <p className="font-mono text-[13px] font-semibold">{v.plate}</p>
              <p className="truncate text-[11.5px] text-ink-2">{v.make} {v.model} · {v.type}</p>
            </div>
            <IconArrow className="size-3.5 text-ink-2" />
          </Link>
        ) : <p className="flex items-center gap-2 rounded-2xl bg-canvas px-3 py-3 text-[12px] text-ink-3"><IconTruck className="size-4" />No assigned vehicle</p>}
      </Section>
    </aside>
  )
}

/* ---------- page ---------- */
export default function Drivers() {
  useFleet() // re-render on every data refresh (live API or demo)
  const [tab, setTab] = useState<Tab>('all')
  const [q, setQ] = useState('')
  const [sort, setSort] = useState<Sort>('risk')
  const [sel, setSel] = useState<string | null>(null)
  const [addOpen, setAddOpen] = useState(false)

  const count = (t: Tab) => (t === 'all' ? drivers.length : drivers.filter(d => tabOf(d.status) === t).length)
  const needle = q.trim().toLowerCase()
  const rows = drivers
    .filter(d => tab === 'all' || tabOf(d.status) === tab)
    .filter(d => {
      if (!needle) return true
      const hay = [d.name, driverCode(d.id), d.licenseNumber, d.phone].join(' ').toLowerCase()
      return hay.includes(needle) || hay.replace(/\s/g, '').includes(needle.replace(/\s/g, '')) // phone typed without spaces
    })
    .sort((a, b) => sort === 'risk' ? b.riskScore - a.riskScore : sort === 'trips' ? b.tripsThisWeek - a.tripsThisWeek : a.name.localeCompare(b.name))
  // default selection: first driver in the current list
  const current = rows.find(d => d.id === sel) ?? rows[0]

  const tabs: { value: Tab; label: string }[] = [
    { value: 'all', label: 'All' }, { value: 'Available', label: 'Available' }, { value: 'OnTrip', label: 'On trip' }, { value: 'OffDuty', label: 'Off duty' },
  ]

  return (
    <>
      <PageTitle eyebrow="Fleet · Drivers" title="Drivers"
        sub={<>Safety scores, active trips, and licence status. {dataSource.current === 'api' && <SampleBadge />}{' '}<SourceTag svc="driver" path="/api/v1/drivers" also={['trip']} /></>}
        actions={<button type="button" onClick={() => setAddOpen(true)} className={btnPrimary}><IconPlus className="size-4" />Add driver</button>} />
      <AddDriverModal open={addOpen} onClose={() => setAddOpen(false)} />

      <section className="mb-3 flex flex-wrap items-center gap-2 rounded-[var(--radius-card)] bg-card p-2.5">
        <Segmented value={tab} onChange={setTab} className="bg-canvas"
          options={tabs.map(t => ({ value: t.value, label: <>{t.label} <span className="font-mono text-[11px] opacity-60">{count(t.value)}</span></> }))} />
        <select value={sort} onChange={e => setSort(e.target.value as Sort)} aria-label="Sort drivers"
          className="h-10 rounded-full bg-canvas px-4 text-[13px] font-medium outline-none">
          <option value="risk">Riskiest first</option><option value="trips">Most trips</option><option value="name">A–Z</option>
        </select>
        <SearchBox value={q} onChange={setQ} placeholder="Name, driver ID, license or phone" className="ml-auto w-full bg-canvas sm:w-[300px]" />
      </section>

      <div className="grid grid-cols-1 items-start gap-3 lg:grid-cols-[minmax(0,1fr)_320px] xl:grid-cols-[minmax(0,1fr)_360px]">
        <div>
          {/* columns follow the space left next to the panel, not the window */}
          <div className="@container">
            <div className="grid grid-cols-1 gap-3 @min-[440px]:grid-cols-2 @min-[720px]:grid-cols-3">
              {rows.map(d => <DriverCard key={d.id} d={d} active={d.id === current?.id} onClick={() => setSel(d.id)} />)}
            </div>
          </div>
          {!rows.length && <Card><p className="py-10 text-center text-[13px] text-ink-2">No drivers match.</p></Card>}
          <p className="mt-3 px-1 font-mono text-[11px] text-ink-2">Showing {rows.length} of {drivers.length}</p>
        </div>
        {current && <DriverPanel key={current.id} d={current} />}
      </div>
    </>
  )
}
