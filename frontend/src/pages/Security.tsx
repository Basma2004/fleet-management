import { useCallback, useEffect, useState } from 'react'
import { getAccessToken } from '../api/auth'
import { api, apiBlob, ApiError } from '../api/client'
import { useFleet } from '../api/DataProvider'
import { SeverityTag } from '../components/ui/Badges'
import { Card, CardHeader } from '../components/ui/Card'
import { IconCheck, IconDownload } from '../components/ui/icons'
import { KpiStrip, PageTitle, Segmented, btnGhost, td, th, tr } from '../components/ui/Page'
import { auditLog as mockAuditLog, minutesSince, securityEvents as mockSecurityEvents } from '../data/mock'
import type { AuditEntry, SecurityEvent } from '../data/types'
import { clock, cn, dateShort, timeAgo } from '../lib/cn'

interface SecuritySummary {
  openEvents: number
  highSeverityOpen: number
  failedLogins24h: number
  blockedSources24h: number
  accountsWithoutMfa: number
  totalAccounts: number
  auditEntries7d: number
}

const kindLabel: Record<SecurityEvent['kind'], string> = {
  failed_login: 'Failed logins', new_location: 'New login location', permission_denied: 'Permission denied',
  bulk_export: 'Bulk export', role_change: 'Role changed', mfa_disabled: '2FA off',
}

export default function Security() {
  const { source } = useFleet()
  const [items, setItems] = useState<SecurityEvent[]>(mockSecurityEvents)
  const [logs, setLogs] = useState<AuditEntry[]>(mockAuditLog)
  const [summary, setSummary] = useState<SecuritySummary | null>(null)
  const [isLive, setIsLive] = useState(false)
  const [notice, setNotice] = useState<string | null>(null)
  const [exporting, setExporting] = useState(false)
  const [f, setF] = useState<'open' | 'all'>('open')

  const loadSecurity = useCallback(async () => {
    if (source !== 'api' || !getAccessToken()) {
      setItems(mockSecurityEvents)
      setLogs(mockAuditLog)
      setSummary(null)
      setIsLive(false)
      setNotice(null)
      return
    }
    try {
      const [sum, evs, audit] = await Promise.all([
        api<SecuritySummary>('auth', '/api/v1/security/summary'),
        api<SecurityEvent[]>('auth', '/api/v1/security/events?status=all&limit=100'),
        api<AuditEntry[]>('auth', '/api/v1/security/audit-logs?limit=100'),
      ])
      setSummary(sum)
      setItems(evs)
      setLogs(audit)
      setIsLive(true)
      setNotice(null)
    } catch (e) {
      if (e instanceof ApiError && (e.status === 401 || e.status === 403)) {
        setNotice('Admin role (System Admin or Company Admin) is required to view security and audit logs.')
      } else {
        setNotice(null)
      }
      setItems(mockSecurityEvents)
      setLogs(mockAuditLog)
      setSummary(null)
      setIsLive(false)
    }
  }, [source])

  useEffect(() => { void loadSecurity() }, [loadSecurity])

  const handleResolve = async (id: string) => {
    if (!isLive) {
      setItems(xs => xs.map(x => x.id === id ? { ...x, resolved: true } : x))
      return
    }
    try {
      const updated = await api<SecurityEvent>('auth', `/api/v1/security/events/${id}/resolve`, { method: 'PATCH' })
      setItems(xs => xs.map(x => x.id === id ? updated : x))
      void loadSecurity()
    } catch (err) {
      setNotice(err instanceof Error ? err.message : String(err))
    }
  }

  const handleExport = async () => {
    setExporting(true)
    try {
      let blob: Blob
      let filename: string
      if (isLive) {
        const res = await apiBlob('auth', '/api/v1/security/export?format=json')
        blob = res.blob
        filename = res.filename ?? `fleet-siem-${Date.now()}.json`
        void loadSecurity()
      } else {
        blob = new Blob([JSON.stringify({ securityEvents: items, auditLogs: logs }, null, 2)], { type: 'application/json' })
        filename = `fleet-siem-demo-${Date.now()}.json`
      }
      const url = URL.createObjectURL(blob)
      const a = document.createElement('a')
      a.href = url
      a.download = filename
      a.click()
      URL.revokeObjectURL(url)
    } catch (err) {
      setNotice(err instanceof Error ? err.message : String(err))
    } finally {
      setExporting(false)
    }
  }

  const rows = items.filter(e => f === 'all' || !e.resolved)
  return (
    <>
      <PageTitle eyebrow="System · Security" title="Security logs"
        sub={isLive ? 'Live account detections and append-only audit trail.' : 'Account detections and append-only audit trail.'}
        actions={
          <button type="button" onClick={() => { void handleExport() }} disabled={exporting} className={btnGhost}>
            <IconDownload className="size-4" />{exporting ? 'Exporting…' : 'Export SIEM'}
          </button>
        } />

      {notice && (
        <div className="mb-3 rounded-2xl border border-warn/40 bg-warn-soft px-4 py-2.5 text-[12.5px] font-medium text-[#B45309]">
          {notice}
        </div>
      )}

      <KpiStrip items={[
        {
          label: 'Open security events',
          value: String(summary ? summary.openEvents : items.filter(e => !e.resolved).length),
          note: `${summary ? summary.highSeverityOpen : items.filter(e => !e.resolved && e.severity === 'high').length} high`,
        },
        {
          label: 'Failed logins, 24 h',
          value: String(summary ? summary.failedLogins24h : 7),
          note: `${summary ? summary.blockedSources24h : 1} source IP blocked`,
        },
        {
          label: 'Accounts without 2FA',
          value: String(summary ? summary.accountsWithoutMfa : 3),
          note: `of ${summary ? summary.totalAccounts : 6} users`,
        },
        {
          label: 'Audit entries, 7 d',
          value: String(summary ? summary.auditEntries7d : logs.length * 23),
          note: 'kept 365 days',
        },
      ]} />

      <Card className="mt-3">
        <CardHeader eyebrow="Detections" title="Security events"
          action={<Segmented className="bg-canvas" value={f} onChange={setF} options={[{ value: 'open', label: 'Open' }, { value: 'all', label: 'All' }]} />} />
        <ul className="divide-y divide-line">
          {rows.map(e => (
            <li key={e.id} className={cn('grid grid-cols-[64px_1fr_auto] items-start gap-4 py-3.5', e.resolved && 'opacity-55')}>
              <span className="pt-0.5 font-mono text-[11px] text-ink-2">{minutesSince(e.at) < 1440 ? clock(e.at) : dateShort(e.at)}</span>
              <div className="min-w-0">
                <p className="flex flex-wrap items-center gap-2 text-[14px] font-semibold">{kindLabel[e.kind] ?? e.kind} <SeverityTag severity={e.severity} />
                  <span className="font-mono text-[11px] font-normal text-ink-2">{e.source}</span></p>
                <p className="mt-0.5 text-[12.5px] text-ink-2">{e.detail}</p>
              </div>
              {e.resolved
                ? <span className="inline-flex items-center gap-1 text-[12px] text-ink-2"><IconCheck className="size-3.5" />Resolved</span>
                : <button type="button" onClick={() => { void handleResolve(e.id) }}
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
              {logs.map(l => (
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
