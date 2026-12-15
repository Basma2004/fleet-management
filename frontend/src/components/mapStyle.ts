/* Dashboard-toned street map.
   Base: OpenFreeMap "positron" vector style (free, no key, OSM data),
   recoloured at load time so the map sits inside the dashboard palette:
   greyscale only: soft grey land, white streets and arterials, grey water.
   Any colour the rules below don't set is converted to grey (see toGrey). */
import type { StyleSpecification } from 'maplibre-gl'

export const STYLE_URL = 'https://tiles.openfreemap.org/styles/positron'

export const MAP_COLORS = {
  land: '#ECEEF1',
  residential: '#E9EBEE',
  park: '#E4E7EA',
  water: '#D5DCE4',
  building: '#E1E4E8',
  minor: '#FFFFFF',
  path: '#F4F5F7',
  major: '#FFFFFF',
  majorCase: '#D9DDE2',
  motorway: '#FFFFFF',
  motorwayCase: '#C9CED6',
  rail: '#D5DCE4',
  boundary: '#C9CED6',
  label: '#6B7280',
  labelHalo: '#F1F2F4',
}

type Rule = [RegExp, Record<string, unknown>]
const C = MAP_COLORS

/* First matching rule wins; ordered from most to least specific. */
const RULES: Rule[] = [
  [/^background$/, { 'background-color': C.land }],
  [/water/, { 'fill-color': C.water, 'line-color': C.water }],
  [/park|wood|grass|landcover|national/, { 'fill-color': C.park }],
  [/residential|landuse/, { 'fill-color': C.residential }],
  [/building/, { 'fill-color': C.building, 'fill-outline-color': '#D9DDE2' }],
  [/aeroway|airport/, { 'fill-color': '#E6E8EC', 'line-color': '#FFFFFF' }],
  [/motorway.*(casing|outline)/, { 'line-color': C.motorwayCase }],
  [/motorway/, { 'line-color': C.motorway }],
  [/(major|trunk|primary|secondary).*(casing|outline)/, { 'line-color': C.majorCase }],
  [/major|trunk|primary|secondary/, { 'line-color': C.major }],
  [/path|track|pedestrian|footway/, { 'line-color': C.path }],
  [/(minor|street|service|tertiary|highway|road|bridge|tunnel).*(casing|outline)/, { 'line-color': '#E3E6EA' }],
  [/minor|street|service|tertiary|highway|road|bridge|tunnel/, { 'line-color': C.minor }],
  [/rail/, { 'line-color': C.rail }],
  [/boundary/, { 'line-color': C.boundary }],
]

/* Converts any CSS colour string to the grey of the same lightness (alpha kept);
   the browser does the parsing (hex, rgb[a], hsl[a], names). */
let ctx: CanvasRenderingContext2D | null | undefined
function toGrey(color: string): string {
  ctx ??= document.createElement('canvas').getContext('2d')
  if (!ctx) return color
  ctx.fillStyle = '#000'
  ctx.fillStyle = color // invalid strings leave #000, so compare against the input
  const norm = ctx.fillStyle
  if (norm === '#000000' && !/^(#000|#000000|black|rgba?\(\s*0\s*,\s*0\s*,\s*0)/i.test(color.trim())) return color
  const m = norm.startsWith('#')
    ? [1, 3, 5].map(i => parseInt(norm.slice(i, i + 2), 16)).concat(1)
    : (norm.match(/[\d.]+/g) ?? []).map(Number)
  const [r, g, b, a = 1] = m
  const y = Math.round(0.299 * r + 0.587 * g + 0.114 * b)
  return a < 1 ? `rgba(${y},${y},${y},${a})` : `rgb(${y},${y},${y})`
}
/* Greys every colour string inside a paint value, including zoom expressions. */
function greyDeep(v: unknown): unknown {
  if (typeof v === 'string') return toGrey(v)
  if (Array.isArray(v)) return v.map((x, i) => (i === 0 && typeof x === 'string' ? x : greyDeep(x))) // keep operator names
  return v
}

export function recolor(style: StyleSpecification): StyleSpecification {
  for (const layer of style.layers) {
    const paint = ((layer as { paint?: Record<string, unknown> }).paint ??= {})
    if (layer.type === 'symbol') {
      paint['text-color'] = C.label
      paint['text-halo-color'] = C.labelHalo
      // road shields are coloured sprite images: hide them to keep the map greyscale
      if (/shield/.test(layer.id)) ((layer as { layout?: Record<string, unknown> }).layout ??= {}).visibility = 'none'
      continue
    }
    const rule = RULES.find(([re]) => re.test(layer.id))
    const set = new Set<string>()
    for (const [prop, value] of Object.entries(rule?.[1] ?? {})) {
      // only set properties that belong to this layer type (fill-*, line-*, background-*)
      if (prop.startsWith(layer.type + '-')) { paint[prop] = value; set.add(prop) }
    }
    // colours no rule set (unmatched layers, leftovers): force them to grey
    for (const [prop, value] of Object.entries(paint)) {
      if (prop.endsWith('-color') && !set.has(prop)) paint[prop] = greyDeep(value)
    }
    if (layer.type === 'raster') paint['raster-saturation'] = -1
  }
  return style
}

let cached: Promise<StyleSpecification> | null = null
export function loadDashboardStyle() {
  cached ??= fetch(STYLE_URL)
    .then(r => { if (!r.ok) throw new Error(`style ${r.status}`); return r.json() as Promise<StyleSpecification> })
    .then(recolor)
    .catch(e => { cached = null; throw e })
  return cached
}
