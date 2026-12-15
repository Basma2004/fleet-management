import { useState } from 'react'
import type { Driver } from '../../data/types'
import { cn } from '../../lib/cn'

/** Driver photo with an initials fallback (no photo, or the image fails to load). */
export function Avatar({ driver, className, fallbackClass = 'bg-ink text-white' }: {
  driver?: Driver; className?: string; fallbackClass?: string
}) {
  const [broken, setBroken] = useState(false)
  const initials = driver ? driver.name.split(' ').map(p => p[0]).join('') : '—'
  if (driver?.photoUrl && !broken) {
    return <img src={driver.photoUrl} alt={driver.name} loading="lazy" onError={() => setBroken(true)}
      className={cn('shrink-0 rounded-full object-cover bg-chart-2', className)} />
  }
  return <span className={cn('grid shrink-0 place-items-center rounded-full font-semibold', fallbackClass, className)}>{initials}</span>
}
