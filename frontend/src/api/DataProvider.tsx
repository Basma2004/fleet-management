/* Chooses the data source (live API or demo data), polls the backend and swaps the dataset
   that pages read (see applyDataset in src/data/mock.ts).
   - Preference: localStorage "meeltech.source" → VITE_DATA_SOURCE → "mock".
   - Live API: full refresh every 5 s (GPS tracks every 15 s). If the backend can't be reached,
     the demo data is shown and the badge says "Demo data (API offline)"; it retries every 15 s. */
import { createContext, useCallback, useContext, useEffect, useRef, useState, type ReactNode } from 'react'
import { applyDataset, appendDriver, appendVehicle, demoDataset, type Dataset } from '../data/mock'
import type { AlertStatus, Driver, Vehicle } from '../data/types'
import { loadLiveDataset, reviewAlert } from './adapters'
import { snapTrip } from './routing'

export type Source = 'api' | 'mock'
interface FleetData {
  source: Source            // what the user chose
  live: boolean             // true when live API data is on screen
  offline: boolean          // chose API but it can't be reached
  error: string | null
  version: number           // bumps on every data refresh (pages re-render on it)
  lastSync: Date | null
  setSource: (s: Source) => void
  refresh: () => Promise<void>
  review: (alertId: number, action: 'start_review' | 'confirm' | 'dismiss', note: string | undefined, current: AlertStatus) => Promise<void>
  addVehicle: (v: Vehicle) => void
  addDriver: (d: Driver) => void
}

const Ctx = createContext<FleetData | null>(null)
const KEY = 'meeltech.source'
const initialSource = (): Source => {
  const saved = localStorage.getItem(KEY)
  if (saved === 'api' || saved === 'mock') return saved
  return import.meta.env.VITE_DATA_SOURCE === 'api' ? 'api' : 'mock'
}

export function DataProvider({ children }: { children: ReactNode }) {
  const [source, setSourceState] = useState<Source>(initialSource)
  const [live, setLive] = useState(false)
  const [offline, setOffline] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [version, setVersion] = useState(0)
  const [lastSync, setLastSync] = useState<Date | null>(null)
  const tick = useRef(0)
  const busy = useRef(false)
  const liveRef = useRef(false)
  const again = useRef(false)
  const demoSnapped = useRef(false)
  const sourceRef = useRef<Source>(source)
  sourceRef.current = source

  const show = useCallback((ds: Dataset, src: Source) => {
    applyDataset(ds, src); setVersion(v => v + 1)
    // demo data: put the sample trips on real streets once (OSRM, cached); keeps the curved line if offline
    if (src === 'mock' && !demoSnapped.current) {
      demoSnapped.current = true
      void Promise.all(ds.trips.map(t => snapTrip(t, ds.vehicles.find(v => v.id === t.vehicleId), 'demo')))
        .then(r => { if (r.some(Boolean)) setVersion(v => v + 1); else demoSnapped.current = false })
    }
  }, [])

  const refresh = useCallback(async (): Promise<void> => {
    if (busy.current) { again.current = true; return } // a poll is running: refresh once more when it ends
    busy.current = true
    try {
      const ds = await loadLiveDataset(tick.current++ % 3 === 0)
      if (sourceRef.current !== 'api') return // switched to demo data while this request was running: drop it
      show(ds, 'api')
      liveRef.current = true
      setLive(true); setOffline(false); setError(null); setLastSync(new Date())
    } catch (e) {
      if (sourceRef.current !== 'api') return
      setError(e instanceof Error ? e.message : String(e))
      setOffline(true)
      if (!liveRef.current) show(demoDataset(), 'mock') // first load failed → demo data; a later blip keeps the last live data
    } finally {
      busy.current = false
    }
    if (again.current) { again.current = false; await refresh() }
  }, [show])

  useEffect(() => {
    if (source === 'mock') { show(demoDataset(), 'mock'); setLive(false); setOffline(false); setError(null); return }
    tick.current = 0
    void refresh()
    const t = setInterval(() => { void refresh() }, offline ? 15000 : 5000)
    return () => clearInterval(t)
  }, [source, offline, refresh, show])

  const setSource = (s: Source) => { localStorage.setItem(KEY, s); sourceRef.current = s; liveRef.current = false; setLive(false); setSourceState(s) }

  const review: FleetData['review'] = async (alertId, action, note, current) => {
    await reviewAlert(alertId, action, note, current)
    tick.current = 1 // skip tracks on this quick refresh
    await refresh()
  }

  const addVehicle = (v: Vehicle) => {
    appendVehicle(v)
    setVersion(x => x + 1)
  }

  const addDriver = (d: Driver) => {
    appendDriver(d)
    setVersion(x => x + 1)
  }

  return <Ctx.Provider value={{ source, live, offline, error, version, lastSync, setSource, refresh, review, addVehicle, addDriver }}>{children}</Ctx.Provider>
}

/** Subscribe a component to data refreshes; returns the source state. */
export function useFleet(): FleetData {
  const c = useContext(Ctx)
  if (!c) throw new Error('useFleet must be used inside <DataProvider>')
  return c
}
