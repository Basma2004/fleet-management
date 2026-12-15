/* One icon family for the whole app: Heroicons "micro" (16px, filled).
   A few vehicle-specific glyphs Heroicons lacks are drawn here in the same
   16px filled style so the set stays consistent. */
import type { SVGProps } from 'react'
export {
  Squares2X2Icon as IconOverview, MapIcon as IconMap, BellAlertIcon as IconAlerts, TruckIcon as IconTruck,
  UserGroupIcon as IconDrivers, WrenchScrewdriverIcon as IconMaintenance, CpuChipIcon as IconDevice,
  UsersIcon as IconUsers, ShieldExclamationIcon as IconSecurity, Cog6ToothIcon as IconSettings,
  ArrowRightStartOnRectangleIcon as IconLogout, MagnifyingGlassIcon as IconSearch, BellIcon as IconBell,
  LanguageIcon as IconLanguage, ChevronDownIcon as IconChevron, CalendarDaysIcon as IconCalendar,
  ArrowDownTrayIcon as IconDownload, PlusIcon as IconPlus, CheckIcon as IconCheck, XMarkIcon as IconX,
  BoltIcon as IconBolt, Battery50Icon as IconBattery, ExclamationTriangleIcon as IconWarn,
  SignalIcon as IconSignal, SignalSlashIcon as IconSignalOff, ArrowUpRightIcon as IconUp,
  ArrowDownRightIcon as IconDown, ArrowRightIcon as IconArrow, ClockIcon as IconClock,
  MapPinIcon as IconPin, PlusIcon as IconZoomIn, MinusIcon as IconZoomOut,
} from '@heroicons/react/16/solid'

type P = SVGProps<SVGSVGElement>
const base = (p: P) => ({ viewBox: '0 0 16 16', fill: 'currentColor', width: 16, height: 16, 'aria-hidden': true, ...p })

export const IconFuel = (p: P) => (
  <svg {...base(p)}>
    <path fillRule="evenodd" d="M3.5 1A1.5 1.5 0 0 0 2 2.5V14H1.75a.75.75 0 0 0 0 1.5h9.5a.75.75 0 0 0 0-1.5H11V9h.25c.41 0 .75.34.75.75v2.5a1.75 1.75 0 0 0 3.5 0V5.62a1.75 1.75 0 0 0-.51-1.24l-1.96-1.96a.75.75 0 1 0-1.06 1.06l.79.79v1.48c0 .69.45 1.27 1.25 1.43v5.07a.25.25 0 0 1-.5 0v-2.5A2.25 2.25 0 0 0 11.25 7.5H11v-5A1.5 1.5 0 0 0 9.5 1h-6Zm.5 2.25A.75.75 0 0 1 4.75 2.5h3.5a.75.75 0 0 1 .75.75v2a.75.75 0 0 1-.75.75h-3.5A.75.75 0 0 1 4 5.25v-2Z" clipRule="evenodd" />
  </svg>
)
export const IconGauge = (p: P) => (
  <svg {...base(p)}>
    <path fillRule="evenodd" d="M8 2a7 7 0 0 0-6.06 10.5.75.75 0 0 0 .65.38h10.82a.75.75 0 0 0 .65-.38A7 7 0 0 0 8 2Zm3.28 3.72a.75.75 0 0 1 0 1.06L9.4 8.66a1.5 1.5 0 1 1-1.06-1.06l1.88-1.88a.75.75 0 0 1 1.06 0Z" clipRule="evenodd" />
  </svg>
)
export const IconThermo = (p: P) => (
  <svg {...base(p)}>
    <path fillRule="evenodd" d="M6 3a2 2 0 1 1 4 0v5.27a3.5 3.5 0 1 1-4 0V3Zm2.75 1a.75.75 0 0 0-1.5 0v5.13a1.75 1.75 0 1 0 1.5 0V4Z" clipRule="evenodd" />
    <path d="M11.5 3.5h2a.5.5 0 0 1 0 1h-2v-1ZM11.5 6h1.5a.5.5 0 0 1 0 1h-1.5V6Z" />
  </svg>
)
export const IconBrake = (p: P) => (
  <svg {...base(p)}>
    <path fillRule="evenodd" d="M8 2.5a5.5 5.5 0 1 0 0 11 5.5 5.5 0 0 0 0-11ZM8.75 5a.75.75 0 0 0-1.5 0v3.5a.75.75 0 0 0 1.5 0V5ZM8 11.5a1 1 0 1 0 0-2 1 1 0 0 0 0 2Z" clipRule="evenodd" />
    <path d="M1.85 4.03a.75.75 0 0 1 .1 1.06 4.9 4.9 0 0 0 0 5.82.75.75 0 1 1-1.16.95 6.4 6.4 0 0 1 0-7.72.75.75 0 0 1 1.06-.1ZM14.15 4.03a.75.75 0 0 1 1.06.1 6.4 6.4 0 0 1 0 7.73.75.75 0 1 1-1.16-.95 4.9 4.9 0 0 0 0-5.83.75.75 0 0 1 .1-1.05Z" />
  </svg>
)
export type Icon = import('react').ComponentType<SVGProps<SVGSVGElement>>
