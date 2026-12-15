import { Card, CardHeader } from '../components/ui/Card'
import { IconCheck, IconPlus, IconWarn } from '../components/ui/icons'
import { PageTitle, btnPrimary, td, th, tr } from '../components/ui/Page'
import { minutesSince, users } from '../data/mock'
import type { Role } from '../data/types'
import { cn, timeAgo } from '../lib/cn'

const roles: Role[] = ['System Admin', 'Company Admin', 'Fleet Manager', 'Maintenance Manager']
const perms: [string, boolean[]][] = [
  ['View live map & readings',     [true, true, true, true]],
  ['Review AI alerts',             [true, true, true, false]],
  ['Manage vehicles & drivers',    [true, true, true, false]],
  ['Log maintenance',              [true, true, true, true]],
  ['Manage users & roles',         [true, true, false, false]],
  ['View security & audit logs',   [true, true, false, false]],
  ['Manage companies (tenants)',   [true, false, false, false]],
]

export default function Users() {
  return (
    <>
      <PageTitle eyebrow="System · Access" title="Users & roles"
        sub="Tenant-scoped roles and access permissions."
        actions={<button className={btnPrimary}><IconPlus className="size-4" />Invite user</button>} />

      <Card className="p-2">
        <div className="overflow-x-auto">
          <table className="w-full text-[13px]">
            <thead><tr className="border-b border-line">
              <th className={th}>User</th><th className={th}>Role</th><th className={th}>2FA</th><th className={th}>Last login</th><th className={th}>Status</th><th className={th} />
            </tr></thead>
            <tbody>
              {users.map(u => (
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
                  <td className={cn(td, 'text-right')}><button className="rounded-full border border-line px-3 py-1.5 text-[12px] font-medium hover:bg-canvas">Edit</button></td>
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
    </>
  )
}
