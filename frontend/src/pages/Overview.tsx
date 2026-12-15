import { useFleet } from '../api/DataProvider'
import { useMemo, useState } from 'react'
import { Link } from 'react-router-dom'
import { Card, CardHeader } from '../components/ui/Card'
import { SeverityTag, StatusPill, statusDot, statusLabel } from '../components/ui/Badges'
import { IconArrow, IconChevron, IconDownload, IconMaintenance, IconPlus, IconWarn } from '../components/ui/icons'
import { KpiStrip, SampleBadge } from '../components/ui/Page'
import { FuelBars } from '../components/charts/FuelBars'
import { StatusBar } from '../components/charts/StatusBar'
import { FleetMap } from '../components/FleetMap'
import { Telemetry } from '../components/Telemetry'
import { alertIcon, alertTitle, isOpen } from '../components/alertMeta'
import { ModelTag, SourceTag } from '../components/Provenance'
import { alerts, dataSource, driverById, drivers, dtcEvents, fleetCounts, fleetTotal, fuelWeek, kpis, kpiTrend, tripByVehicle, vehicleById, vehicles } from '../data/mock'
import type { VehicleStatus } from '../data/types'
import { clock, cn, fmt } from '../lib/cn'
import { useI18n } from '../lib/i18n'
import { Avatar } from '../components/ui/Avatar'
import { AddVehicleModal } from '../components/modals/AddEntityModals'

/* ---------- header: greeting and filters ---------- */
function PageHeader() {
  const { isAr, t } = useI18n()
  const [tf, setTf] = useState('Week')
  const [addOpen, setAddOpen] = useState(false)
  const today = new Date().toLocaleDateString(isAr ? 'ar-EG' : 'en-GB', { timeZone: 'Africa/Cairo', weekday: 'short', day: 'numeric', month: 'short' })
  const hour = new Date().getHours()
  const greetingKey = hour < 12 ? 'Good morning' : hour < 18 ? 'Good afternoon' : 'Good evening'

  return (
    <div className="mb-5 flex flex-wrap items-end justify-between gap-4">
      <div>
        <p className="eyebrow">{today} · {t('Overview')}</p>
        <h1 className="mt-1 text-[28px] font-semibold leading-tight tracking-[-0.02em] text-ink">
          {isAr ? `${t(greetingKey)}، جنة` : `${t(greetingKey)}, Ganna`}
        </h1>
        <p className="mt-1 text-sm text-ink-2">
          {t('Here is your fleet overview for today.')}
        </p>
      </div>
      <div className="flex items-center gap-2">
        <div className="flex h-11 items-center rounded-full bg-card p-1">
          {['Today', 'Week', 'Month'].map(x => (
            <button key={x} onClick={() => setTf(x)}
              className={cn('h-full rounded-full px-4 text-[13px] font-medium', tf === x ? 'bg-ink text-white' : 'text-ink-2 hover:text-ink')}>{t(x)}</button>
          ))}
        </div>
        <button aria-label={t('Export report')} title={t('Export report')} className="grid size-11 place-items-center rounded-full bg-card hover:bg-white/70">
          <IconDownload className="size-4" />
        </button>
        <button type="button" onClick={() => setAddOpen(true)} className="flex h-11 items-center gap-2 rounded-full bg-ink ps-4 pe-5 text-[13px] font-medium text-white hover:bg-ink/90">
          <IconPlus className="size-4" /> {t('Add vehicle')}
        </button>
      </div>
      <AddVehicleModal open={addOpen} onClose={() => setAddOpen(false)} />
    </div>
  )
}

function OverviewKpis() {
  const { t } = useI18n()
  const live = dataSource.current === 'api'
  return (
    <KpiStrip items={[
      live
        ? { label: t('Active vehicles'), value: String(kpis.activeNow), unit: `/${fleetTotal}`, note: `${fleetCounts.moving} ${t('Moving')} · ${fleetCounts.idle} ${t('Idle')}` }
        : { label: t('Active vehicles'), value: String(kpis.activeNow), unit: `/${fleetTotal}`, delta: '+6%', good: true, note: t('vs Fri'), trend: kpiTrend.active },
      live
        ? { label: t('High alerts'), value: String(kpis.openCritical), unit: t('open'), note: `${alerts.filter(isOpen).length}` }
        : { label: t('High alerts'), value: String(kpis.openCritical), unit: t('open'), delta: '+2', good: false, note: t('since 08:00'), trend: kpiTrend.alerts },
      { label: t('Fuel today'), value: fmt(kpis.fuelTodayL), unit: 'L', delta: `+${kpis.fuelVsExpectedPct}%`, good: false, note: live ? t('sample') : t('vs baseline'), trend: kpiTrend.fuel },
      { label: t('Avg risk'), value: String(kpis.avgRisk), unit: '/100', delta: live ? undefined : '−4', good: true, note: live ? t('sample') : t('lower is safer'), trend: kpiTrend.risk },
    ]} />
  )
}

/* ---------- live map ---------- */
function LiveCard({ focusedId, setFocusedId }: { focusedId: string | null; setFocusedId: (id: string | null) => void }) {
  const { version } = useFleet()
  const { t } = useI18n()
  const [sel, setSel] = useState(vehicles[0]?.id ?? '')
  const [f, setF] = useState<VehicleStatus | 'all'>('all')
  const alertIds = useMemo(() => new Set(alerts.filter(isOpen).map(a => a.vehicleId)), [version])
  const shown = vehicles.filter(v => f === 'all' || v.status === f)
  const selId = vehicles.some(v => v.id === sel) ? sel : vehicles[0]?.id ?? '' // ids change when the data source switches
  const activeTrip = focusedId ? tripByVehicle(focusedId) : undefined
  const expanded = Boolean(focusedId)
  const handleSelect = (id: string) => {
    setSel(id)
    setFocusedId(id)
  }

  return (
    <Card className="flex h-full flex-col p-2">
      <div className="flex flex-wrap items-center justify-between gap-2 px-3 pb-2.5 pt-2">
        <div>
          <p className="eyebrow">{t('Live telemetry')}</p>
          <h2 className="mt-0.5 text-[16px] font-semibold tracking-tight">{t('Fleet map')}</h2>
          <SourceTag svc="gps" path="/api/v1/vehicles/{id}/location" also={['vehicle', 'trip']} className="mt-1" />
        </div>
        <div className="flex items-center gap-0.5 rounded-full bg-canvas p-1">
          {(['all', 'moving', 'idle', 'parked', 'offline'] as const).map(x => (
            <button key={x} onClick={() => setF(x)}
              className={cn('flex items-center gap-1.5 rounded-full px-2.5 py-1.5 text-[12px] font-medium',
                f === x ? 'bg-ink text-white' : 'text-ink-2 hover:text-ink')}>
              {x !== 'all' && <span className={cn('size-2 rounded-full', statusDot(x))} />}
              {x === 'all' ? t('All') : t(statusLabel(x))}
              <span className="font-mono opacity-60">{x === 'all' ? fleetTotal : fleetCounts[x]}</span>
            </button>
          ))}
        </div>
      </div>
      <div className="flex flex-1 flex-col gap-2 lg:flex-row">
        <div className={cn('relative flex-1 overflow-hidden rounded-[18px] transition-all duration-300', expanded ? 'min-h-[560px]' : 'min-h-[440px]')}>
          <FleetMap
            vehicles={shown}
            selected={selId}
            onSelect={handleSelect}
            alertIds={alertIds}
            trip={activeTrip}
            follow={expanded}
          />
          {expanded && (
            <button
              type="button"
              onClick={() => setFocusedId(null)}
              className="absolute end-3 top-3 z-[400] rounded-full border border-line/80 bg-white/95 px-3.5 py-1.5 text-[12px] font-medium text-ink shadow-sm backdrop-blur transition-colors hover:bg-canvas"
            >
              {t('Show all')}
            </button>
          )}
        </div>
        {selId && <Telemetry id={selId} />}
      </div>
    </Card>
  )
}

/* ---------- AI alerts: featured top alert + scrollable collapsible queue ---------- */
function AlertsCard() {
  const { t } = useI18n()
  const open = alerts.filter(isOpen)
  const [showQueue, setShowQueue] = useState(true)
  const featured = open[0]
  const rest = open.slice(1)

  return (
    <Card className="flex h-full flex-col">
      <div className="-mt-1 mb-2"><SourceTag svc="fuel" path="/api/v1/fuel/alerts" /></div>
      <CardHeader
        eyebrow={`${t('AI alerts')} · ${open.length} ${t('open')}`}
        title={t('Needs attention')}
        action={
          <Link to="/alerts" className="flex items-center gap-1 text-[12px] font-medium text-ink-2 hover:text-ink">
            {t('All alerts')} <IconArrow className="size-3 rtl:rotate-180" />
          </Link>
        }
      />

      {!featured ? (
        <div className="flex flex-1 items-center justify-center rounded-2xl bg-canvas/60 p-6 text-center text-sm text-ink-2">
          {t('No open alerts right now.')}
        </div>
      ) : (
        <div className="flex flex-1 flex-col gap-3">
          {(() => {
            const v = vehicleById(featured.vehicleId)
            const d = driverById(featured.driverId)
            const Icon = alertIcon(featured)
            const hot = featured.type === 'possible_fuel_loss' || featured.severity === 'high'
            return (
              <div className={cn('rounded-2xl border p-3.5', hot ? 'border-danger/20 bg-danger-soft' : 'border-line/70 bg-canvas/60')}>
                <div className="flex items-start gap-3">
                  <span className={cn('mt-0.5 grid size-8 shrink-0 place-items-center rounded-full', hot ? 'bg-danger text-white' : 'bg-ink text-white')}>
                    <Icon className="size-4" />
                  </span>
                  <div className="min-w-0 flex-1">
                    <div className="flex flex-wrap items-center justify-between gap-1.5">
                      <div className="flex items-center gap-2">
                        <p className="text-[14px] font-semibold text-ink">{t(alertTitle(featured))}</p>
                        <SeverityTag severity={featured.severity} />
                      </div>
                      <span className="font-mono text-[11px] text-ink-2">{clock(featured.detectedAt)}</span>
                    </div>
                    <div className="mt-1.5"><ModelTag a={featured} /></div>
                    <p className="mt-1 text-[12.5px] leading-relaxed text-ink-2">{featured.note}</p>
                    <div className="mt-2.5 flex flex-wrap items-center justify-between gap-2">
                      <p className="font-mono text-[11px] text-ink-2">
                        <span className="font-semibold text-ink">{v.plate}</span>
                        {d && ` · ${d.name}`} · {t('score')} {featured.anomalyScore.toFixed(2)}
                      </p>
                      <Link to="/alerts" className="inline-flex items-center gap-1 rounded-full bg-ink px-3 py-1.5 text-[12px] font-medium text-white hover:bg-ink/90">
                        {t('Review alert')} <IconArrow className="size-3 rtl:rotate-180" />
                      </Link>
                    </div>
                  </div>
                </div>
              </div>
            )
          })()}

          {rest.length > 0 && (
            <div className="flex flex-1 flex-col">
              <button
                type="button"
                onClick={() => setShowQueue(s => !s)}
                aria-expanded={showQueue}
                className="flex w-full items-center justify-between rounded-xl px-1 py-1.5 text-[12px] font-medium text-ink-2 transition-colors hover:text-ink"
              >
                <span>{t('More alerts')} ({rest.length})</span>
                <IconChevron className={cn('size-3.5 transition-transform duration-200', showQueue && 'rotate-180')} />
              </button>

              {showQueue && (
                <div className="mt-1.5 max-h-[240px] space-y-2 overflow-y-auto pe-1">
                  {rest.map(a => {
                    const v = vehicleById(a.vehicleId)
                    const d = driverById(a.driverId)
                    const Icon = alertIcon(a)
                    return (
                      <Link
                        key={a.alertId}
                        to="/alerts"
                        className="flex items-start gap-2.5 rounded-xl border border-line/60 bg-canvas/50 p-2.5 transition-colors hover:border-ink-3 hover:bg-canvas"
                      >
                        <span className="mt-0.5 grid size-6 shrink-0 place-items-center rounded-full bg-ink text-white">
                          <Icon className="size-3" />
                        </span>
                        <div className="min-w-0 flex-1">
                          <div className="flex items-center justify-between gap-2">
                            <div className="flex min-w-0 items-center gap-1.5">
                              <p className="truncate text-[12.5px] font-semibold text-ink">{t(alertTitle(a))}</p>
                              <SeverityTag severity={a.severity} />
                              <ModelTag a={a} compact />
                            </div>
                            <span className="shrink-0 font-mono text-[10.5px] text-ink-2">{clock(a.detectedAt)}</span>
                          </div>
                          <p className="mt-0.5 truncate text-[11.5px] text-ink-2">{a.note}</p>
                          <p className="mt-1 font-mono text-[10.5px] text-ink-2">
                            <span className="font-semibold text-ink">{v.plate}</span>
                            {d && ` · ${d.name}`} · {t('score')} {a.anomalyScore.toFixed(2)}
                          </p>
                        </div>
                      </Link>
                    )
                  })}
                </div>
              )}
            </div>
          )}
        </div>
      )}
    </Card>
  )
}

/* ---------- fuel ---------- */
function FuelCard() {
  const { t } = useI18n()
  const consumed = fuelWeek.reduce((s, d) => s + d.consumedL, 0)
  const expected = fuelWeek.reduce((s, d) => s + d.expectedL, 0)
  const diff = ((consumed - expected) / expected) * 100
  return (
    <Card className="h-full">
      <CardHeader eyebrow={t('Fuel · OBD-II vs expected')} title={t('Consumption this week')}
        action={
          <div className="flex items-center gap-4 text-[12px] text-ink-2">
            {dataSource.current === 'api' && <SampleBadge />}
            <span className="flex items-center gap-1.5"><span className="size-2.5 rounded-[3px] bg-ink" />{t('Consumed')}</span>
            <span className="flex items-center gap-1.5"><span className="size-2.5 rounded-[3px] bg-chart-2" />{t('Expected')}</span>
          </div>
        } />
      <div className="mb-1 flex items-baseline gap-2">
        <span className="text-[34px] font-semibold leading-none tracking-[-0.03em]">{fmt(consumed)}</span>
        <span className="font-mono text-[12px] text-ink-2">L</span>
        <span className="ms-2 inline-flex items-center gap-1 rounded-md bg-warn-soft px-1.5 py-0.5 font-mono text-[11px] font-semibold text-[#B45309]">
          <IconWarn className="size-3" />+{diff.toFixed(1)}%
        </span>
      </div>
      <FuelBars data={fuelWeek} />
    </Card>
  )
}

/* ---------- fleet status + driver risk ---------- */
function FleetStatusCard() {
  const { isAr, t } = useI18n()
  return (
    <Card className="h-full">
      <CardHeader eyebrow={`${t('Fleet status')} · ${fleetTotal}`} title={t('Live breakdown')} action={<SourceTag svc="vehicle" path="/api/v1/vehicles" also={['gps']} />} />
      <StatusBar counts={fleetCounts} total={fleetTotal} />
      <div className="mt-5 flex items-center gap-3 rounded-2xl bg-canvas px-4 py-3">
        <IconMaintenance className="size-4 text-ink-2" />
        <p className="flex-1 text-[12.5px] text-ink-2">
          {dataSource.current === 'api' ? (isAr ? 'أكواد الأعطال غير متاحة' : 'ECU fault codes unavailable')
            : <><span className="num font-mono font-semibold text-ink">{dtcEvents.length}</span> {isAr ? 'أكواد أعطال نشطة' : 'active fault codes'}</>}
        </p>
        <Link to="/maintenance" className="flex items-center gap-1 text-[12px] font-medium">{t('Maintenance')} <IconArrow className="size-3 rtl:rotate-180" /></Link>
      </div>
    </Card>
  )
}

function RiskCard() {
  const { t } = useI18n()
  const top = [...drivers].sort((a, b) => b.riskScore - a.riskScore).slice(0, 5)
  return (
    <Card className="h-full">
      <CardHeader eyebrow={t('Driver safety · /100')} title={t('Highest risk')} action={dataSource.current === 'api' ? <SampleBadge /> : undefined} />
      <ol className="space-y-3">
        {top.map((d, i) => {
          const segs = Math.round(d.riskScore / 10)
          const col = d.riskScore >= 70 ? 'bg-danger' : d.riskScore >= 45 ? 'bg-warn' : 'bg-mint'
          return (
            <li key={d.id} className="grid grid-cols-[18px_32px_1fr_auto] items-center gap-x-2">
              <span className="font-mono text-[11px] text-ink-3">{String(i + 1).padStart(2, '0')}</span>
              <Avatar driver={d} className="size-8 text-[10.5px]" />
              <div className="min-w-0">
                <p className="truncate text-[13px] font-medium">{d.name}</p>
                <div className="mt-1 flex gap-[2px]">
                  {Array.from({ length: 10 }, (_, k) => <span key={k} className={cn('h-1.5 flex-1 rounded-[1px]', k < segs ? col : 'bg-canvas')} />)}
                </div>
              </div>
              <span className="num ps-2 font-mono text-[15px] font-semibold">{d.riskScore}</span>
            </li>
          )
        })}
      </ol>
    </Card>
  )
}

/* ---------- vehicles table ---------- */
const filters: (VehicleStatus | 'all')[] = ['all', 'moving', 'idle', 'parked', 'offline']

function VehiclesTable() {
  const { t } = useI18n()
  const [f, setF] = useState<VehicleStatus | 'all'>('all')
  const rows = vehicles.filter(v => f === 'all' || v.status === f)
  const th = 'px-3 py-2.5 font-mono text-[10px] font-medium uppercase tracking-wider text-ink-2'
  return (
    <Card className="mt-3">
      <CardHeader eyebrow={t('Fleet snapshot')} title={t('Vehicles')}
        action={
          <div className="flex items-center gap-2">
            {dataSource.current === 'api' && <SampleBadge />}
            <div className="flex rounded-full bg-canvas p-1">
              {filters.map(x => (
                <button key={x} onClick={() => setF(x)}
                  className={cn('rounded-full px-3.5 py-1.5 text-[12.5px] font-medium',
                    f === x ? 'bg-ink text-white' : 'text-ink-2 hover:text-ink')}>
                  {x === 'all' ? t('All') : t(statusLabel(x))}
                </button>
              ))}
            </div>
          </div>
        } />
      <div className="overflow-x-auto">
        <table className="w-full text-[13px]">
          <thead>
            <tr className="border-b border-line text-start">
              <th className={th}>{t('Vehicle')}</th><th className={th}>{t('Driver')}</th><th className={th}>{t('Status')}</th>
              <th className={cn(th, 'text-end')}>{t('Speed')}</th><th className={cn(th, 'text-end')}>{t('RPM')}</th>
              <th className={cn(th, 'text-end')}>{t('Coolant')}</th><th className={cn(th, 'text-end')}>{t('Fuel')}</th>
              <th className={cn(th, 'text-end')}>{t('Battery')}</th><th className={th}>{t('DTC')}</th>
            </tr>
          </thead>
          <tbody className="num font-mono text-[12.5px]">
            {rows.map(v => {
              const d = driverById(v.driverId)
              const o = v.obd
              const live = v.status !== 'offline'
              return (
                <tr key={v.id} className="border-b border-line last:border-0 hover:bg-canvas/60">
                  <td className="px-3 py-3">
                    <Link to={`/vehicles/${v.id}`} className="group block">
                      <p className="font-semibold group-hover:underline">{v.plate}</p>
                      <p className="font-sans text-[11px] text-ink-2">{v.model}</p>
                    </Link>
                  </td>
                  <td className="px-3 py-3 font-sans text-ink-2">{d?.name ?? '—'}</td>
                  <td className="px-3 py-3 font-sans"><StatusPill status={v.status} /></td>
                  <td className={cn('px-3 py-3 text-end', o.speedKmh > 90 && 'font-semibold text-[#A62224]')}>{live ? o.speedKmh : '—'}</td>
                  <td className="px-3 py-3 text-end">{live ? fmt(o.rpm) : '—'}</td>
                  <td className={cn('px-3 py-3 text-end', o.coolantC > 95 && 'font-semibold text-[#8F5500]')}>{live ? `${o.coolantC}°` : '—'}</td>
                  <td className="px-3 py-3 text-end">
                    <span className="inline-flex items-center gap-2">
                      <span className="h-1.5 w-10 rounded-full bg-canvas"><span className={cn('block h-full rounded-full', o.fuelLevelPct < 20 ? 'bg-danger' : 'bg-ink')} style={{ width: `${o.fuelLevelPct}%` }} /></span>
                      {o.fuelLevelPct}%
                    </span>
                  </td>
                  <td className="px-3 py-3 text-end">{live ? `${o.batteryV.toFixed(1)}V` : '—'}</td>
                  <td className="px-3 py-3">{o.dtc.length ? <span className="rounded bg-warn-soft px-1.5 py-0.5 text-[11px] font-semibold text-[#8F5500]">{o.dtc.join(' ')}</span> : <span className="text-ink-3">—</span>}</td>
                </tr>
              )
            })}
          </tbody>
        </table>
      </div>
    </Card>
  )
}

/* ---------- page ---------- */
export default function Overview() {
  useFleet() // re-render on every data refresh (live API or demo)
  const [focusedId, setFocusedId] = useState<string | null>(null)
  const mapExpanded = Boolean(focusedId)
  return (
    <>
      <PageHeader />
      <OverviewKpis />
      <div className="mt-3 grid grid-cols-1 gap-3 xl:grid-cols-12">
        <div className={mapExpanded ? 'xl:col-span-12' : 'xl:col-span-8'}>
          <LiveCard focusedId={focusedId} setFocusedId={setFocusedId} />
        </div>
        <div className={mapExpanded ? 'xl:col-span-12' : 'xl:col-span-4'}>
          <AlertsCard />
        </div>
      </div>
      <div className="mt-3 grid grid-cols-1 gap-3 xl:grid-cols-12">
        <div className="xl:col-span-6"><FuelCard /></div>
        <div className="xl:col-span-3"><FleetStatusCard /></div>
        <div className="xl:col-span-3"><RiskCard /></div>
      </div>
      <VehiclesTable />
    </>
  )
}
