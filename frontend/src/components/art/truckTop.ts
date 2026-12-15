/* Top-down truck marker (seen from above, like ride-hailing apps), drawn for
   MeelTech. Points up (north); rotate by GPS heading. Returns an SVG string
   for a Leaflet divIcon. */
export function truckTopSvg({ status, selected, alert }: { status: string; selected: boolean; alert: boolean }) {
  const s = selected ? 1.25 : 1
  const W = 64 * s
  return `
<svg width="${W}" height="${W}" viewBox="0 0 64 64" style="overflow:visible">
  ${selected ? `<circle cx="32" cy="32" r="30" fill="#5ED3D1" opacity=".22"/><circle cx="32" cy="32" r="20" fill="#5ED3D1" opacity=".25"/>` : ''}
  ${alert ? `<circle cx="32" cy="32" r="${selected ? 24 : 21}" fill="none" stroke="#EF4444" stroke-width="2.2" stroke-dasharray="4 3"/>` : ''}
  <g filter="drop-shadow(0 2px 2px rgba(0,0,0,.35))">
    <!-- cargo box -->
    <rect x="22.5" y="25" width="19" height="29" rx="2.2" fill="#FFFFFF" stroke="#C3CAD3" stroke-width=".8"/>
    <line x1="22.5" y1="34.5" x2="41.5" y2="34.5" stroke="#E3E7EC" stroke-width=".8"/>
    <line x1="22.5" y1="44" x2="41.5" y2="44" stroke="#E3E7EC" stroke-width=".8"/>
    <rect x="22.5" y="51.5" width="19" height="2.5" rx="1" fill="#5ED3D1"/>
    <!-- cab -->
    <rect x="23.5" y="10" width="17" height="14" rx="4.5" fill="#141517"/>
    <path d="M25.6 13.2 Q32 10.4 38.4 13.2 L37.4 17 Q32 15.4 26.6 17 Z" fill="#8FA3B5"/>
    <rect x="25.5" y="18.8" width="13" height="3.4" rx="1.4" fill="#2C3138"/>
    <rect x="20.8" y="14.2" width="2.8" height="1.6" rx=".8" fill="#141517"/>
    <rect x="40.4" y="14.2" width="2.8" height="1.6" rx=".8" fill="#141517"/>
    <rect x="25.2" y="10.4" width="3" height="1.2" rx=".6" fill="#FCE7B0"/>
    <rect x="35.8" y="10.4" width="3" height="1.2" rx=".6" fill="#FCE7B0"/>
  </g>
  <!-- status dot on the roof -->
  <circle cx="32" cy="39.5" r="3.6" fill="${status}" stroke="#fff" stroke-width="1.6"/>
</svg>`
}
