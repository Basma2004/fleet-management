import { useState } from 'react'
import type { FuelDay } from '../../data/types'
import { fmt } from '../../lib/cn'

/** Grouped columns: consumed (ink) vs DS-expected (chart-2). One y-axis, 4px rounded caps, ≤24px bars. */
export function FuelBars({ data }: { data: FuelDay[] }) {
  const [hover, setHover] = useState<number | null>(null)
  const W = 560, H = 230, padL = 36, padB = 26, padT = 12
  const max = 600
  const ticks = [0, 200, 400, 600]
  const band = (W - padL) / data.length
  const bw = Math.min(18, band / 3.4)
  const y = (v: number) => padT + (H - padT - padB) * (1 - v / max)
  const bar = (x: number, v: number, fill: string) => {
    const top = y(v), bottom = y(0), r = 4
    return <path d={`M${x},${bottom} V${top + r} q0,-${r} ${r},-${r} h${bw - 2 * r} q${r},0 ${r},${r} V${bottom} Z`} fill={fill} />
  }

  return (
    <div className="relative">
      <svg viewBox={`0 0 ${W} ${H}`} className="w-full" role="img" aria-label="Fuel consumed vs expected per day, this week">
        {ticks.map(t => (
          <g key={t}>
            <line x1={padL} x2={W} y1={y(t)} y2={y(t)} stroke="#EEF0F3" />
            <text x={padL - 8} y={y(t) + 4} textAnchor="end" className="fill-ink-3 font-mono text-[10px]">{t}</text>
          </g>
        ))}
        {data.map((d, i) => {
          const cx = padL + band * i + band / 2
          const over = (d.consumedL - d.expectedL) / d.expectedL
          return (
            <g key={d.day} onMouseEnter={() => setHover(i)} onMouseLeave={() => setHover(null)}>
              <rect x={padL + band * i} y={padT} width={band} height={H - padT - padB} fill={hover === i ? '#F6F7F9' : 'transparent'} rx={10} />
              {bar(cx - bw - 1, d.consumedL, '#141517')}
              {bar(cx + 1, d.expectedL, '#D5DCE4')}
              {over > 0.08 && (
                <g>
                  <rect x={cx - 22} y={y(d.consumedL) - 24} width={44} height={18} rx={9} fill="#FDECEC" />
                  <text x={cx} y={y(d.consumedL) - 11.5} textAnchor="middle" className="num fill-[#B42318] text-[10px] font-semibold">+{Math.round(over * 100)}%</text>
                </g>
              )}
              <text x={cx} y={H - 8} textAnchor="middle" className="fill-ink-2 font-mono text-[10.5px]">{d.day}</text>
            </g>
          )
        })}
      </svg>
      {hover !== null && (
        <div
          className="pointer-events-none absolute top-2 rounded-xl bg-ink px-3 py-2 text-xs text-white shadow-lg"
          style={{ left: `${((padL + (560 - padL) / data.length * (hover + 0.5)) / 560) * 100}%`, transform: 'translateX(-50%)' }}
        >
          <p className="mb-1 font-semibold">{data[hover].day}</p>
          <p className="num flex items-center gap-2"><span className="size-2 rounded-sm bg-white" />Consumed {fmt(data[hover].consumedL)} L</p>
          <p className="num flex items-center gap-2 text-white/70"><span className="size-2 rounded-sm bg-chart-2" />Expected {fmt(data[hover].expectedL)} L</p>
        </div>
      )}
    </div>
  )
}
