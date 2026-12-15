import { createContext, useContext, useEffect, useState, type ReactNode } from 'react'

export type Lang = 'en' | 'ar'

const KEY = 'meeltech.lang'

const ar: Record<string, string> = {
  // Navigation
  'Overview': 'نظرة عامة',
  'Live tracking': 'التتبع المباشر',
  'AI alerts': 'تنبيهات الذكاء الاصطناعي',
  'Vehicles': 'المركبات',
  'Drivers': 'السائقون',
  'Fuel analytics': 'تحليلات الوقود',
  'Maintenance': 'الصيانة',
  'Users & roles': 'المستخدمون والصلاحيات',
  'Security logs': 'سجلات الأمان',

  // Topbar & User menu
  'Search plate, driver, trip…': 'ابحث برقم اللوحة، السائق، الرحلة…',
  'Notifications': 'الإشعارات',
  'Admin': 'مدير النظام',
  'Settings': 'الإعدادات',
  'Sign out': 'تسجيل الخروج',

  // Statuses & Badges
  'All': 'الكل',
  'Moving': 'متحركة',
  'Idle': 'متوقفة',
  'Parked': 'مركونة',
  'Offline': 'غير متصلة',
  'HIGH': 'عالٍ',
  'MED': 'متوسط',
  'LOW': 'منخفض',
  'New': 'جديد',
  'In review': 'قيد المراجعة',
  'Confirmed': 'مؤكد',
  'Dismissed': 'مستبعد',

  // Overview Header & Controls
  'Good morning': 'صباح الخير',
  'Good afternoon': 'مساء الخير',
  'Good evening': 'مساء الخير',
  'Here is your fleet overview for today.': 'إليك ملخص أداء وحالة أسطولك لليوم.',
  'Today': 'اليوم',
  'Week': 'الأسبوع',
  'Month': 'الشهر',
  'Export report': 'تصدير التقرير',
  'Add vehicle': 'إضافة مركبة',

  // Overview KPIs
  'Active vehicles': 'المركبات النشطة',
  'High alerts': 'تنبيهات عالية',
  'Fuel today': 'الوقود اليوم',
  'Avg risk': 'متوسط المخاطرة',
  'open': 'مفتوح',
  'vs Fri': 'عن الجمعة',
  'since 08:00': 'منذ 08:00',
  'vs baseline': 'عن المعدل',
  'lower is safer': 'الأقل أكثر أماناً',
  'sample': 'بيانات تجريبية',

  // Overview Map & Alerts
  'Live telemetry': 'القياس عن بُعد المباشر',
  'Fleet map': 'خريطة الأسطول',
  'Show all': 'عرض الكل',
  'Needs attention': 'يحتاج اهتماماً',
  'All alerts': 'كل التنبيهات',
  'No open alerts right now.': 'لا توجد تنبيهات مفتوحة حالياً.',
  'Review alert': 'مراجعة التنبيه',
  'More alerts': 'تنبيهات أخرى',
  'score': 'الدرجة',

  // Alert titles
  'Possible fuel loss': 'احتمال فقدان وقود',
  'High consumption': 'استهلاك مرتفع',
  'Driving behaviour': 'سلوك القيادة',
  'Sensor check': 'فحص الحساس',
  'Overspeed': 'تجاوز السرعة',
  'Harsh braking': 'فرملة مفاجئة',
  'High RPM': 'دوران محرك مرتفع',

  // Overview Fuel / Status / Risk / Table
  'Fuel · OBD-II vs expected': 'الوقود · الفعلي مقابل المتوقع',
  'Consumption this week': 'الاستهلاك هذا الأسبوع',
  'Consumed': 'المستهلك',
  'Expected': 'المتوقع',
  'Fleet status': 'حالة الأسطول',
  'Live breakdown': 'التوزيع المباشر',
  'Driver safety · /100': 'سلامة السائقين · /100',
  'Highest risk': 'الأعلى مخاطرة',
  'Fleet snapshot': 'ملخص الأسطول',
  'Vehicle': 'المركبة',
  'Driver': 'السائق',
  'Status': 'الحالة',
  'Speed': 'السرعة',
  'RPM': 'الدوران',
  'Coolant': 'الحرارة',
  'Fuel': 'الوقود',
  'Battery': 'البطارية',
  'DTC': 'الأعطال',

  // Secondary Pages Headers
  'Alerts': 'التنبيهات',
  'Map': 'خريطة',
  'Satellite': 'قمر صناعي',
  'In transit': 'في الطريق',
  'Active trips': 'الرحلات النشطة',
  'Trip': 'الرحلة',
  'Live OBD': 'بيانات OBD',

  // System status (Topbar)
  'System status': 'حالة النظام',
  'Live API': 'بيانات حية',
  'Demo data': 'بيانات تجريبية',
  'Demo data (API offline)': 'بيانات تجريبية (الخادم غير متاح)',
  'Connecting…': 'جارٍ الاتصال…',
  'Vehicle service': 'خدمة المركبات',
  'Driver service': 'خدمة السائقين',
  'GPS tracking (MQTT)': 'تتبع GPS (MQTT)',
  'Trip service': 'خدمة الرحلات',
  'Fuel & OBD (AI alerts)': 'الوقود وOBD (تنبيهات الذكاء الاصطناعي)',
  'AI model (iforest_v1)': 'نموذج الذكاء الاصطناعي (iforest_v1)',
  'Live data': 'بيانات حية',
  'last sync': 'آخر تحديث',
  'Backend not reachable': 'الخادم غير متاح',
  'Showing demo data. Health is checked while this panel is open.': 'يتم عرض بيانات تجريبية. يتم فحص الخدمات أثناء فتح هذه اللوحة.',
  'Showing demo data.': 'يتم عرض بيانات تجريبية.',
  'checked': 'آخر فحص',
  'Frontend (React dashboard)': 'الواجهة (لوحة React)',
  'Vite dev proxy → backend': 'Vite proxy ← الخادم',
  'PostgreSQL · RabbitMQ · MQTT': 'PostgreSQL · RabbitMQ · MQTT',
  'via /health': 'عبر /health',
  'Last GPS fix': 'آخر موقع GPS',
  'Last AI alert': 'آخر تنبيه',
  'Data refresh': 'تحديث البيانات',
  'every 5 s': 'كل 5 ثوانٍ',
  'Show data sources': 'إظهار مصادر البيانات',
}

interface I18nValue {
  lang: Lang
  isAr: boolean
  setLang: (l: Lang) => void
  toggleLang: () => void
  t: (key: string) => string
}

const Ctx = createContext<I18nValue | null>(null)

function readInitialLang(): Lang {
  const saved = localStorage.getItem(KEY)
  return saved === 'ar' || saved === 'en' ? saved : 'en'
}

export function I18nProvider({ children }: { children: ReactNode }) {
  const [lang, setLangState] = useState<Lang>(readInitialLang)

  useEffect(() => {
    document.documentElement.lang = lang
    document.documentElement.dir = lang === 'ar' ? 'rtl' : 'ltr'
    localStorage.setItem(KEY, lang)
  }, [lang])

  const setLang = (l: Lang) => setLangState(l)
  const toggleLang = () => setLangState(l => (l === 'en' ? 'ar' : 'en'))
  const t = (key: string) => (lang === 'ar' ? ar[key] ?? key : key)

  return (
    <Ctx.Provider value={{ lang, isAr: lang === 'ar', setLang, toggleLang, t }}>
      {children}
    </Ctx.Provider>
  )
}

export function useI18n(): I18nValue {
  const ctx = useContext(Ctx)
  if (!ctx) throw new Error('useI18n must be used inside <I18nProvider>')
  return ctx
}
