/* Top-down (bird's-eye view) cargo truck map marker, drawn for MeelTech.
   Faces North (0°) and rotates smoothly to match the vehicle's heading on the road.
   Returns HTML for a Leaflet divIcon; anchored at the center of the vehicle. */

export interface Truck3dOptions {
  status: string      // status colour (ok / warn / parked / offline)
  heading: number     // degrees, 0 = north, clockwise
  selected: boolean
  alert: boolean
  plate?: string      // shown in a pill above the truck when selected
  size?: number       // width & height in px (default 44, 54 when selected)
}

/** Top-down truck facing North (up) in a 48 × 48 viewBox, centered at (24, 24). */
function truckBody() {
  return `
    <!-- side mirrors -->
    <rect x="11.5" y="9.5" width="2.5" height="3.2" rx="1" fill="#2C3035"/>
    <rect x="34" y="9.5" width="2.5" height="3.2" rx="1" fill="#2C3035"/>
    <!-- cab (front) -->
    <path d="M15 10.5 Q15 6 19 6 L29 6 Q33 6 33 10.5 L33 15.5 L15 15.5 Z" fill="#141517"/>
    <!-- headlights -->
    <rect x="16.5" y="5.6" width="3.2" height="1.4" rx="0.6" fill="#FDE68A"/>
    <rect x="28.3" y="5.6" width="3.2" height="1.4" rx="0.6" fill="#FDE68A"/>
    <!-- windshield -->
    <path d="M16.8 9.2 Q24 7.6 31.2 9.2 L30.2 12.2 Q24 11.2 17.8 12.2 Z" fill="#8EA2B6"/>
    <path d="M18.2 9.5 L21.5 9 L20.2 11.7 L18.5 11.9 Z" fill="#FFFFFF" opacity="0.45"/>
    <!-- cargo box -->
    <rect x="14" y="15.2" width="20" height="26.3" rx="2.4" fill="#FFFFFF" stroke="#9CA3AF" stroke-width="0.9"/>
    <rect x="15.8" y="17" width="16.4" height="22.7" rx="1.4" fill="#F3F5F8"/>
    <!-- roof ribs -->
    <path d="M16 22.5 L32 22.5 M16 28.2 L32 28.2 M16 33.9 L32 33.9" stroke="#DFE4EA" stroke-width="0.8"/>
    <!-- rear tail lights -->
    <rect x="15.5" y="40.6" width="2.8" height="1.2" rx="0.5" fill="#EF4444"/>
    <rect x="29.7" y="40.6" width="2.8" height="1.2" rx="0.5" fill="#EF4444"/>`
}

export function truck3dHtml({ heading, selected, alert, plate, size }: Truck3dOptions) {
  const S = size ?? (selected ? 54 : 44)
  const angle = ((heading % 360) + 360) % 360
  return `
<div style="position:relative;width:${S}px;height:${S}px">
  ${selected && plate ? `<span style="position:absolute;left:50%;bottom:${S + 2}px;transform:translateX(-50%);white-space:nowrap;background:#141517;border-radius:999px;padding:2px 8px;font:600 11px 'Inter Variable','IBM Plex Sans Arabic',sans-serif;color:#FFFFFF;box-shadow:0 2px 8px rgba(0,0,0,.22)">${plate}</span>` : ''}
  <svg width="${S}" height="${S}" viewBox="0 0 48 48" style="overflow:visible;display:block">
    ${selected ? `<circle cx="24" cy="24" r="23" fill="#5ED3D1" opacity=".24"/><circle cx="24" cy="24" r="23" fill="none" stroke="#5ED3D1" stroke-width="1.4" opacity=".85"/>` : ''}
    <g transform="rotate(${angle} 24 24)">
      <rect x="14.2" y="7" width="20.4" height="36" rx="4" fill="#141517" opacity=".20"/>
      <g style="filter:drop-shadow(0 1px 1.5px rgba(20,21,23,.28))">${truckBody()}</g>
    </g>
    ${alert ? `<g><circle cx="40" cy="8" r="6" fill="#EF4444" stroke="#FFFFFF" stroke-width="1.6"/><path d="M40 5 L40 8.5" stroke="#fff" stroke-width="1.8" stroke-linecap="round"/><circle cx="40" cy="10.8" r="1" fill="#fff"/></g>` : ''}
  </svg>
</div>`
}
