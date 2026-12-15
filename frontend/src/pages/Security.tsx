import { useState } from 'react'
import { SeverityTag } from '../components/ui/Badges'
import { Card, CardHeader } from '../components/ui/Card'
import { IconCheck, IconDownload } from '../components/ui/icons'
import { KpiStrip, PageTitle, Segmented, btnGhost, td, th, tr } from '../components/ui/Page'
import { auditLog, minutesSince, securityEvents } from '../data/mock'
import type { SecurityEvent } from '../data/types'
import { clock, cn, dateShort, timeAgo } from '../lib/cn'

const kindLabel: Record<SecurityEvent['kind'], string> = {
  failed_login: 'Failed logins', new_location: 'New login location', permission_denied: 'Permission denied',
  bulk_export: 'Bulk export', role_change: 'Role changed', mfa_disabled: '2FA off',
}

export default function Security() {
  const [items, setItems] = useState(securityEvents)
  const [f, setF] = useState<'open' | 'all'>('open')
  const rows = items.filter(e => f === 'all' || !e.resolved)
  return (
    <>
      <PageTitle eyebrow="System · Security" title="Security logs"
        sub="Account detections and append-only audit trail."
        actions={<button className={btnGhost}><IconDownload className="size-4" />Export SIEM</button>} />
      <KpiStrip items={[
        { label: 'Open security events', value: String(items.filter(e => !e.resolved).length), note: `${items.filter(e => !e.resolved && e.severity === 'high').length} high` },
        { label: 'Failed logins, 24 h', value: '7', note: '1 source IP blocked' },
        { label: 'Accounts without 2FA', value: '3', note: 'of 6 users' },
        { label: 'Audit entries, 7 d', value: String(auditLog.length * 23), note: 'kept 365 days' },
      ]} />

      <Card className="mt-3">
        <CardHeader eyebrow="Detections" title="Security events"
          action={<Segmented className="bg-canvas" value={f} onChange={setF} options={[{ value: 'open', label: 'Open' }, { value: 'all', label: 'All' }]} />} />
        <ul className="divide-y divide-line">
          {rows.map(e => (
            <li key={e.id} className={cn('grid grid-cols-[64px_1fr_auto] items-start gap-4 py-3.5', e.resolved && 'opacity-55')}>
              <span className="pt-0.5 font-mono text-[11px] text-ink-2">{minutesSince(e.at) < 1440 ? clock(e.at) : dateShort(e.at)}</span>
              <div className="min-w-0">
                <p className="flex flex-wrap items-center gap-2 text-[14px] font-semibold">{kindLabel[e.kind]} <SeverityTag severity={e.severity} />
                  <span className="font-mono text-[11px] font-normal text-ink-2">{e.source}</span></p>
                <p className="mt-0.5 text-[12.5px] text-ink-2">{e.detail}</p>
              </div>
              {e.resolved
                ? <span className="inline-flex items-center gap-1 text-[12px] text-ink-2"><IconCheck className="size-3.5" />Resolved</span>
                : <button onClick={() => setItems(xs => xs.map(x => x.id === e.id ? { ...x, resolved: true } : x))}
                    className="rounded-full border border-line px-3 py-1.5 text-[12px] font-medium hover:bg-canvas">Mark resolved</button>}
            </li>
          ))}
        </ul>
      </Card>

      <Card className="mt-3">
        <CardHeader eyebrow="Append-only" title="Audit log" />
        <div className="overflow-x-auto">
          <table className="w-full text-[13px]">
            <thead><tr className="border-b border-line">
              <th className={th}>When</th><th className={th}>User</th><th className={th}>Action</th><th className={th}>Target</th><th className={th}>IP</th>
            </tr></thead>
            <tbody>
              {auditLog.map(l => (
                <tr key={l.id} className={tr}>
                  <td className={cn(td, 'whitespace-nowrap font-mono text-[12px] text-ink-2')}>{timeAgo(minutesSince(l.at))}</td>
                  <td className={cn(td, 'font-medium')}>{l.actor}</td>
                  <td className={td}><code className="rounded-md bg-canvas px-1.5 py-0.5 font-mono text-[11.5px]">{l.action}</code></td>
                  <td className={cn(td, 'text-ink-2')}>{l.target}</td>
                  <td className={cn(td, 'font-mono text-[12px] text-ink-2')}>{l.ip}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </Card>
    </>
  )
}
