import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { formatRoleLabel, getAccessToken, toApiRole, type AuthUser } from '../api/auth'
import { api, ApiError } from '../api/client'
import { useFleet } from '../api/DataProvider'
import { Card, CardHeader } from '../components/ui/Card'
import { IconCheck, IconPlus, IconWarn } from '../components/ui/icons'
import { PageTitle, btnGhost, btnPrimary, td, th, tr } from '../components/ui/Page'
import { minutesSince, users as mockUsers } from '../data/mock'
import type { Role, User } from '../data/types'
import { cn, timeAgo } from '../lib/cn'

const roles: Role[] = ['System Admin', 'Company Admin', 'Fleet Manager', 'Maintenance Manager']
const perms: [string, boolean[]][] = [
  ['View live map & readings',     [true, true, true, true]],
  ['Review AI alerts',             [true, true, true, true]],
  ['Manage vehicles & drivers',    [true, true, true, false]],
  ['Log maintenance',              [true, true, false, true]],
  ['Manage users & roles',         [true, true, false, false]],
  ['View security & audit logs',   [true, false, false, false]],
  ['Manage companies (tenants)',   [true, false, false, false]],
]

function mapUser(u: AuthUser): User {
  return {
    id: u.id,
    name: u.name,
    email: u.email,
    role: formatRoleLabel(u.role),
    mfa: u.mfa,
    lastLogin: u.lastLogin ?? new Date().toISOString(),
    active: u.active,
  }
}

export default function Users() {
  const { source } = useFleet()
  const [rows, setRows] = useState<User[]>(mockUsers)
  const [isLive, setIsLive] = useState(false)
  const [notice, setNotice] = useState<string | null>(null)

  const [inviteOpen, setInviteOpen] = useState(false)
  const [inviteName, setInviteName] = useState('')
  const [inviteEmail, setInviteEmail] = useState('')
  const [inviteRole, setInviteRole] = useState<Role>('Fleet Manager')
  const [inviteTempPw, setInviteTempPw] = useState<string | null>(null)
  const [inviteError, setInviteError] = useState('')
  const [busy, setBusy] = useState(false)

  const [editing, setEditing] = useState<User | null>(null)
  const [editRole, setEditRole] = useState<Role>('Fleet Manager')
  const [editActive, setEditActive] = useState(true)
  const [editDisableMfa, setEditDisableMfa] = useState(false)
  const [editError, setEditError] = useState('')

  const loadUsers = useCallback(async () => {
    if (source !== 'api' || !getAccessToken()) {
      setRows(mockUsers)
      setIsLive(false)
      setNotice(null)
      return
    }
    try {
      const data = await api<AuthUser[]>('auth', '/api/v1/users')
      setRows(data.map(mapUser))
      setIsLive(true)
      setNotice(null)
    } catch (e) {
      if (e instanceof ApiError && (e.status === 401 || e.status === 403)) {
        setNotice('Admin role (System Admin or Company Admin) is required to manage tenant users.')
      } else {
        setNotice(null)
      }
      setRows(mockUsers)
      setIsLive(false)
    }
  }, [source])

  useEffect(() => { void loadUsers() }, [loadUsers])

  const handleInvite = async (e: FormEvent) => {
    e.preventDefault()
    setInviteError('')
    setInviteTempPw(null)
    if (!inviteName.trim() || !inviteEmail.trim()) {
      setInviteError('Name and email are required.')
      return
    }
    if (!isLive) {
      setRows(prev => [{
        id: `demo-${Date.now()}`,
        name: inviteName.trim(),
        email: inviteEmail.trim(),
        role: inviteRole,
        mfa: false,
        lastLogin: new Date().toISOString(),
        active: true,
      }, ...prev])
      setInviteOpen(false)
      setInviteName('')
      setInviteEmail('')
      return
    }
    setBusy(true)
    try {
      const res = await api<{ user: AuthUser; temporaryPassword?: string | null }>('auth', '/api/v1/users/invite', {
        method: 'POST',
        body: JSON.stringify({
          name: inviteName.trim(),
          email: inviteEmail.trim(),
          role: toApiRole(inviteRole),
        }),
      })
      setRows(prev => [mapUser(res.user), ...prev])
      setInviteName('')
      setInviteEmail('')
      if (res.temporaryPassword) {
        setInviteTempPw(res.temporaryPassword)
      } else {
        setInviteOpen(false)
      }
    } catch (err) {
      setInviteError(err instanceof Error ? err.message : String(err))
    } finally {
      setBusy(false)
    }
  }

  const openEdit = (u: User) => {
    setEditing(u)
    setEditRole(u.role)
    setEditActive(u.active)
    setEditDisableMfa(false)
    setEditError('')
  }

  const handleSaveEdit = async (e: FormEvent) => {
    e.preventDefault()
    if (!editing) return
    setEditError('')
    if (!isLive) {
      setRows(prev => prev.map(x => x.id === editing.id
        ? { ...x, role: editRole, active: editActive, mfa: editDisableMfa ? false : x.mfa }
        : x))
      setEditing(null)
      return
    }
    setBusy(true)
    try {
      const updated = await api<AuthUser>('auth', `/api/v1/users/${editing.id}`, {
        method: 'PATCH',
        body: JSON.stringify({
          role: toApiRole(editRole),
          active: editActive,
          disableMfa: editDisableMfa ? true : undefined,
        }),
      })
      setRows(prev => prev.map(x => x.id === editing.id ? mapUser(updated) : x))
      setEditing(null)
    } catch (err) {
      setEditError(err instanceof Error ? err.message : String(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <>
      <PageTitle eyebrow="System · Access" title="Users & roles"
        sub={isLive ? 'Live tenant-scoped RBAC directory backed by AuthService.' : 'Tenant-scoped roles and access permissions.'}
        actions={
          <button type="button" onClick={() => { setInviteTempPw(null); setInviteError(''); setInviteOpen(true) }} className={btnPrimary}>
            <IconPlus className="size-4" />Invite user
          </button>
        } />

      {notice && (
        <div className="mb-3 rounded-2xl border border-warn/40 bg-warn-soft px-4 py-2.5 text-[12.5px] font-medium text-[#B45309]">
          {notice}
        </div>
      )}

      <Card className="p-2">
        <div className="overflow-x-auto">
          <table className="w-full text-[13px]">
            <thead><tr className="border-b border-line">
              <th className={th}>User</th><th className={th}>Role</th><th className={th}>2FA</th><th className={th}>Last login</th><th className={th}>Status</th><th className={th} />
            </tr></thead>
            <tbody>
              {rows.map(u => (
                <tr key={u.id} className={tr}>
                  <td className={td}>
                    <span className="flex items-center gap-3">
                      <span className="grid size-8 place-items-center rounded-full bg-canvas text-[12px] font-semibold">{u.name[0]}</span>
                      <span><span className="block font-semibold">{u.name}</span><span className="block text-[11.5px] text-ink-2">{u.email}</span></span>
                    </span>
                  </td>
                  <td className={td}><span className="rounded-full bg-canvas px-2.5 py-1 text-[12px] font-medium">{u.role}</span></td>
                  <td className={td}>{u.mfa
                    ? <span className="inline-flex items-center gap-1 text-[12px]"><IconCheck className="size-3.5" />On</span>
                    : <span className="inline-flex items-center gap-1 text-[12px] font-medium text-[#B45309]"><IconWarn className="size-3.5" />Off</span>}</td>
                  <td className={cn(td, 'text-ink-2')}>{timeAgo(minutesSince(u.lastLogin))}</td>
                  <td className={td}><span className={cn('inline-flex items-center gap-1.5 text-[12px]', !u.active && 'text-ink-3')}><span className={cn('size-1.5 rounded-full', u.active ? 'bg-ok' : 'bg-parked')} />{u.active ? 'Active' : 'Disabled'}</span></td>
                  <td className={cn(td, 'text-right')}>
                    <button type="button" onClick={() => openEdit(u)} className="rounded-full border border-line px-3 py-1.5 text-[12px] font-medium hover:bg-canvas">Edit</button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </Card>

      <Card className="mt-3">
        <CardHeader eyebrow="Permissions" title="What each role can do" />
        <div className="overflow-x-auto">
          <table className="w-full text-[13px]">
            <thead><tr className="border-b border-line">
              <th className={th}>Permission</th>{roles.map(r => <th key={r} className={cn(th, 'text-center')}>{r}</th>)}
            </tr></thead>
            <tbody>
              {perms.map(([p, allow]) => (
                <tr key={p} className={tr}>
                  <td className={td}>{p}</td>
                  {allow.map((a, i) => (
                    <td key={i} className={cn(td, 'text-center')}>
                      {a ? <span className="inline-grid size-6 place-items-center rounded-full bg-ink text-white"><IconCheck className="size-3.5" /></span>
                         : <span className="inline-block h-px w-3 bg-ink-3" aria-label="Not allowed" />}
                    </td>
                  ))}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </Card>

      {inviteOpen && (
        <div className="fixed inset-0 z-50 grid place-items-center bg-ink/40 p-4">
          <div className="w-full max-w-md rounded-2xl border border-line bg-card p-6 shadow-xl">
            <h2 className="text-[18px] font-semibold">Invite user</h2>
            <p className="mt-1 text-[12.5px] text-ink-2">Create a tenant-scoped account with RBAC enforcement.</p>
            <form onSubmit={e => { void handleInvite(e) }} className="mt-4 space-y-3">
              <div>
                <label className="block text-[12px] font-medium">Full name</label>
                <input value={inviteName} onChange={e => setInviteName(e.target.value)}
                  className="mt-1 h-10 w-full rounded-xl border border-line bg-canvas/60 px-3 text-[13.5px] outline-none focus:border-ink" />
              </div>
              <div>
                <label className="block text-[12px] font-medium">Work email</label>
                <input type="email" value={inviteEmail} onChange={e => setInviteEmail(e.target.value)}
                  className="mt-1 h-10 w-full rounded-xl border border-line bg-canvas/60 px-3 text-[13.5px] outline-none focus:border-ink" />
              </div>
              <div>
                <label className="block text-[12px] font-medium">Role</label>
                <select value={inviteRole} onChange={e => setInviteRole(e.target.value as Role)}
                  className="mt-1 h-10 w-full rounded-xl border border-line bg-canvas/60 px-3 text-[13.5px] outline-none focus:border-ink">
                  {roles.map(r => <option key={r} value={r}>{r}</option>)}
                </select>
              </div>
              {inviteTempPw && (
                <div className="rounded-xl border border-mint/40 bg-mint-soft p-3 text-[12.5px]">
                  <p className="font-semibold">User invited. One-time temporary password:</p>
                  <code className="mt-1 block rounded bg-card px-2 py-1 font-mono text-[12px]">{inviteTempPw}</code>
                </div>
              )}
              {inviteError && <p className="rounded-xl bg-danger-soft px-3 py-2 text-[12px] font-medium text-[#A62224]">{inviteError}</p>}
              <div className="flex justify-end gap-2 pt-2">
                <button type="button" onClick={() => setInviteOpen(false)} className={btnGhost}>Close</button>
                <button type="submit" disabled={busy} className={btnPrimary}>{busy ? 'Saving…' : 'Create user'}</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {editing && (
        <div className="fixed inset-0 z-50 grid place-items-center bg-ink/40 p-4">
          <div className="w-full max-w-md rounded-2xl border border-line bg-card p-6 shadow-xl">
            <h2 className="text-[18px] font-semibold">Edit {editing.name}</h2>
            <p className="mt-0.5 text-[12.5px] text-ink-2">{editing.email}</p>
            <form onSubmit={e => { void handleSaveEdit(e) }} className="mt-4 space-y-3">
              <div>
                <label className="block text-[12px] font-medium">Role</label>
                <select value={editRole} onChange={e => setEditRole(e.target.value as Role)}
                  className="mt-1 h-10 w-full rounded-xl border border-line bg-canvas/60 px-3 text-[13.5px] outline-none focus:border-ink">
                  {roles.map(r => <option key={r} value={r}>{r}</option>)}
                </select>
              </div>
              <label className="flex cursor-pointer items-center gap-2 text-[13px]">
                <input type="checkbox" checked={editActive} onChange={e => setEditActive(e.target.checked)} className="size-4 accent-ink" />
                <span>Account active (unchecking revokes active sessions)</span>
              </label>
              {editing.mfa && (
                <label className="flex cursor-pointer items-center gap-2 text-[13px] text-[#B45309]">
                  <input type="checkbox" checked={editDisableMfa} onChange={e => setEditDisableMfa(e.target.checked)} className="size-4 accent-ink" />
                  <span>Reset / disable 2FA for this user</span>
                </label>
              )}
              {editError && <p className="rounded-xl bg-danger-soft px-3 py-2 text-[12px] font-medium text-[#A62224]">{editError}</p>}
              <div className="flex justify-end gap-2 pt-2">
                <button type="button" onClick={() => setEditing(null)} className={btnGhost}>Cancel</button>
                <button type="submit" disabled={busy} className={btnPrimary}>{busy ? 'Saving…' : 'Save changes'}</button>
              </div>
            </form>
          </div>
        </div>
      )}
    </>
  )
}
