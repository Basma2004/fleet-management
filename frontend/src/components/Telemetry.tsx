import { Link } from 'react-router-dom'
import { cn, fmt } from '../lib/cn'
import { dataSource, driverById, vehicleById } from '../data/mock'
import { IconArrow, IconBattery, IconBolt, IconFuel, IconSignalOff, IconThermo, type Icon } from './ui/icons'

/* ---------- telemetry panel: speed arc + RPM segments + readings ---------- */
function SpeedArc({ value, limit = 90, max = 160 }: { value: number; limit?: number; max?: number }) {
  const r = 78, cx = 100, cy = 92
  const pt = (v: number) => {
    const a = Math.PI * (1 - Math.min(v, max) / max)
    return [cx + r * Math.cos(a), cy - r * Math.sin(a)]
  }
  const arc = (from: number, to: number) => {
    const [x1, y1] = pt(from), [x2, y2] = pt(to)
    return `M${x1},${y1} A${r},${r} 0 0 1 ${x2},${y2}`
  }
  const over = value > limit
  const [lx, ly] = pt(limit)
  return (
    <svg viewBox="0 0 200 104" className="w-full" role="img" aria-label={`Speed ${value} km/h, limit ${limit}`}>
      <path d={arc(0, max)} stroke="rgba(255,255,255,.10)" strokeWidth="10" fill="none" strokeLinecap="round" />
      <path d={arc(0, Math.min(value, limit))} stroke="#5ED3D1" strokeWidth="10" fill="none" strokeLinecap="round" />
      {over && <path d={arc(limit, value)} stroke="#EF4444" strokeWidth="10" fill="none" strokeLinecap="round" />}
      <circle cx={lx} cy={ly} r="3" fill="#fff" />
      <text x={lx + (lx > cx ? 8 : -8)} y={ly - 6} textAnchor={lx > cx ? 'start' : 'end'} className="fill-white/50 font-mono text-[8px]">{limit}</text>
      <text x={cx} y={cy - 8} textAnchor="middle" className="fill-white font-mono text-[40px] font-semibold">{value}</text>
      <text x={cx} y={cy + 8} textAnchor="middle" className="fill-white/50 font-mono text-[9px] tracking-widest">KM/H</text>
    </svg>
  )
}

function Reading({ icon: Icon, label, value, unit, warn }: { icon: Icon; label: string; value: string; unit: string; warn?: boolean }) {
  return (
    <div className="rounded-xl bg-white/[0.06] px-3 py-2.5">
      <p className="flex items-center gap-1.5 font-mono text-[9.5px] uppercase tracking-wider text-white/50"><Icon className="size-3" />{label}</p>
      <p className="mt-1 flex items-baseline gap-1 font-mono">
        <span className={cn('text-[17px] font-semibold', warn && 'text-warn')}>{value}</span>
        <span className="text-[10px] text-white/50">{unit}</span>
      </p>
    </div>
  )
}

export function Telemetry({ id, compact, fluid }: { id: string; compact?: boolean; fluid?: boolean }) {
  const v = vehicleById(id)
  const d = driverById(v.driverId)
  const o = v.obd
  const live = v.status !== 'offline'
  return (
    <div className={cn('flex w-full flex-col rounded-[18px] bg-ink p-4 text-white', !fluid && 'lg:w-[290px]')}>
      <div className="flex items-start justify-between">
        <div>
          <p className="font-mono text-[18px] font-semibold tracking-tight">{v.plate}</p>
          <p className="text-[12px] text-white/55">{v.model} · {d ? d.name : 'No driver'}</p>
        </div>
        <span className={cn('flex shrink-0 items-center gap-1.5 whitespace-nowrap rounded-full px-2.5 py-0.5 font-mono text-[10px] font-semibold',
          live ? 'bg-mint/15 text-mint' : 'bg-white/10 text-white/60')}>
          {live
            ? <><span className="size-1.5 rounded-full bg-mint" />{dataSource.current === 'api' ? 'GPS' : 'LIVE'}</>
            : <><IconSignalOff className="size-3" />OFFLINE</>}
        </span>
      </div>

      <div className="mt-2"><SpeedArc value={o.speedKmh} /></div>

      <div>
        <div className="flex justify-between font-mono text-[10px] text-white/50"><span>RPM</span><span>{fmt(o.rpm)}</span></div>
        <div className="mt-1.5 flex gap-[3px]">
          {Array.from({ length: 30 }, (_, i) => {
            const on = i < Math.round((o.rpm / 6000) * 30)
            return <span key={i} className={cn('h-2.5 flex-1 rounded-[1.5px]', on ? (i >= 20 ? 'bg-danger' : 'bg-white') : 'bg-white/10')} />
          })}
        </div>
      </div>

      <div className="mt-3 grid grid-cols-2 gap-2">
        <Reading icon={IconThermo} label="Coolant" value={String(o.coolantC)} unit="°C" warn={o.coolantC > 95} />
        <Reading icon={IconFuel} label="Fuel" value={String(o.fuelLevelPct)} unit="%" warn={o.fuelLevelPct < 20} />
        <Reading icon={IconBolt} label="Load" value={String(o.engineLoadPct)} unit="%" />
        <Reading icon={IconBattery} label="Battery" value={o.batteryV.toFixed(1)} unit="V" />
      </div>

      <div className="mt-3 flex items-center justify-between border-t border-white/10 pt-3 font-mono text-[10.5px]">
        {dataSource.current === 'api' && <span className="rounded bg-white/10 px-1.5 py-0.5 text-[9.5px] text-white/70" title="RPM, coolant, fuel, load, battery and DTC are sample values">SAMPLE</span>}
        <span className="text-white/55">DTC {o.dtc.length ? <span className="font-semibold text-warn">{o.dtc.join(' ')}</span> : <span className="text-white/85">NONE</span>}</span>
        <span className="text-white/55">{live ? '3 S AGO' : '95 M AGO'}</span>
      </div>
      {!compact && (
        <Link to={`/vehicles/${v.id}`} className="mt-3 flex items-center justify-center gap-1.5 rounded-full bg-white py-2.5 text-[13px] font-medium text-ink">
          Open vehicle <IconArrow className="size-3.5" />
        </Link>
      )}
    </div>
  )
}

