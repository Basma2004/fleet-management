import { useFleet } from '../api/DataProvider'
import { SourceTag } from '../components/Provenance'
import { useState } from 'react'
import { Link } from 'react-router-dom'
import { VehicleArt } from '../components/art/VehicleArt'
import { AddVehicleModal } from '../components/modals/AddEntityModals'
import { StatusPill, statusDot, statusLabel } from '../components/ui/Badges'
import { IconPlus } from '../components/ui/icons'
import { SearchBox, btnPrimary } from '../components/ui/Page'
import { driverById, tripByVehicle, vehicles } from '../data/mock'
import type { MotionStatus, Vehicle } from '../data/types'
import { clock, cn, fmt } from '../lib/cn'

type F = MotionStatus | 'all'

/* Each card opens the vehicle's detail page (/vehicles/:id). */
function VehicleCard({ v }: { v: Vehicle }) {
  const t = tripByVehicle(v.id)
  const d = driverById(v.driverId)
  const left = v.serviceIntervalKm - (v.obd.odometerKm - v.lastServiceKm)
  return (
    <Link to={`/vehicles/${v.id}`} aria-label={`Open ${v.plate} details`}
      className="group relative flex h-[222px] flex-col overflow-hidden rounded-[var(--radius-card)] border border-line/70 bg-card p-4 text-left transition hover:border-ink focus-visible:border-ink focus-visible:outline-none">
      <div className="flex items-start justify-between gap-2">
        <span className="num font-mono text-[17px] font-semibold tracking-tight">{v.plate}</span>
        <StatusPill status={v.status} />
      </div>
      <p className="text-[12px] text-ink-2">{v.make} {v.model} · {v.year}</p>

      <dl className="mt-3 max-w-[56%] space-y-2 text-[12px]">
        <div><dt className="text-[10.5px] text-ink-3">{t ? 'Destination' : 'Location'}</dt>
          <dd className="truncate font-medium">{t ? t.destination.name : v.status === 'offline' ? 'No signal' : 'Depot'}</dd></div>
        <div><dt className="text-[10.5px] text-ink-3">{t ? 'ETA' : 'Next service'}</dt>
          <dd className={cn('num font-mono', !t && left < 1500 && 'font-semibold text-[#A62224]')}>{t ? (t.eta ? clock(t.eta) : '—') : left > 0 ? `${fmt(left)} km` : `${fmt(-left)} km over`}</dd></div>
        <div><dt className="text-[10.5px] text-ink-3">Driver · Fuel</dt>
          <dd className="truncate">{d?.name ?? 'Unassigned'} <span className="num font-mono text-ink-2">· {v.obd.fuelLevelPct}%</span></dd></div>
      </dl>

      <VehicleArt type={v.type} className="pointer-events-none absolute bottom-3 right-5 w-[48%] transition-transform group-hover:-translate-x-1" />
    </Link>
  )
}

export default function Vehicles() {
  useFleet() // re-render on every data refresh (live API or demo)
  const [f, setF] = useState<F>('all')
  const [q, setQ] = useState('')
  const [addOpen, setAddOpen] = useState(false)
  const count = (s: F) => (s === 'all' ? vehicles.length : vehicles.filter(v => v.status === s).length)
  const rows = vehicles.filter(v =>
    (f === 'all' || v.status === f) &&
    (!q || `${v.plate} ${v.vin} ${v.make} ${v.model} ${driverById(v.driverId)?.name ?? ''}`.toLowerCase().includes(q.toLowerCase())))

  return (
    <>
      <div className="mb-4 flex flex-wrap items-end justify-between gap-3">
        <div>
          <p className="eyebrow">Fleet · {vehicles.length} vehicles</p>
          <h1 className="mt-2 text-[30px] font-semibold tracking-[-0.02em]">Vehicles</h1>
          <SourceTag svc="vehicle" path="/api/v1/vehicles" also={['gps', 'trip']} />
        </div>
        <div className="flex items-center gap-2">
          <SearchBox value={q} onChange={setQ} placeholder="Plate, VIN, driver…" className="w-[260px]" />
          <button type="button" onClick={() => setAddOpen(true)} className={btnPrimary}><IconPlus className="size-4" />Add vehicle</button>
        </div>
      </div>
      <AddVehicleModal open={addOpen} onClose={() => setAddOpen(false)} />

      <div className="mb-4 flex flex-wrap items-baseline gap-x-6 gap-y-2">
        {(['all', 'moving', 'idle', 'parked', 'offline'] as F[]).map(s => (
          <button key={s} onClick={() => setF(s)} className={cn('flex items-baseline gap-1.5 text-[17px] transition-colors', f === s ? 'font-semibold text-ink' : 'text-ink-3 hover:text-ink-2')}>
            {s !== 'all' && <span className={cn('size-2 self-center rounded-full', statusDot(s))} />}
            {s === 'all' ? 'All' : statusLabel(s)}
            <span className={cn('rounded-md px-1.5 font-mono text-[11px]', f === s ? 'bg-ink text-white' : 'bg-card text-ink-2')}>{count(s)}</span>
          </button>
        ))}
      </div>

      <div className="grid content-start gap-3 sm:grid-cols-2 xl:grid-cols-3 2xl:grid-cols-4">
        {rows.map(v => <VehicleCard key={v.id} v={v} />)}
        {!rows.length && <p className="col-span-full py-16 text-center text-[13px] text-ink-2">No vehicles match.</p>}
      </div>
    </>
  )
}
