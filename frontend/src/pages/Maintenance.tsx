import { useFleet } from '../api/DataProvider'
import { SeverityTag } from '../components/ui/Badges'
import { Card, CardHeader } from '../components/ui/Card'
import { IconPlus } from '../components/ui/icons'
import { KpiStrip, Meter, PageTitle, btnPrimary, td, th, tr } from '../components/ui/Page'
import { dtcEvents, maintenanceRecords, minutesSince, NOW, vehicleById, vehicles } from '../data/mock'
import { cn, dateShort, fmt, timeAgo } from '../lib/cn'

export default function Maintenance() {
  useFleet() // re-render on every data refresh (live API or demo)
  const upcoming = vehicles
    .map(v => ({ v, left: v.serviceIntervalKm - (v.obd.odometerKm - v.lastServiceKm) }))
    .sort((a, b) => a.left - b.left).slice(0, 6)
  const recent = maintenanceRecords.filter(r => NOW.getTime() - new Date(r.serviceDate).getTime() <= 30 * 86400000)
  const spend = recent.reduce((s, r) => s + r.cost, 0)

  return (
    <>
      <PageTitle eyebrow="Fleet · Maintenance" title="Maintenance"
        sub="Active ECU faults and odometer service intervals."
        actions={<button className={btnPrimary}><IconPlus className="size-4" />Log service</button>} />
      <KpiStrip items={[
        { label: 'Active fault codes', value: String(dtcEvents.length), note: `${dtcEvents.filter(d => d.severity === 'high').length} high severity` },
        { label: 'Service due ≤1,500 km', value: String(upcoming.filter(u => u.left <= 1500).length), note: 'book this week' },
        { label: 'In the workshop', value: String(vehicles.filter(v => v.lifecycle === 'maintenance').length), note: 'vehicles' },
        { label: 'Spend, last 30 days', value: fmt(spend), unit: 'EGP', note: `${recent.length} jobs` },
      ]} />

      <div className="mt-3 grid grid-cols-1 gap-3 xl:grid-cols-12">
        <Card className="xl:col-span-7">
          <CardHeader eyebrow="DTC · live from OBD-II" title="Active fault codes" />
          <ul className="divide-y divide-line">
            {dtcEvents.map(d => {
              const v = vehicleById(d.vehicleId)
              return (
                <li key={d.code + d.vehicleId} className="grid grid-cols-[76px_1fr_auto] items-center gap-4 py-3.5">
                  <span className="rounded-xl bg-ink px-2 py-2 text-center font-mono text-[14px] font-semibold text-white">{d.code}</span>
                  <div className="min-w-0">
                    <p className="flex items-center gap-2 text-[14px] font-semibold">{d.description} <SeverityTag severity={d.severity} /></p>
                    <p className="mt-0.5 text-[12px] text-ink-2"><span className="font-mono font-semibold text-ink">{v.plate}</span> · {v.make} {v.model} · since {timeAgo(minutesSince(d.since))}</p>
                  </div>
                  <button className="rounded-full border border-line px-3 py-1.5 text-[12px] font-medium hover:bg-canvas">Create job</button>
                </li>
              )
            })}
          </ul>
        </Card>

        <Card className="xl:col-span-5">
          <CardHeader eyebrow="Every 10,000 km" title="Service due next" />
          <ul className="space-y-3.5">
            {upcoming.map(({ v, left }) => (
              <li key={v.id}>
                <div className="mb-1.5 flex items-baseline justify-between text-[13px]">
                  <span><span className="font-mono font-semibold">{v.plate}</span> <span className="text-ink-2">· {v.make} {v.model}</span></span>
                  <span className={cn('font-mono text-[12px]', left <= 1500 ? 'font-semibold text-[#B42318]' : 'text-ink-2')}>{left > 0 ? `${fmt(left)} km left` : `${fmt(-left)} km over`}</span>
                </div>
                <Meter value={v.serviceIntervalKm - left} max={v.serviceIntervalKm} />
              </li>
            ))}
          </ul>
        </Card>
      </div>

      <Card className="mt-3">
        <CardHeader eyebrow="History" title="Service records" />
        <div className="overflow-x-auto">
          <table className="w-full text-[13px]">
            <thead><tr className="border-b border-line">
              <th className={th}>Date</th><th className={th}>Vehicle</th><th className={th}>Service</th><th className={th}>Notes</th><th className={cn(th, 'text-right')}>Cost</th>
            </tr></thead>
            <tbody>
              {maintenanceRecords.map(r => (
                <tr key={r.id} className={tr}>
                  <td className={cn(td, 'font-mono text-[12px] text-ink-2')}>{dateShort(r.serviceDate)}</td>
                  <td className={cn(td, 'font-mono font-semibold')}>{vehicleById(r.vehicleId).plate}</td>
                  <td className={td}>{r.serviceType}</td>
                  <td className={cn(td, 'text-ink-2')}>{r.notes || '—'}</td>
                  <td className={cn(td, 'text-right font-mono')}>{fmt(r.cost)} EGP</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </Card>
    </>
  )
}
