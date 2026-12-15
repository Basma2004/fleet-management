/* Side-view vehicle illustrations, drawn for MeelTech (no third-party artwork,
   so there is no licence to worry about). One per vehicle type in the fleet.
   All face right and share the same ground line, scale and light source. */
import { useId } from 'react'
import type { Vehicle } from '../../data/types'

type T = Vehicle['type']

function Wheel({ x }: { x: number }) {
  return (
    <g>
      <circle cx={x} cy={96} r={14} fill="#16181B" />
      <circle cx={x} cy={96} r={8.5} fill="#C9CED6" />
      <circle cx={x} cy={96} r={6.5} fill="#E9ECF0" />
      {[0, 72, 144, 216, 288].map(a => (
        <circle key={a} cx={x + 4 * Math.cos((a * Math.PI) / 180)} cy={96 + 4 * Math.sin((a * Math.PI) / 180)} r={1} fill="#9AA1AB" />
      ))}
      <circle cx={x} cy={96} r={1.8} fill="#6B7280" />
    </g>
  )
}
const Arch = ({ x }: { x: number }) => <path d={`M${x - 19},92 a19,19 0 0 1 38,0 Z`} fill="#2A2E33" />

export function VehicleArt({ type, className }: { type: T; className?: string }) {
  const id = useId().replace(/:/g, '')
  const body = `url(#b${id})`, glass = `url(#g${id})`
  const stroke = '#CBD2DB'
  return (
    <svg viewBox="0 0 260 120" className={className} role="img" aria-label={type}>
      <defs>
        <linearGradient id={`b${id}`} x1="0" y1="0" x2="0" y2="1">
          <stop offset="0" stopColor="#FFFFFF" /><stop offset=".62" stopColor="#F7F8FA" /><stop offset="1" stopColor="#E3E7EC" />
        </linearGradient>
        <linearGradient id={`g${id}`} x1="0" y1="0" x2="1" y2="1">
          <stop offset="0" stopColor="#3B4652" /><stop offset=".55" stopColor="#1E252D" /><stop offset="1" stopColor="#11161B" />
        </linearGradient>
        <radialGradient id={`s${id}`} cx=".5" cy=".5" r=".5">
          <stop offset="0" stopColor="#000" stopOpacity=".22" /><stop offset="1" stopColor="#000" stopOpacity="0" />
        </radialGradient>
      </defs>
      <ellipse cx="128" cy="109" rx="122" ry="7" fill={`url(#s${id})`} />

      {type === 'Light truck' && (
        <g>
          {/* chassis */}
          <rect x="14" y="84" width="200" height="8" rx="2" fill="#2A2E33" />
          {/* box */}
          <rect x="8" y="14" width="158" height="72" rx="3" fill={body} stroke={stroke} />
          {[48, 88, 128].map(x => <line key={x} x1={x} y1="16" x2={x} y2="84" stroke="#E6E9EE" />)}
          <rect x="8" y="76" width="158" height="3" fill="#5ED3D1" />
          {/* cab */}
          <path d="M170,86 V34 Q170,26 178,26 H210 Q218,26 222,34 L236,60 Q240,66 240,74 V86 Z" fill={body} stroke={stroke} />
          <path d="M184,32 H209 Q213,32 216,37 L228,58 H184 Z" fill={glass} />
          <path d="M187,34 L198,34 L190,52 L187,52 Z" fill="#fff" opacity=".12" />
          <line x1="181" y1="62" x2="181" y2="84" stroke={stroke} />
          <rect x="196" y="64" width="8" height="2.2" rx="1" fill="#9AA1AB" />
          <path d="M232,68 h7 v6 h-7 z" fill="#FCE7B0" stroke="#E7C36A" strokeWidth=".6" />
          <rect x="226" y="82" width="16" height="7" rx="2" fill="#2A2E33" />
          <Arch x={60} /><Arch x={206} />
          <Wheel x={60} /><Wheel x={206} />
        </g>
      )}

      {type === 'Van' && (
        <g>
          <path d="M10,88 V30 Q10,20 22,20 H170 Q182,20 190,30 L226,58 Q244,62 246,74 V88 Z" fill={body} stroke={stroke} />
          <path d="M176,28 Q184,28 190,34 L218,56 H176 Z" fill={glass} />
          <path d="M180,31 L188,31 L184,50 L180,50 Z" fill="#fff" opacity=".12" />
          <rect x="128" y="30" width="40" height="24" rx="3" fill={glass} />
          <line x1="122" y1="26" x2="122" y2="86" stroke={stroke} />
          <line x1="172" y1="58" x2="172" y2="86" stroke={stroke} />
          <rect x="10" y="74" width="236" height="3" fill="#5ED3D1" />
          <rect x="160" y="62" width="8" height="2.2" rx="1" fill="#9AA1AB" />
          <path d="M238,66 h7 v6 h-7 z" fill="#FCE7B0" stroke="#E7C36A" strokeWidth=".6" />
          <rect x="8" y="84" width="240" height="6" rx="2" fill="#D9DEE4" />
          <Arch x={56} /><Arch x={200} />
          <Wheel x={56} /><Wheel x={200} />
        </g>
      )}

      {type === 'Minibus' && (
        <g>
          <path d="M8,88 V26 Q8,16 20,16 H180 Q192,16 200,26 L232,58 Q246,62 248,74 V88 Z" fill={body} stroke={stroke} />
          {[22, 62, 102, 142].map(x => <rect key={x} x={x} y="26" width="34" height="24" rx="3" fill={glass} />)}
          <path d="M184,24 Q192,24 198,30 L224,56 H184 Z" fill={glass} />
          <path d="M188,27 L195,27 L192,48 L188,48 Z" fill="#fff" opacity=".12" />
          <line x1="180" y1="56" x2="180" y2="86" stroke={stroke} />
          <line x1="138" y1="54" x2="138" y2="86" stroke={stroke} />
          <rect x="8" y="72" width="240" height="3" fill="#5ED3D1" />
          <path d="M240,66 h7 v6 h-7 z" fill="#FCE7B0" stroke="#E7C36A" strokeWidth=".6" />
          <rect x="6" y="84" width="244" height="6" rx="2" fill="#D9DEE4" />
          <Arch x={54} /><Arch x={204} />
          <Wheel x={54} /><Wheel x={204} />
        </g>
      )}

      {type === 'Pickup' && (
        <g>
          <path d="M8,88 V56 H126 V36 Q126,28 134,28 H178 Q186,28 192,34 L210,56 Q236,58 246,68 V88 Z" fill={body} stroke={stroke} />
          <path d="M136,34 H176 Q181,34 185,38 L200,56 H136 Z" fill={glass} />
          <path d="M140,36 L148,36 L143,52 L140,52 Z" fill="#fff" opacity=".12" />
          <line x1="164" y1="34" x2="164" y2="56" stroke="#11161B" strokeWidth="3" />
          <line x1="164" y1="58" x2="164" y2="86" stroke={stroke} />
          <line x1="126" y1="56" x2="126" y2="86" stroke={stroke} />
          <rect x="8" y="56" width="118" height="4" fill="#E6E9EE" />
          <rect x="8" y="72" width="238" height="3" fill="#5ED3D1" />
          <rect x="176" y="62" width="8" height="2.2" rx="1" fill="#9AA1AB" />
          <path d="M238,68 h7 v6 h-7 z" fill="#FCE7B0" stroke="#E7C36A" strokeWidth=".6" />
          <rect x="6" y="84" width="244" height="6" rx="2" fill="#2A2E33" />
          <Arch x={52} /><Arch x={204} />
          <Wheel x={52} /><Wheel x={204} />
        </g>
      )}
    </svg>
  )
}
