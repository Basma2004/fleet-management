import type { AlertStatus, Severity, VehicleStatus } from '../../data/types'
import { cn } from '../../lib/cn'
import { useI18n } from '../../lib/i18n'

// Status colours always travel with a label, never colour alone.
// Solid dark-toned tags aligned with the MeelTech palette (Ink #141517, Slate #6B7280, Lane #5ED3D1).
const statusMap: Record<VehicleStatus, { label: string; dot: string; bg: string; text: string }> = {
  moving:  { label: 'Moving',  dot: 'bg-mint',   bg: 'bg-[#0E7C7B]', text: 'text-white' },
  idle:    { label: 'Idle',    dot: 'bg-warn',   bg: 'bg-[#B45309]', text: 'text-white' },
  parked:  { label: 'Parked',  dot: 'bg-parked', bg: 'bg-[#4B5563]', text: 'text-white' },
  offline: { label: 'Offline', dot: 'bg-ink',    bg: 'bg-[#141517]', text: 'text-white' },
}
export const statusColor: Record<VehicleStatus, string> = { moving: '#5ED3D1', idle: '#C27803', parked: '#9AA1AC', offline: '#141517' }
export const statusDot = (s: VehicleStatus) => statusMap[s].dot
export const statusLabel = (s: VehicleStatus) => statusMap[s].label

export function StatusPill({ status }: { status: VehicleStatus }) {
  const { t } = useI18n()
  const m = statusMap[status]
  return (
    <span className={cn('inline-flex items-center whitespace-nowrap rounded-md px-2.5 py-0.5 text-[11px] font-semibold tracking-tight', m.bg, m.text)}>
      {t(m.label)}
    </span>
  )
}

const sevMap: Record<Severity, { label: string; cls: string }> = {
  high:   { label: 'HIGH', cls: 'bg-[#C81E1E] text-white' },
  medium: { label: 'MED',  cls: 'bg-[#B45309] text-white' },
  low:    { label: 'LOW',  cls: 'bg-[#4B5563] text-white' },
}

export function SeverityTag({ severity }: { severity: Severity }) {
  const { t } = useI18n()
  const m = sevMap[severity]
  return <span className={cn('inline-flex items-center rounded-md px-2 py-0.5 text-[10px] font-semibold tracking-wider', m.cls)} title={severity}>{t(m.label)}</span>
}

const alertStatusCls: Record<AlertStatus, string> = {
  new:          'bg-[#141517] text-white',
  under_review: 'bg-[#B45309] text-white',
  confirmed:    'bg-[#C81E1E] text-white',
  dismissed:    'bg-[#6B7280] text-white',
}
const alertStatusText: Record<AlertStatus, string> = { new: 'New', under_review: 'In review', confirmed: 'Confirmed', dismissed: 'Dismissed' }
export function AlertStatusPill({ status }: { status: AlertStatus }) {
  const { t } = useI18n()
  return <span className={cn('inline-flex items-center whitespace-nowrap rounded-md px-2.5 py-0.5 text-[11px] font-semibold tracking-tight', alertStatusCls[status])}>{t(alertStatusText[status])}</span>
}
