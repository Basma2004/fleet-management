import type { ComponentType, SVGProps } from 'react'
import {
  IconAlerts, IconDrivers, IconFuel, IconMaintenance, IconMap, IconOverview, IconSecurity, IconTruck, IconUsers,
} from '../ui/icons'

export interface NavItem { to: string; label: string; icon: ComponentType<SVGProps<SVGSVGElement>>; badge?: number }

export const navGroups: { label: string; items: NavItem[] }[] = [
  { label: 'Monitor', items: [
    { to: '/',          label: 'Overview',      icon: IconOverview },
    { to: '/live',      label: 'Live tracking', icon: IconMap },
    { to: '/alerts',    label: 'AI alerts',     icon: IconAlerts }, // badge: open alerts, computed in Sidebar
  ]},
  { label: 'Fleet', items: [
    { to: '/vehicles',  label: 'Vehicles',      icon: IconTruck },
    { to: '/drivers',   label: 'Drivers',       icon: IconDrivers },
    { to: '/fuel',      label: 'Fuel analytics',icon: IconFuel },
    { to: '/maintenance', label: 'Maintenance', icon: IconMaintenance },
  ]},
  { label: 'System', items: [
    { to: '/users',     label: 'Users & roles', icon: IconUsers },
    { to: '/security',  label: 'Security logs', icon: IconSecurity },
  ]},
]

export const allNav = navGroups.flatMap(g => g.items)
