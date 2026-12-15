export function Logo({ compact = false }: { compact?: boolean }) {
  return compact
    ? <img src="/brand/meeltech-mark.svg" alt="MeelTech" className="h-7 w-auto" />
    : <img src="/brand/meeltech-logo.svg" alt="MeelTech" className="h-7 w-auto" />
}
