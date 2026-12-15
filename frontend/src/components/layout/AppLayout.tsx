import { Outlet } from 'react-router-dom'
import { DataProvider } from '../../api/DataProvider'
import { SourceHighlightProvider } from '../Provenance'
import { AlertToasts } from './AlertToasts'
import { Sidebar } from './Sidebar'
import { Topbar } from './Topbar'

/* DataProvider loads live API or demo data. Each data page calls useFleet() so it re-renders on refresh
   (the routed element itself is a stable object, so re-rendering this layout alone would not reach it). */
export function AppLayout() {
  return (
    <DataProvider>
      <SourceHighlightProvider>
        <div className="flex min-h-full gap-3 p-3">
          <Sidebar />
          <main className="min-w-0 flex-1 px-3 py-2">
            <Topbar />
            <div className="pt-6"><Outlet /></div>
          </main>
        </div>
        <AlertToasts />
      </SourceHighlightProvider>
    </DataProvider>
  )
}
