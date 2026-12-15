import { useEffect, useState, type FormEvent, type ReactNode } from 'react'
import { useFleet } from '../../api/DataProvider'
import type { Driver, DriverStatus, MotionStatus, Vehicle } from '../../data/types'
import { useI18n } from '../../lib/i18n'
import { IconX } from '../ui/icons'

function ModalShell({ open, onClose, title, subtitle, children }: {
  open: boolean
  onClose: () => void
  title: string
  subtitle: string
  children: ReactNode
}) {
  useEffect(() => {
    if (!open) return
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape') onClose() }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [open, onClose])

  if (!open) return null
  return (
    <div
      className="fixed inset-0 z-[1000] flex items-center justify-center bg-ink/40 p-4 backdrop-blur-[2px]"
      onMouseDown={e => { if (e.target === e.currentTarget) onClose() }}
    >
      <div
        role="dialog"
        aria-modal="true"
        aria-label={title}
        className="w-full max-w-[480px] rounded-[22px] border border-line/80 bg-card p-6 shadow-2xl"
      >
        <div className="mb-5 flex items-start justify-between gap-3">
          <div>
            <h2 className="text-[19px] font-semibold tracking-tight text-ink">{title}</h2>
            <p className="mt-0.5 text-[12.5px] text-ink-2">{subtitle}</p>
          </div>
          <button
            type="button"
            onClick={onClose}
            aria-label="Close"
            className="grid size-8 place-items-center rounded-full bg-canvas text-ink-2 transition-colors hover:text-ink"
          >
            <IconX className="size-4" />
          </button>
        </div>
        {children}
      </div>
    </div>
  )
}

const fieldCls = 'mt-1.5 h-10 w-full rounded-xl border border-line bg-canvas/50 px-3 text-[13px] text-ink outline-none transition-colors focus:border-ink focus:bg-card'
const labelCls = 'block text-[12px] font-medium text-ink-2'

export function AddVehicleModal({ open, onClose }: { open: boolean; onClose: () => void }) {
  const { addVehicle } = useFleet()
  const { isAr } = useI18n()
  const [plate, setPlate] = useState('')
  const [make, setMake] = useState('Toyota')
  const [model, setModel] = useState('Hilux')
  const [year, setYear] = useState('2024')
  const [type, setType] = useState<Vehicle['type']>('Pickup')
  const [fuelType, setFuelType] = useState<Vehicle['fuelType']>('Diesel')
  const [status, setStatus] = useState<MotionStatus>('parked')
  const [odometer, setOdometer] = useState('12000')
  const [vin, setVin] = useState('')

  const handleSubmit = (e: FormEvent) => {
    e.preventDefault()
    const cleanPlate = plate.trim().toUpperCase()
    if (!cleanPlate) return
    const odoNum = Math.max(0, Number(odometer) || 0)
    const nowIso = new Date().toISOString()
    const newVehicle: Vehicle = {
      id: `v-${Date.now()}`,
      vin: vin.trim().toUpperCase() || `MT${Date.now().toString().slice(-11)}`,
      plate: cleanPlate,
      make: make.trim() || 'Toyota',
      model: model.trim() || 'Hilux',
      year: Math.max(1990, Number(year) || 2024),
      type,
      lifecycle: 'active',
      engineHours: Math.round(odoNum / 38),
      driverId: null,
      status,
      lat: 30.0444 + (Math.random() - 0.5) * 0.04,
      lng: 31.2357 + (Math.random() - 0.5) * 0.04,
      heading: Math.round(Math.random() * 360),
      lastServiceKm: Math.max(0, odoNum - 2500),
      serviceIntervalKm: 10000,
      fuelType,
      registeredAt: nowIso.slice(0, 10),
      obd: {
        ts: nowIso,
        speedKmh: status === 'moving' ? 54 : 0,
        rpm: status === 'moving' ? 2100 : status === 'idle' ? 800 : 0,
        coolantC: status === 'offline' ? 0 : 86,
        engineLoadPct: status === 'moving' ? 42 : 0,
        throttlePct: status === 'moving' ? 28 : 0,
        fuelLevelPct: 85,
        batteryV: 13.8,
        odometerKm: odoNum,
        dtc: [],
      },
    }
    addVehicle(newVehicle)
    setPlate('')
    setVin('')
    onClose()
  }

  return (
    <ModalShell
      open={open}
      onClose={onClose}
      title={isAr ? 'إضافة مركبة جديدة' : 'Add new vehicle'}
      subtitle={isAr ? 'أدخل بيانات المركبة ليتم إضافتها مباشرة إلى الأسطول.' : 'Enter the vehicle details to register it in your fleet.'}
    >
      <form onSubmit={handleSubmit} className="space-y-3.5">
        <div className="grid grid-cols-2 gap-3">
          <div>
            <label className={labelCls}>{isAr ? 'رقم اللوحة *' : 'Plate number *'}</label>
            <input required value={plate} onChange={e => setPlate(e.target.value)} placeholder="CAI 9042" className={fieldCls} />
          </div>
          <div>
            <label className={labelCls}>{isAr ? 'النوع' : 'Vehicle type'}</label>
            <select value={type} onChange={e => setType(e.target.value as Vehicle['type'])} className={fieldCls}>
              <option value="Pickup">{isAr ? 'بيك أب' : 'Pickup'}</option>
              <option value="Van">{isAr ? 'فان' : 'Van'}</option>
              <option value="Light truck">{isAr ? 'شاحنة خفيفة' : 'Light truck'}</option>
              <option value="Minibus">{isAr ? 'ميني باص' : 'Minibus'}</option>
            </select>
          </div>
        </div>

        <div className="grid grid-cols-3 gap-3">
          <div>
            <label className={labelCls}>{isAr ? 'الماركة' : 'Make'}</label>
            <input required value={make} onChange={e => setMake(e.target.value)} placeholder="Toyota" className={fieldCls} />
          </div>
          <div>
            <label className={labelCls}>{isAr ? 'الموديل' : 'Model'}</label>
            <input required value={model} onChange={e => setModel(e.target.value)} placeholder="Hilux" className={fieldCls} />
          </div>
          <div>
            <label className={labelCls}>{isAr ? 'السنة' : 'Year'}</label>
            <input type="number" min={1995} max={2030} value={year} onChange={e => setYear(e.target.value)} className={fieldCls} />
          </div>
        </div>

        <div className="grid grid-cols-3 gap-3">
          <div>
            <label className={labelCls}>{isAr ? 'الحالة' : 'Status'}</label>
            <select value={status} onChange={e => setStatus(e.target.value as MotionStatus)} className={fieldCls}>
              <option value="parked">{isAr ? 'مركونة' : 'Parked'}</option>
              <option value="moving">{isAr ? 'متحركة' : 'Moving'}</option>
              <option value="idle">{isAr ? 'متوقفة' : 'Idle'}</option>
              <option value="offline">{isAr ? 'غير متصلة' : 'Offline'}</option>
            </select>
          </div>
          <div>
            <label className={labelCls}>{isAr ? 'نوع الوقود' : 'Fuel type'}</label>
            <select value={fuelType} onChange={e => setFuelType(e.target.value as Vehicle['fuelType'])} className={fieldCls}>
              <option value="Diesel">{isAr ? 'ديزل' : 'Diesel'}</option>
              <option value="Petrol">{isAr ? 'بنزين' : 'Petrol'}</option>
            </select>
          </div>
          <div>
            <label className={labelCls}>{isAr ? 'العداد (كم)' : 'Odometer (km)'}</label>
            <input type="number" min={0} value={odometer} onChange={e => setOdometer(e.target.value)} className={fieldCls} />
          </div>
        </div>

        <div>
          <label className={labelCls}>{isAr ? 'رقم الشاسيه (VIN - اختياري)' : 'VIN (optional)'}</label>
          <input value={vin} onChange={e => setVin(e.target.value)} placeholder="JTF04807919EG99" className={fieldCls} />
        </div>

        <div className="flex items-center justify-end gap-2 pt-3">
          <button type="button" onClick={onClose} className="h-10 rounded-full bg-canvas px-4 text-[13px] font-medium text-ink-2 hover:text-ink">
            {isAr ? 'إلغاء' : 'Cancel'}
          </button>
          <button type="submit" className="h-10 rounded-full bg-ink px-5 text-[13px] font-medium text-white hover:bg-ink/90">
            {isAr ? 'إضافة المركبة' : 'Add vehicle'}
          </button>
        </div>
      </form>
    </ModalShell>
  )
}

export function AddDriverModal({ open, onClose }: { open: boolean; onClose: () => void }) {
  const { addDriver } = useFleet()
  const { isAr } = useI18n()
  const [name, setName] = useState('')
  const [phone, setPhone] = useState('+20 10 ')
  const [licenseNumber, setLicenseNumber] = useState('')
  const [licenseExpiry, setLicenseExpiry] = useState('2028-06-30')
  const [status, setStatus] = useState<DriverStatus>('Available')

  const handleSubmit = (e: FormEvent) => {
    e.preventDefault()
    const cleanName = name.trim()
    if (!cleanName) return
    const newDriver: Driver = {
      id: `d-${Date.now()}`,
      name: cleanName,
      phone: phone.trim() || '+20 100 000 0000',
      licenseNumber: licenseNumber.trim().toUpperCase() || `EG-${Math.floor(100000 + Math.random() * 900000)}`,
      licenseExpiry: licenseExpiry || '2028-06-30',
      status,
      riskScore: 24,
      tripsThisWeek: 0,
      kmThisWeek: 0,
      events: { overspeed: 0, harshBraking: 0, highRpm: 0, idleMin: 0 },
      riskTrend: [28, 27, 26, 25, 25, 24, 24, 24],
    }
    addDriver(newDriver)
    setName('')
    setPhone('+20 10 ')
    setLicenseNumber('')
    onClose()
  }

  return (
    <ModalShell
      open={open}
      onClose={onClose}
      title={isAr ? 'إضافة سائق جديد' : 'Add new driver'}
      subtitle={isAr ? 'أدخل بيانات السائق ورخصة القيادة لإضافته إلى الفريق.' : 'Enter the driver profile and license details.'}
    >
      <form onSubmit={handleSubmit} className="space-y-3.5">
        <div>
          <label className={labelCls}>{isAr ? 'الاسم الكامل *' : 'Full name *'}</label>
          <input required value={name} onChange={e => setName(e.target.value)} placeholder={isAr ? 'مثال: كريم منصور' : 'e.g. Karim Mansour'} className={fieldCls} />
        </div>

        <div className="grid grid-cols-2 gap-3">
          <div>
            <label className={labelCls}>{isAr ? 'رقم الهاتف *' : 'Phone number *'}</label>
            <input required value={phone} onChange={e => setPhone(e.target.value)} placeholder="+20 10 2345 6789" className={fieldCls} />
          </div>
          <div>
            <label className={labelCls}>{isAr ? 'الحالة' : 'Status'}</label>
            <select value={status} onChange={e => setStatus(e.target.value as DriverStatus)} className={fieldCls}>
              <option value="Available">{isAr ? 'متاح' : 'Available'}</option>
              <option value="OnTrip">{isAr ? 'في رحلة' : 'On trip'}</option>
              <option value="OffDuty">{isAr ? 'خارج الخدمة' : 'Off duty'}</option>
            </select>
          </div>
        </div>

        <div className="grid grid-cols-2 gap-3">
          <div>
            <label className={labelCls}>{isAr ? 'رقم الرخصة *' : 'License number *'}</label>
            <input required value={licenseNumber} onChange={e => setLicenseNumber(e.target.value)} placeholder="EG-784512" className={fieldCls} />
          </div>
          <div>
            <label className={labelCls}>{isAr ? 'انتهاء الرخصة' : 'License expiry'}</label>
            <input type="date" value={licenseExpiry} onChange={e => setLicenseExpiry(e.target.value)} className={fieldCls} />
          </div>
        </div>

        <div className="flex items-center justify-end gap-2 pt-3">
          <button type="button" onClick={onClose} className="h-10 rounded-full bg-canvas px-4 text-[13px] font-medium text-ink-2 hover:text-ink">
            {isAr ? 'إلغاء' : 'Cancel'}
          </button>
          <button type="submit" className="h-10 rounded-full bg-ink px-5 text-[13px] font-medium text-white hover:bg-ink/90">
            {isAr ? 'إضافة السائق' : 'Add driver'}
          </button>
        </div>
      </form>
    </ModalShell>
  )
}
