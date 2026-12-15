import { useState } from 'react'
import { NavLink } from 'react-router-dom'
import { navGroups } from './nav'
import { Logo } from '../ui/Logo'
import { IconChevron } from '../ui/icons'
import { cn } from '../../lib/cn'
import { useI18n } from '../../lib/i18n'
import { useFleet } from '../../api/DataProvider'
import { alerts } from '../../data/mock'
import { isOpen } from '../alertMeta'

export function Sidebar() {
  useFleet() // re-render on data refresh (the alerts badge)
  const { isAr, t } = useI18n()
  const [expanded, setExpanded] = useState(false)
  const openAlerts = alerts.filter(isOpen).length

  return (
    <aside
      className={cn(
        'sticky top-3 flex h-[calc(100vh-24px)] shrink-0 flex-col rounded-[var(--radius-card)] border border-line/70 bg-card py-4 transition-[width] duration-200 ease-out',
        expanded ? 'w-[220px] px-3' : 'w-[68px] items-center px-2',
      )}
    >
      <div className={cn('flex items-center pb-5', expanded ? 'justify-between px-2' : 'justify-center')}>
        <Logo compact={!expanded} />
      </div>

      <nav className={cn('flex flex-1 flex-col', expanded ? 'gap-3' : 'items-center gap-3')}>
        {navGroups.map((g, gi) => (
          <div key={g.label} className={cn('flex flex-col gap-1', !expanded && 'items-center')}>
            {gi > 0 && <div className={cn('mb-1.5 border-t border-line/70', expanded ? 'mx-2' : 'w-6')} />}
            {g.items.map(({ to, label, icon: Icon, badge: fixed }) => {
              const badge = to === '/alerts' ? openAlerts || undefined : fixed
              return (
                <NavLink
                  key={to}
                  to={to}
                  end={to === '/'}
                  title={expanded ? undefined : t(label)}
                  aria-label={t(label)}
                  className={({ isActive }) =>
                    cn(
                      'relative flex items-center rounded-full transition-colors',
                      expanded ? 'gap-3 px-3 py-2 text-[13px] font-medium' : 'size-9.5 justify-center',
                      isActive ? 'bg-ink text-white' : 'text-ink-2 hover:bg-canvas hover:text-ink',
                    )
                  }
                >
                  {({ isActive }) => (
                    <>
                      <Icon className={cn('size-4 shrink-0', isActive && 'text-mint')} />
                      {expanded && <span className="flex-1 truncate">{t(label)}</span>}
                      {badge && (
                        <span
                          className={cn(
                            'num flex items-center justify-center rounded-full font-mono font-semibold',
                            expanded ? 'px-1.5 py-0.5 text-[10px]' : 'absolute -end-0.5 -top-0.5 size-4 text-[9.5px]',
                            isActive ? 'bg-mint text-ink' : 'bg-danger text-white',
                          )}
                        >
                          {badge}
                        </span>
                      )}
                    </>
                  )}
                </NavLink>
              )
            })}
          </div>
        ))}
      </nav>

      <div className={cn('mt-2 border-t border-line/70 pt-2.5', !expanded && 'flex justify-center')}>
        <button
          type="button"
          onClick={() => setExpanded(e => !e)}
          title={expanded ? (isAr ? 'طي القائمة' : 'Collapse sidebar') : (isAr ? 'توسيع القائمة' : 'Expand sidebar')}
          aria-label={expanded ? (isAr ? 'طي القائمة' : 'Collapse sidebar') : (isAr ? 'توسيع القائمة' : 'Expand sidebar')}
          className={cn(
            'flex items-center rounded-full text-ink-2 transition-colors hover:bg-canvas hover:text-ink',
            expanded ? 'w-full gap-2.5 px-3 py-2 text-[12.5px] font-medium' : 'size-9.5 justify-center',
          )}
        >
          <IconChevron
            className={cn(
              'size-4 shrink-0 transition-transform duration-200',
              expanded ? (isAr ? '-rotate-90' : 'rotate-90') : (isAr ? 'rotate-90' : '-rotate-90'),
            )}
          />
          {expanded && <span>{isAr ? 'طي القائمة' : 'Collapse'}</span>}
        </button>
      </div>
    </aside>
  )
}
