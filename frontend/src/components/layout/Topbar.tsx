import { useEffect, useRef, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { formatRoleLabel, getCurrentUser, logoutSession, subscribeAuth, type AuthUser } from '../../api/auth'
import { cn } from '../../lib/cn'
import { useI18n } from '../../lib/i18n'
import { IconButton } from '../ui/Card'
import { SystemStatus } from './SystemStatus'
import { IconBell, IconChevron, IconLanguage, IconLogout, IconSearch, IconSettings } from '../ui/icons'

export function Topbar() {
  const nav = useNavigate()
  const { isAr, toggleLang, t } = useI18n()
  const [menuOpen, setMenuOpen] = useState(false)
  const [user, setUser] = useState<AuthUser | null>(() => getCurrentUser())
  const menuRef = useRef<HTMLDivElement>(null)

  useEffect(() => subscribeAuth(() => setUser(getCurrentUser())), [])

  useEffect(() => {
    const onDown = (e: MouseEvent) => {
      if (menuRef.current && !menuRef.current.contains(e.target as Node)) setMenuOpen(false)
    }
    document.addEventListener('mousedown', onDown)
    return () => document.removeEventListener('mousedown', onDown)
  }, [])

  const displayName = user ? user.name.split(' ')[0] : (isAr ? 'جنة' : 'Ganna')
  const displayRole = user ? formatRoleLabel(user.role) : t('Admin')
  const initial = (user?.name?.[0] ?? 'G').toUpperCase()

  const handleSignOut = async () => {
    setMenuOpen(false)
    await logoutSession()
    nav('/login')
  }

  return (
    <div className="flex items-center gap-3">
      <label className="flex h-10 w-full max-w-[360px] items-center gap-2.5 rounded-full border border-line/70 bg-card px-4 text-ink-2 focus-within:border-ink">
        <IconSearch className="size-4 shrink-0" />
        <input placeholder={t('Search plate, driver, trip…')} className="w-full bg-transparent text-sm text-ink outline-none placeholder:text-ink-3" />
        <kbd className="rounded border border-line px-1.5 font-mono text-[10px] text-ink-3">/</kbd>
      </label>

      <div className="ms-auto flex items-center gap-2">
        <SystemStatus />
        <button
          type="button"
          onClick={toggleLang}
          aria-label={isAr ? 'Switch to English' : 'التحويل إلى العربية'}
          title={isAr ? 'Switch to English' : 'التحويل إلى العربية'}
          className="flex h-10 items-center gap-1.5 rounded-full border border-line/70 bg-card px-3.5 text-[12.5px] font-medium text-ink transition-colors hover:border-ink-3"
        >
          <IconLanguage className="size-4 text-ink-2" />
          <span>{isAr ? 'EN' : 'العربية'}</span>
        </button>

        <IconButton label={t('Notifications')} dot className="border border-line/70"><IconBell className="size-4" /></IconButton>

        <div ref={menuRef} className="relative">
          <button
            type="button"
            onClick={() => setMenuOpen(o => !o)}
            aria-expanded={menuOpen}
            aria-haspopup="menu"
            className="flex items-center gap-2.5 rounded-full border border-line/70 bg-card py-1 ps-1 pe-3 hover:border-ink-3"
          >
            <span className="grid size-8 place-items-center rounded-full bg-ink text-xs font-semibold text-white">{initial}</span>
            <span className="text-start leading-tight">
              <span className="block text-[13px] font-semibold">{displayName}</span>
              <span className="block text-[11px] text-ink-2">{displayRole}</span>
            </span>
            <IconChevron className={cn('size-4 text-ink-2 transition-transform duration-150', menuOpen && 'rotate-180')} />
          </button>

          {menuOpen && (
            <div
              role="menu"
              className="absolute end-0 top-[calc(100%+8px)] z-30 w-44 rounded-2xl border border-line/80 bg-card p-1.5 shadow-lg"
            >
              <button
                type="button"
                role="menuitem"
                onClick={() => { setMenuOpen(false); nav('/users') }}
                className="flex w-full items-center gap-2.5 rounded-xl px-3 py-2 text-[13px] font-medium text-ink-2 transition-colors hover:bg-canvas hover:text-ink"
              >
                <IconSettings className="size-4 shrink-0" />
                {t('Settings')}
              </button>
              <div className="my-1 border-t border-line/70" />
              <button
                type="button"
                role="menuitem"
                onClick={() => { void handleSignOut() }}
                className="flex w-full items-center gap-2.5 rounded-xl px-3 py-2 text-[13px] font-medium text-danger transition-colors hover:bg-danger-soft"
              >
                <IconLogout className="size-4 shrink-0" />
                {t('Sign out')}
              </button>
            </div>
          )}
        </div>
      </div>
    </div>
  )
}
