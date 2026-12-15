import { useFleet } from '../api/DataProvider'
import { useState } from 'react'
import { Link } from 'react-router-dom'
import { FuelBars } from '../components/charts/FuelBars'
import { Card, CardHeader } from '../components/ui/Card'
import { IconArrow } from '../components/ui/icons'
import { KpiStrip, PageTitle, Segmented, SampleBadge, td, th, tr } from '../components/ui/Page'
import { alerts, fuelByVehicle, fuelWeek, vehicleById } from '../data/mock'
import { cn, dateShort, fmt } from '../lib/cn'

export default function Fuel() {
  useFleet() // re-render on every data refresh (live API or demo)
  const [sort, setSort] = useState<'ratio' | 'litres'>('ratio')
  const consumed = fuelWeek.reduce((s, d) => s + d.consumedL, 0)
  const expected = fuelWeek.reduce((s, d) => s + d.expectedL, 0)
  const km = fuelByVehicle.reduce((s, r) => s + r.km, 0)
  const losses = alerts.filter(a => a.type === 'possible_fuel_loss')
  const lostL = losses.reduce((s, a) => s + a.parkedDropL, 0)
  const rows = fuelByVehicle.filter(r => r.km > 0)
    .sort((a, b) => sort === 'ratio' ? b.observedLp100 / b.expectedLp100 - a.observedLp100 / a.expectedLp100 : b.litres - a.litres)
  const maxL = Math.max(...rows.map(r => Math.max(r.observedLp100, r.expectedLp100)))

  return (
    <>
      <PageTitle eyebrow="Fleet · Fuel" title="Fuel analytics"
        sub={<>Observed consumption against expected trip baselines. <SampleBadge /></>} />
      <KpiStrip items={[
        { label: 'Used this week', value: fmt(consumed), unit: 'L', delta: `+${(((consumed - expected) / expected) * 100).toFixed(1)}%`, good: false, note: 'vs expected', trend: fuelWeek.map(d => d.consumedL) },
        { label: 'Fleet average', value: ((consumed / km) * 100).toFixed(1), unit: 'L/100 km', note: `${fmt(km)} km driven` },
        { label: 'Possible fuel loss', value: lostL.toFixed(1), unit: 'L', note: `${losses.length} parked-drop alerts` },
        { label: 'Est. cost this week', value: fmt(consumed * 15.75), unit: 'EGP', note: 'at 15.75 EGP/L (92)' },
      ]} />

      <div className="mt-3 grid grid-cols-1 gap-3 xl:grid-cols-12">
        <Card className="xl:col-span-7">
          <CardHeader eyebrow="Daily · litres" title="Consumed vs expected"
            action={<div className="flex gap-4 text-[12px] text-ink-2">
              <span className="flex items-center gap-1.5"><span className="size-2.5 rounded-[3px] bg-ink" />Consumed</span>
              <span className="flex items-center gap-1.5"><span className="size-2.5 rounded-[3px] bg-chart-2" />Expected</span>
            </div>} />
          <FuelBars data={fuelWeek} />
        </Card>

        <Card className="xl:col-span-5">
          <CardHeader eyebrow="Parked fuel drops" title="Possible fuel loss"
            action={<Link to="/alerts" className="flex items-center gap-1 text-[12px] font-medium text-ink-2 hover:text-ink">Alerts <IconArrow className="size-3" /></Link>} />
          <ul className="space-y-2">
            {losses.map(a => (
              <li key={a.alertId} className="grid grid-cols-[1fr_auto] items-center gap-3 rounded-2xl bg-canvas px-4 py-3">
                <div>
                  <p className="font-mono text-[13px] font-semibold">{vehicleById(a.vehicleId).plate}</p>
                  <p className="text-[12px] text-ink-2">{dateShort(a.detectedAt)} · {a.status === 'confirmed' ? 'Confirmed' : a.status === 'dismissed' ? 'Dismissed' : 'Open'}</p>
                </div>
                <p className="text-right"><span className="text-[22px] font-semibold tracking-tight">{a.parkedDropL.toFixed(1)}</span> <span className="font-mono text-[11px] text-ink-2">L</span></p>
              </li>
            ))}
          </ul>
          <p className="mt-4 text-[12px] text-ink-2">Flags fuel drops above 5 L while ignition is off.</p>
        </Card>
      </div>

      <Card className="mt-3">
        <CardHeader eyebrow="Per vehicle · this week" title="Consumption by vehicle"
          action={<Segmented className="bg-canvas" value={sort} onChange={setSort} options={[{ value: 'ratio', label: 'Most over expected' }, { value: 'litres', label: 'Most litres' }]} />} />
        <div className="overflow-x-auto">
          <table className="w-full text-[13px]">
            <thead><tr className="border-b border-line">
              <th className={th}>Vehicle</th><th className={cn(th, 'text-right')}>Distance</th><th className={cn(th, 'text-right')}>Litres</th>
              <th className={cn(th, 'w-[40%]')}>L/100 km · observed vs expected</th><th className={cn(th, 'text-right')}>Ratio</th>
            </tr></thead>
            <tbody>
              {rows.map(r => {
                const v = vehicleById(r.vehicleId)
                const ratio = r.observedLp100 / r.expectedLp100
                return (
                  <tr key={r.vehicleId} className={tr}>
                    <td className={td}><p className="font-mono font-semibold">{v.plate}</p><p className="text-[11.5px] text-ink-2">{v.make} {v.model}</p></td>
                    <td className={cn(td, 'text-right font-mono')}>{fmt(r.km)} km</td>
                    <td className={cn(td, 'text-right font-mono')}>{fmt(r.litres)} L</td>
                    <td className={td}>
                      <div className="space-y-1">
                        <div className="flex items-center gap-2"><span className="h-2.5 rounded-[2px] bg-ink" style={{ width: `${(r.observedLp100 / maxL) * 80}%` }} /><span className="font-mono text-[11px]">{r.observedLp100}</span></div>
                        <div className="flex items-center gap-2"><span className="h-2.5 rounded-[2px] bg-chart-2" style={{ width: `${(r.expectedLp100 / maxL) * 80}%` }} /><span className="font-mono text-[11px] text-ink-2">{r.expectedLp100}</span></div>
                      </div>
                    </td>
                    <td className={cn(td, 'text-right')}>
                      <span className={cn('rounded-md px-1.5 py-0.5 font-mono text-[12px] font-semibold',
                        ratio >= 1.3 ? 'bg-danger-soft text-[#B42318]' : ratio >= 1.1 ? 'bg-warn-soft text-[#B45309]' : ratio < 0.7 ? 'bg-canvas text-ink-2' : 'text-ink')}>
                        {ratio.toFixed(2)}×
                      </span>
                    </td>
                  </tr>
                )
              })}
            </tbody>
          </table>
        </div>
      </Card>
    </>
  )
}
