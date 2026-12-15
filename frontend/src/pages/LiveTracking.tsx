import { useFleet } from '../api/DataProvider'
import { SourceTag } from '../components/Provenance'
import { useMemo, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { FleetMap } from '../components/FleetMap'
import { isOpen } from '../components/alertMeta'
import { statusLabel } from '../components/ui/Badges'
import { Card } from '../components/ui/Card'
import { IconArrow, IconBattery, IconBolt, IconFuel, IconGauge, IconThermo, IconTruck, IconWarn } from '../components/ui/icons'
import { SearchBox } from '../components/ui/Page'
import { alerts, driverById, minutesSince, tripByVehicle, vehicles } from '../data/mock'
import type { Trip, Vehicle } from '../data/types'
import { clock, cn, fmt } from '../lib/cn'
import { Avatar } from '../components/ui/Avatar'

type Tab = 'transit' | 'stopped' | 'all'

/* Origin ●──────🚚- - - - -■ Destination, with the truck at trip progress. */
export function RouteProgress({ trip, dark }: { trip: Trip; dark?: boolean }) {
  return (
    <div className="relative flex h-5 items-center">
      <span className={cn('size-2.5 shrink-0 rounded-full', dark ? 'bg-white' : 'bg-ink')} />
      <span className="relative mx-1 h-[2px] flex-1">
        <span className={cn('absolute inset-y-0 left-0 rounded-full', dark ? 'bg-white' : 'bg-ink')} style={{ width: `${trip.progress * 100}%` }} />
        <span className={cn('absolute inset-y-0 right-0 border-t-2 border-dotted', dark ? 'border-white/35' : 'border-ink-3')} style={{ left: `${trip.progress * 100}%` }} />
        <span className={cn('absolute top-1/2 grid size-6 -translate-x-1/2 -translate-y-1/2 place-items-center rounded-full',
          dark ? 'bg-mint text-ink' : 'bg-ink text-white')} style={{ left: `${trip.progress * 100}%` }}>
          <IconTruck className="size-3.5" />
        </span>
      </span>
      <span className={cn('size-2.5 shrink-0 rounded-[3px] border-2', dark ? 'border-white' : 'border-ink')} />
    </div>
  )
}

function TripCard({ v, active, onClick, hasAlert }: { v: Vehicle; active: boolean; onClick: () => void; hasAlert: boolean }) {
  const t = tripByVehicle(v.id)
  const d = driverById(v.driverId)
  return (
    <button onClick={onClick}
      className={cn('w-full rounded-[20px] border p-4 text-left transition-colors',
        active ? 'border-ink bg-ink text-white' : 'border-line bg-card hover:border-ink-3')}>
      <div className="flex items-center justify-between gap-2">
        <span className="flex items-center gap-2">
          <span className="font-mono text-[14px] font-semibold">{v.plate}</span>
          {hasAlert && <span className="size-1.5 rounded-full bg-danger" title="Open alert" />}
        </span>
        <span className={cn('rounded-full px-2 py-0.5 text-[11px] font-medium',
          v.status === 'moving' ? (active ? 'bg-mint text-ink' : 'bg-mint-soft text-mint-ink') : v.status === 'idle' ? 'bg-warn-soft text-[#8F5500]' : active ? 'bg-white/15' : 'bg-canvas text-ink-2')}>
          {statusLabel(v.status)}
        </span>
      </div>
      <p className={cn('text-[11.5px]', active ? 'text-white/55' : 'text-ink-2')}>{v.make} {v.model} · {t ? `Trip ${t.id}` : 'No active trip'}</p>

      {t ? (
        <>
          <div className="mt-3"><RouteProgress trip={t} dark={active} /></div>
          <div className={cn('mt-1.5 grid grid-cols-2 gap-2 text-[11.5px]', active ? 'text-white/60' : 'text-ink-2')}>
            <span className="truncate"><span className={cn('font-medium', active ? 'text-white' : 'text-ink')}>{t.origin.name}</span><br /><span className="font-mono">{clock(t.actualStart!)}</span></span>
            <span className="truncate text-right"><span className={cn('font-medium', active ? 'text-white' : 'text-ink')}>{t.destination.name}</span><br /><span className="font-mono">{t.eta ? `ETA ${clock(t.eta)}` : 'Waiting'}</span></span>
          </div>
        </>
      ) : (
        <p className={cn('mt-3 rounded-xl px-3 py-2 text-[12px]', active ? 'bg-white/10 text-white/70' : 'bg-canvas text-ink-2')}>
          {v.status === 'offline' ? 'No OBD data for 95 min' : `${statusLabel(v.status)} at depot · fuel ${v.obd.fuelLevelPct}%`}
        </p>
      )}

      <div className={cn('mt-3 flex items-center gap-2.5 border-t pt-3', active ? 'border-white/10' : 'border-line')}>
        <Avatar driver={d} className="size-7 text-[10.5px]" fallbackClass={active ? 'bg-white text-ink' : 'bg-canvas'} />
        <span className="min-w-0 flex-1">
          <span className="block truncate text-[12.5px] font-medium">{d?.name ?? 'No driver'}</span>
          <span className={cn('block text-[10.5px]', active ? 'text-white/50' : 'text-ink-3')}>Driver{d && ` · risk ${d.riskScore}`}</span>
        </span>
        <span className="text-right font-mono">
          <span className="block text-[14px] font-semibold leading-none">{v.status === 'offline' ? '—' : v.obd.speedKmh}</span>
          <span className={cn('text-[9.5px]', active ? 'text-white/50' : 'text-ink-3')}>KM/H</span>
        </span>
      </div>
    </button>
  )
}

function InfoPanel({ v }: { v: Vehicle }) {
  const [tab, setTab] = useState<'trip' | 'obd' | 'driver'>('trip')
  const t = tripByVehicle(v.id)
  const d = driverById(v.driverId)
  const o = v.obd
  const live = v.status !== 'offline'
  return (
    <div className="absolute left-3 top-3 z-[500] w-[330px] rounded-[20px] bg-white p-4 shadow-[0_8px_30px_rgba(0,0,0,.12)]">
      <div className="flex items-center justify-between">
        <div>
          <p className="font-mono text-[16px] font-semibold">{v.plate}</p>
          <p className="text-[11.5px] text-ink-2">{v.make} {v.model} · {v.type}</p>
        </div>
        <Link to={`/vehicles/${v.id}`} className="grid size-8 place-items-center rounded-full border border-line hover:bg-canvas" aria-label="Open vehicle"><IconArrow className="size-3.5" /></Link>
      </div>
      <div className="mt-3 grid grid-cols-3 gap-1 rounded-full bg-canvas p-1">
        {([['trip', 'Trip'], ['obd', 'Live OBD'], ['driver', 'Driver']] as const).map(([k, l]) => (
          <button key={k} onClick={() => setTab(k)} className={cn('rounded-full py-1.5 text-[12px] font-medium', tab === k ? 'bg-ink text-white' : 'text-ink-2')}>{l}</button>
        ))}
      </div>

      {tab === 'trip' && (t ? (
        <div className="mt-3 text-[12.5px]">
          <div className="flex items-baseline justify-between">
            <span className="font-mono text-[11px] text-ink-2">TRIP {t.id}</span>
            <span className="font-mono text-[11px]"><span className="font-semibold">{Math.round(t.progress * t.distanceKm)}</span> / {t.distanceKm} km</span>
          </div>
          <div className="mt-2"><RouteProgress trip={t} /></div>
          <ol className="mt-3 space-y-2.5">
            {t.stops.map((s, i) => (
              <li key={i} className="grid grid-cols-[14px_1fr_auto] items-start gap-2">
                <span className={cn('mt-1 size-2.5 rounded-full border-2', s.done ? 'border-ink bg-ink' : 'border-ink-3 bg-white')} />
                <span className={cn(!s.done && 'text-ink-2')}>{s.name}</span>
                <span className="font-mono text-[11px] text-ink-2">{s.done ? clock(s.at) : `~${clock(s.at)}`}</span>
              </li>
            ))}
          </ol>
          <dl className="mt-3 grid grid-cols-2 gap-px overflow-hidden rounded-xl bg-line">
            {[['Cargo', t.cargo], ['Started', `${clock(t.actualStart!)} · ${minutesSince(t.actualStart!)} min ago`], ['From', t.origin.address], ['To', t.destination.address]].map(([k, val]) => (
              <div key={k} className="bg-white px-2.5 py-2"><dt className="text-[10.5px] text-ink-2">{k}</dt><dd className="mt-0.5 text-[12px] leading-snug">{val}</dd></div>
            ))}
          </dl>
        </div>
      ) : <p className="mt-4 rounded-xl bg-canvas px-3 py-3 text-[12.5px] text-ink-2">No trip in progress for this vehicle.</p>)}

      {tab === 'obd' && (
        <div className="mt-3">
          <div className="grid grid-cols-3 gap-2">
            {[
              [IconGauge, 'Speed', live ? o.speedKmh : '—', 'km/h', o.speedKmh > 90],
              [IconBolt, 'RPM', live ? fmt(o.rpm) : '—', '', o.rpm > 3800],
              [IconThermo, 'Coolant', o.coolantC, '°C', o.coolantC > 95],
              [IconFuel, 'Fuel', o.fuelLevelPct, '%', o.fuelLevelPct < 20],
              [IconBattery, 'Battery', o.batteryV.toFixed(1), 'V', o.batteryV < 12],
              [IconBolt, 'Load', o.engineLoadPct, '%', false],
            ].map(([Icon, k, val, u, warn]) => {
              const I = Icon as typeof IconGauge
              return (
                <div key={k as string} className={cn('rounded-xl px-2.5 py-2', !!warn ? 'bg-danger-soft' : 'bg-canvas')}>
                  <p className="flex items-center gap-1 font-mono text-[9.5px] uppercase tracking-wider text-ink-2"><I className="size-3" />{k as string}</p>
                  <p className={cn('mt-0.5 font-mono text-[15px] font-semibold', !!warn && 'text-[#B42318]')}>{val as string}<span className="ml-0.5 text-[10px] font-normal text-ink-2">{u as string}</span></p>
                </div>
              )
            })}
          </div>
          <p className="mt-3 flex items-center justify-between font-mono text-[11px] text-ink-2">
            <span>DTC {o.dtc.length ? <span className="font-semibold text-[#B45309]">{o.dtc.join(' ')}</span> : 'NONE'}</span>
            <span>{live ? 'SYNC 3 S AGO' : 'NO SIGNAL'}</span>
          </p>
        </div>
      )}

      {tab === 'driver' && (d ? (
        <div className="mt-3 text-[12.5px]">
          <div className="flex items-center gap-3">
            <Avatar driver={d} className="size-10 text-[12px]" />
            <div className="flex-1"><p className="font-semibold">{d.name}</p><p className="font-mono text-[11px] text-ink-2">{d.phone}</p></div>
            <div className="text-right"><p className="text-[22px] font-semibold leading-none">{d.riskScore}</p><p className="text-[10.5px] text-ink-2">risk score</p></div>
          </div>
          <div className="mt-3 grid grid-cols-3 gap-2 text-center">
            {[['Overspeed', d.events.overspeed], ['Harsh brake', d.events.harshBraking], ['High RPM', d.events.highRpm]].map(([k, n]) => (
              <div key={k} className="rounded-xl bg-canvas py-2"><p className="font-mono text-[15px] font-semibold">{n}</p><p className="text-[10.5px] text-ink-2">{k}</p></div>
            ))}
          </div>
          <a href={`tel:${d.phone.replace(/\s/g, '')}`} className="mt-3 flex h-9 items-center justify-center rounded-full bg-ink text-[12.5px] font-medium text-white">Call {d.name.split(' ')[0]}</a>
        </div>
      ) : <p className="mt-4 rounded-xl bg-canvas px-3 py-3 text-[12.5px] text-ink-2">No driver assigned.</p>)}
    </div>
  )
}

export default function LiveTracking() {
  const { version } = useFleet() // re-render on every data refresh (live API or demo)
  // /live?v=<vehicleId> opens with that vehicle selected (used by the vehicle detail page)
  const [params] = useSearchParams()
  const initial = vehicles.find(v => v.id === params.get('v'))?.id ?? vehicles[0]?.id ?? ''
  const [sel, setSel] = useState(initial)
  const [tab, setTab] = useState<Tab>(tripByVehicle(initial) ? 'transit' : 'all')
  const [q, setQ] = useState('')
  const [sat, setSat] = useState(false)
  const alertIds = useMemo(() => new Set(alerts.filter(isOpen).map(a => a.vehicleId)), [version])
  const inTransit = vehicles.filter(v => tripByVehicle(v.id))
  const stopped = vehicles.filter(v => !tripByVehicle(v.id))
  const base = tab === 'transit' ? inTransit : tab === 'stopped' ? stopped : vehicles
  const list = base.filter(v => !q || `${v.plate} ${v.make} ${v.model} ${driverById(v.driverId)?.name ?? ''} ${tripByVehicle(v.id)?.id ?? ''}`.toLowerCase().includes(q.toLowerCase()))
  // data source can change under us (demo ids v1… ↔ backend GUIDs): fall back to the first vehicle
  const selected = vehicles.find(v => v.id === sel) ?? list[0] ?? vehicles[0]
  const selId = selected?.id ?? ''
  const offline = vehicles.filter(v => v.status === 'offline').length

  return (
    <div className="grid h-[calc(100vh-88px)] min-h-[660px] grid-cols-1 gap-3 lg:grid-cols-[340px_minmax(0,1fr)]">
      <Card className="flex min-h-0 flex-col p-4">
        <p className="eyebrow">Live · GPS + OBD-II</p>
        <h1 className="mt-1 text-[22px] font-semibold tracking-tight">Tracking</h1>
        <SourceTag svc="gps" path="/api/v1/vehicles/{id}/location + /track" also={['trip']} className="mt-1" />
        <SearchBox value={q} onChange={setQ} placeholder="Plate, driver or trip #" className="mt-3 bg-canvas" />
        <div className="mt-2 grid grid-cols-3 gap-1 rounded-full bg-canvas p-1">
          {([['transit', 'In transit', inTransit.length], ['stopped', 'Stopped', stopped.length], ['all', 'All', vehicles.length]] as const).map(([k, l, n]) => (
            <button key={k} onClick={() => setTab(k)} className={cn('rounded-full py-1.5 text-[12px] font-medium', tab === k ? 'bg-ink text-white' : 'text-ink-2 hover:text-ink')}>
              {l} <span className="font-mono opacity-60">{n}</span>
            </button>
          ))}
        </div>
        {offline > 0 && tab !== 'transit' && (
          <p className="mt-2 flex items-center gap-1.5 text-[11.5px] text-ink-2"><IconWarn className="size-3.5 text-warn" />{offline} vehicle not sending OBD data</p>
        )}
        <div className="-mx-1 mt-3 min-h-0 flex-1 space-y-2 overflow-y-auto px-1 pb-1">
          {list.map(v => <TripCard key={v.id} v={v} active={v.id === selId} hasAlert={alertIds.has(v.id)} onClick={() => setSel(v.id)} />)}
          {!list.length && <p className="py-10 text-center text-[13px] text-ink-2">No vehicles match.</p>}
        </div>
      </Card>

      <Card className="relative min-h-[520px] overflow-hidden">
        <div className="absolute inset-0"><FleetMap vehicles={vehicles} selected={selId} onSelect={setSel} alertIds={alertIds}
          trip={tripByVehicle(selId)} follow padLeft={380} zoom={11} satellite={sat} /></div>
        {selected && <InfoPanel key={selId} v={selected} />}
        <div className="absolute right-3 top-3 z-[500] flex rounded-full bg-white p-1 shadow-md">
          {[['Map', false], ['Satellite', true]].map(([l, s]) => (
            <button key={l as string} onClick={() => setSat(s as boolean)}
              className={cn('rounded-full px-3.5 py-1.5 text-[12px] font-medium', sat === s ? 'bg-ink text-white' : 'text-ink-2')}>{l as string}</button>
          ))}
        </div>
      </Card>
    </div>
  )
}
