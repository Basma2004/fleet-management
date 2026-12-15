import L from 'leaflet'
import maplibregl from 'maplibre-gl'
import 'maplibre-gl/dist/maplibre-gl.css'
import '@maplibre/maplibre-gl-leaflet'
// relative path: the package's "exports" field doesn't expose dist/, which is the build MapLibre loads
import rtlTextUrl from '../../node_modules/@mapbox/mapbox-gl-rtl-text/dist/mapbox-gl-rtl-text.js?url'
import { useEffect, useState } from 'react'
import { MapContainer, Marker, Polyline, TileLayer, Tooltip, useMap, useMapEvents } from 'react-leaflet'
import type { Trip, Vehicle } from '../data/types'
import { truck3dHtml } from './art/truck3d'
import { loadDashboardStyle } from './mapStyle'
import { statusColor } from './ui/Badges'
import { IconZoomIn, IconZoomOut } from './ui/icons'

/* Street map: OpenFreeMap vector tiles recoloured to the dashboard palette
   (see mapStyle.ts), drawn with MapLibre GL inside Leaflet. If the style can't
   load, it falls back to standard OpenStreetMap raster tiles below. */
const TILE_URL = 'https://tile.openstreetmap.org/{z}/{x}/{y}.png'
const ATTRIBUTION = '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors'
/* Satellite imagery: Esri World Imagery (free with attribution for development). */
const SAT_URL = 'https://server.arcgisonline.com/ArcGIS/rest/services/World_Imagery/MapServer/tile/{z}/{y}/{x}'
const SAT_ATTRIBUTION = 'Imagery &copy; Esri, Maxar, Earthstar Geographics'

/* Top-down rotating truck (see art/truck3d.ts), anchored at the center of the vehicle. */
function truckIcon(v: Vehicle, selected: boolean, alert: boolean, mini?: boolean, scale = 1) {
  const S = Math.round((mini ? (selected ? 42 : 34) : selected ? 54 : 44) * (selected ? Math.max(scale, 0.85) : scale))
  return L.divIcon({
    className: 'vehicle-marker',
    iconSize: [S, S], iconAnchor: [S / 2, S / 2],
    html: truck3dHtml({ status: statusColor[v.status], heading: v.heading, selected, alert, plate: mini ? undefined : v.plate, size: S }),
  })
}

function placeIcon(kind: 'from' | 'to', label: string, noLabel?: boolean) {
  const dot = kind === 'from'
    ? '<span style="width:12px;height:12px;border-radius:99px;background:#141517;border:3px solid #fff;box-shadow:0 1px 3px rgba(0,0,0,.4)"></span>'
    : '<span style="width:14px;height:14px;border-radius:4px;background:#fff;border:4px solid #141517;box-shadow:0 1px 3px rgba(0,0,0,.4)"></span>'
  return L.divIcon({
    className: 'vehicle-marker', iconSize: [0, 0], iconAnchor: [0, 0],
    html: `<div style="position:absolute;transform:translate(-50%,-50%);display:flex;flex-direction:column;align-items:center;gap:6px">
      ${noLabel ? '' : `<span style="white-space:nowrap;background:#fff;border-radius:10px;padding:4px 9px;font:600 11px 'Inter Variable','IBM Plex Sans Arabic',sans-serif;color:#141517;box-shadow:0 2px 8px rgba(0,0,0,.15);transform:translateY(-22px);position:absolute;bottom:0">${kind === 'from' ? 'From' : 'To'} · ${label}</span>`}
      ${dot}</div>`,
  })
}

/* Arabic/Hebrew labels need the RTL text plugin (shaping + right-to-left order),
   otherwise they draw reversed with disconnected letters. Loaded lazily, once. */
if (maplibregl.getRTLTextPluginStatus() === 'unavailable') {
  maplibregl.setRTLTextPlugin(rtlTextUrl, true).catch(e => console.warn('[basemap] rtl', e))
}

const VECTOR_ATTRIBUTION = '<a href="https://openfreemap.org">OpenFreeMap</a> &copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors'

/** Dashboard-toned vector basemap; renders the OSM raster fallback on failure. */
function DashboardBasemap() {
  const map = useMap()
  const [failed, setFailed] = useState(false)
  useEffect(() => {
    let layer: L.Layer | undefined
    let timer: ReturnType<typeof setTimeout> | undefined
    let onResize: (() => void) | undefined
    let alive = true
    loadDashboardStyle()
      .then(style => {
        if (!alive) return
        try {
          layer = L.maplibreGL({ style, attributionControl: false } as L.LeafletMaplibreGLOptions)
          layer.getAttribution = () => VECTOR_ATTRIBUTION
          layer.addTo(map)
          // If the vector map never finishes loading (worker/tiles blocked), use the raster fallback.
          const gl = (layer as L.MaplibreGL).getMaplibreMap()
          let ok = false
          gl.once('load', () => { ok = true })
          gl.on('error', e => console.warn('[basemap] maplibre error', e.error))
          // the leaflet plugin resizes its box on 'resize' (in an animation frame) but not the GL canvas
          onResize = () => requestAnimationFrame(() => requestAnimationFrame(() => {
            if (!alive || !layer) return
            gl.resize()
            ;(layer as unknown as { _update?: () => void })._update?.()
          }))
          map.on('resize', onResize)
          if (import.meta.env.DEV) (window as unknown as { __basemap?: unknown }).__basemap = gl
          timer = setTimeout(() => {
            if (ok || !alive) return
            if (layer) map.removeLayer(layer)
            layer = undefined
            setFailed(true)
          }, 10000)
        } catch (e) { // e.g. WebGL unavailable
          console.error('[basemap] vector map failed', e)
          // onAdd threw half-way: Leaflet still holds the layer and its event handlers, which
          // would crash on the next zoom. Detach it by hand (removeLayer would throw too).
          if (layer) {
            const l = layer as L.Layer & { getEvents?: () => L.LeafletEventHandlerFnMap; getContainer?: () => HTMLElement | undefined }
            for (const [type, fn] of Object.entries(l.getEvents?.() ?? {})) map.off(type, fn, l)
            l.getContainer?.()?.remove()
            delete (map as unknown as { _layers: Record<number, L.Layer> })._layers[L.Util.stamp(l)]
            layer = undefined
          }
          setFailed(true)
        }
      })
      .catch(() => alive && setFailed(true))
    return () => { alive = false; clearTimeout(timer); if (onResize) map.off('resize', onResize); if (layer) map.removeLayer(layer) }
  }, [map])
  return failed ? <TileLayer url={TILE_URL} attribution={ATTRIBUTION} maxZoom={19} /> : null
}

function Zoom() {
  const map = useMap()
  return (
    <div className="absolute bottom-4 left-4 z-[400] flex flex-col overflow-hidden rounded-full bg-white shadow-md">
      <button aria-label="Zoom in" onClick={() => map.zoomIn()} className="grid size-9 place-items-center hover:bg-canvas"><IconZoomIn className="size-4" /></button>
      <span className="mx-2 h-px bg-line" />
      <button aria-label="Zoom out" onClick={() => map.zoomOut()} className="grid size-9 place-items-center hover:bg-canvas"><IconZoomOut className="size-4" /></button>
    </div>
  )
}

function FitTrip({ trip, padLeft, pad }: { trip?: Trip; padLeft: number; pad: number }) {
  const map = useMap()
  useEffect(() => {
    if (!trip) return
    const fit = () => {
      map.invalidateSize()
      map.fitBounds(L.latLngBounds(trip.route), {
        paddingTopLeft: [Math.max(padLeft, pad), pad],
        paddingBottomRight: [pad, pad],
        maxZoom: 15,
        animate: true,
        duration: 0.65,
      })
    }
    fit()
    const t1 = setTimeout(fit, 150)
    const t2 = setTimeout(fit, 320)
    return () => { clearTimeout(t1); clearTimeout(t2) }
  }, [trip?.id, trip?.route.length]) // refit when the straight placeholder is replaced by the road route
  return null
}
/* Leaflet only measures its box on mount: re-measure whenever the container resizes
   (grid reflow, panels opening), otherwise tiles cover only part of the map. */
function AutoResize() {
  const map = useMap()
  useEffect(() => {
    if (import.meta.env.DEV) (window as unknown as { __leaflet?: L.Map }).__leaflet = map // dev-only handle for debugging
  }, [map])
  useEffect(() => {
    const ro = new ResizeObserver(() => map.invalidateSize({ animate: false }))
    ro.observe(map.getContainer())
    return () => ro.disconnect()
  }, [map])
  return null
}
/** Trucks shrink when zoomed out so a city-wide view doesn't turn into a pile of icons. */
function useZoomScale() {
  const map = useMap()
  const [z, setZ] = useState(() => map.getZoom())
  useMapEvents({ zoomend: () => setZ(map.getZoom()) })
  return z >= 14 ? 1 : z >= 13 ? 0.9 : z >= 12 ? 0.78 : 0.64
}
function Trucks({ vehicles, selected, alertIds, onSelect, mini }: {
  vehicles: Vehicle[]; selected: string; alertIds: Set<string>; onSelect: (id: string) => void; mini?: boolean
}) {
  const scale = useZoomScale()
  return (
    <>
      {vehicles.map(v => (
        <Marker key={v.id} position={[v.lat, v.lng]}
          icon={truckIcon(v, v.id === selected, alertIds.has(v.id), mini, scale)}
          zIndexOffset={v.id === selected ? 1000 : Math.round((90 - v.lat) * 100)} // nearer (south) trucks drawn on top
          eventHandlers={{ click: () => onSelect(v.id) }}>
          {v.id !== selected && <Tooltip direction="top" offset={[0, -36 * scale]} className="!rounded-lg !font-mono !text-[11px]">{v.plate}</Tooltip>}
        </Marker>
      ))}
    </>
  )
}
function FlyTo({ to }: { to?: [number, number] }) {
  const map = useMap()
  useEffect(() => { if (to) map.flyTo(to, Math.max(map.getZoom(), 13), { duration: 0.6 }) }, [to?.[0], to?.[1]])
  return null
}

export function FleetMap({ vehicles, selected, onSelect, alertIds, trip, follow, padLeft = 40, zoom = 12, satellite, mini }: {
  vehicles: Vehicle[]; selected: string; onSelect: (id: string) => void; alertIds: Set<string>
  trip?: Trip; follow?: boolean; padLeft?: number; zoom?: number; satellite?: boolean; mini?: boolean
}) {
  const sel = vehicles.find(v => v.id === selected)
  // route split at the vehicle: covered (solid blue) up to it, remaining (light blue, dashed) after it
  const onTrip = trip ? vehicles.find(v => v.id === trip.vehicleId) : undefined
  const here: [number, number] | undefined = onTrip ? [onTrip.lat, onTrip.lng] : undefined
  const covered = trip ? [...trip.route.slice(0, trip.splitAt + 1), ...(here ? [here] : [])] : []
  const remaining = trip ? [...(here ? [here] : []), ...trip.route.slice(trip.splitAt + 1)] : []
  const line = { lineCap: 'round', lineJoin: 'round', smoothFactor: 1.5 } as const
  return (
    <MapContainer center={[30.045, 31.245]} zoom={zoom} zoomControl={false} scrollWheelZoom className="size-full">
      {satellite
        ? <TileLayer key="sat" url={SAT_URL} attribution={SAT_ATTRIBUTION} maxZoom={19} />
        : <DashboardBasemap key="map" />}
      {trip && (
        <>
          {/* remaining: solid gray · covered: solid black (#141517) on a thin white halo */}
          <Polyline positions={remaining} smoothFactor={line.smoothFactor} pathOptions={{ ...line, color: '#FFFFFF', weight: mini ? 6 : 8, opacity: 0.7 }} />
          <Polyline positions={remaining} smoothFactor={line.smoothFactor} pathOptions={{ ...line, color: '#9CA3AF', weight: mini ? 4 : 5 }} />
          <Polyline positions={covered} smoothFactor={line.smoothFactor} pathOptions={{ ...line, color: '#FFFFFF', weight: mini ? 7 : 9.5, opacity: 0.95 }} />
          <Polyline positions={covered} smoothFactor={line.smoothFactor} pathOptions={{ ...line, color: '#141517', weight: mini ? 4.5 : 6 }} />
          <Marker position={[trip.origin.lat, trip.origin.lng]} icon={placeIcon('from', trip.origin.name, mini)} interactive={false} />
          <Marker position={[trip.destination.lat, trip.destination.lng]} icon={placeIcon('to', trip.destination.name, mini)} interactive={false} />
          <FitTrip trip={trip} padLeft={padLeft} pad={mini ? 14 : 40} />
        </>
      )}
      <Trucks vehicles={vehicles} selected={selected} alertIds={alertIds} onSelect={onSelect} mini={mini} />
      <AutoResize />
      {follow && !trip && <FlyTo to={sel ? [sel.lat, sel.lng] : undefined} />}
      {!mini && <Zoom />}
    </MapContainer>
  )
}
