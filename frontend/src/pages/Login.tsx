import { useState, type FormEvent } from 'react'
import { useNavigate } from 'react-router-dom'
import { loginWithCredentials, requestPasswordReset } from '../api/auth'
import { IconArrow, IconCheck, IconLanguage } from '../components/ui/icons'
import { Logo } from '../components/ui/Logo'
import { cn } from '../lib/cn'
import { useI18n } from '../lib/i18n'

export default function Login() {
  const nav = useNavigate()
  const { isAr, toggleLang } = useI18n()
  const [email, setEmail] = useState('ganna@meeltech.io')
  const [pw, setPw] = useState('')
  const [totpCode, setTotpCode] = useState('')
  const [mfaRequired, setMfaRequired] = useState(false)
  const [showPw, setShowPw] = useState(false)
  const [remember, setRemember] = useState(true)
  const [busy, setBusy] = useState(false)
  const [offlineHint, setOfflineHint] = useState(false)
  const [error, setError] = useState('')
  const [resetMode, setResetMode] = useState(false)
  const [resetSent, setResetSent] = useState(false)

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault()
    if (!email.trim()) {
      setError(isAr ? 'يرجى إدخال البريد الإلكتروني.' : 'Please enter your work email.')
      return
    }
    if (!resetMode && !pw.trim()) {
      setError(isAr ? 'يرجى إدخال كلمة المرور.' : 'Please enter your password.')
      return
    }
    if (mfaRequired && !totpCode.trim()) {
      setError(isAr ? 'يرجى إدخال رمز التحقق الثنائي (6 أرقام).' : 'Please enter your 6-digit 2FA code.')
      return
    }

    setError('')
    setOfflineHint(false)
    setBusy(true)
    try {
      if (resetMode) {
        await requestPasswordReset(email.trim())
        setResetSent(true)
        return
      }
      const result = await loginWithCredentials(email.trim(), pw, {
        totpCode: mfaRequired ? totpCode.trim() : undefined,
        rememberMe: remember,
      })
      if (result.mfaRequired) {
        setMfaRequired(true)
        return
      }
      localStorage.setItem('meeltech.source', 'api')
      nav('/')
    } catch (err) {
      const msg = err instanceof Error ? err.message : String(err)
      const isNetwork = msg.includes('Failed to fetch') || msg.includes('HTTP 502') || msg.includes('HTTP 503') || msg.includes('ECONNREFUSED')
      setOfflineHint(isNetwork)
      setError(
        isNetwork
          ? (isAr ? 'خدمة المصادقة غير متصلة حالياً. يمكنك المتابعة بوضع العرض التجريبي.' : 'Auth service is unreachable. Start the backend or continue in Demo mode.')
          : msg,
      )
    } finally {
      setBusy(false)
    }
  }

  const continueDemo = () => {
    localStorage.setItem('meeltech.source', 'mock')
    nav('/')
  }

  const inputCls =
    'h-11 w-full rounded-xl border border-line bg-canvas/50 px-3.5 text-[14px] text-ink outline-none transition-colors placeholder:text-ink-3 focus:border-ink focus:bg-card'

  return (
    <div className="flex min-h-full items-center justify-center bg-canvas p-4">
      <div className="w-full max-w-[440px] rounded-[22px] border border-line/70 bg-card px-7 py-8 shadow-sm sm:px-9">
        {/* Top bar: Brand + Language switch */}
        <div className="flex items-center justify-between gap-3">
          <Logo />
          <button
            type="button"
            onClick={toggleLang}
            className="flex h-9 items-center gap-1.5 rounded-full border border-line/80 bg-canvas/60 px-3 text-[12px] font-medium text-ink transition-colors hover:border-ink-3 hover:bg-canvas"
          >
            <IconLanguage className="size-3.5 text-ink-2" />
            <span>{isAr ? 'EN' : 'العربية'}</span>
          </button>
        </div>

        {/* Form */}
        <div className="mt-8">
          <p className="eyebrow">{isAr ? 'بوابة إدارة الأسطول' : 'Fleet operations'}</p>
          <h1 className="mt-2 text-[26px] font-semibold leading-tight tracking-[-0.02em] text-ink">
            {resetMode
              ? (isAr ? 'استعادة كلمة المرور' : 'Reset your password')
              : mfaRequired
                ? (isAr ? 'التحقق الثنائي (2FA)' : 'Two-factor verification')
                : (isAr ? 'مرحباً بعودتك' : 'Welcome back')}
          </h1>
          <p className="mt-1.5 text-[13.5px] text-ink-2">
            {resetMode
              ? (isAr ? 'أدخل بريدك الإلكتروني وسنرسل لك رابط الاستعادة.' : 'Enter your work email and we will send a reset link.')
              : mfaRequired
                ? (isAr ? 'أدخل الرمز المكوّن من 6 أرقام من تطبيق المصادقة.' : 'Enter the 6-digit code from your authenticator app.')
                : (isAr ? 'سجّل الدخول لمتابعة المركبات، الوقود، والتنبيهات.' : 'Sign in to monitor vehicles, fuel, and live alerts.')}
          </p>

          {resetMode && resetSent ? (
            <div className="mt-6 rounded-2xl border border-mint/40 bg-mint-soft p-4">
              <div className="flex items-start gap-3">
                <span className="mt-0.5 grid size-6 shrink-0 place-items-center rounded-full bg-ink text-mint">
                  <IconCheck className="size-3.5" />
                </span>
                <div>
                  <p className="text-[13.5px] font-semibold text-ink">
                    {isAr ? 'تم إرسال رابط الاستعادة' : 'Reset link sent'}
                  </p>
                  <p className="mt-0.5 text-[12.5px] text-ink-2">
                    {isAr
                      ? `راجع بريدك (${email}) لإعادة تعيين كلمة المرور.`
                      : `Check ${email} for instructions to reset your password.`}
                  </p>
                </div>
              </div>
              <button
                type="button"
                onClick={() => { setResetMode(false); setResetSent(false) }}
                className="mt-4 h-10 w-full rounded-full bg-ink text-[13px] font-medium text-white hover:bg-ink/90"
              >
                {isAr ? 'العودة لتسجيل الدخول' : 'Back to sign in'}
              </button>
            </div>
          ) : (
            <form onSubmit={e => { void handleSubmit(e) }} className="mt-7 space-y-4">
              <div>
                <label className="block text-[12.5px] font-medium text-ink" htmlFor="email">
                  {isAr ? 'البريد الإلكتروني للعمل' : 'Work email'}
                </label>
                <input
                  id="email"
                  type="email"
                  autoComplete="email"
                  value={email}
                  onChange={e => { setEmail(e.target.value); setError(''); setMfaRequired(false) }}
                  placeholder="name@meeltech.io"
                  className={cn(inputCls, 'mt-1.5')}
                />
              </div>

              {!resetMode && (
                <div>
                  <div className="flex items-center justify-between">
                    <label className="text-[12.5px] font-medium text-ink" htmlFor="pw">
                      {isAr ? 'كلمة المرور' : 'Password'}
                    </label>
                    <button
                      type="button"
                      onClick={() => { setResetMode(true); setMfaRequired(false); setError('') }}
                      className="text-[12px] font-medium text-ink-2 underline-offset-2 hover:text-ink hover:underline"
                    >
                      {isAr ? 'نسيت كلمة المرور؟' : 'Forgot password?'}
                    </button>
                  </div>
                  <div className="relative mt-1.5">
                    <input
                      id="pw"
                      type={showPw ? 'text' : 'password'}
                      autoComplete="current-password"
                      value={pw}
                      onChange={e => { setPw(e.target.value); setError('') }}
                      placeholder="••••••••"
                      className={cn(inputCls, 'pe-14')}
                    />
                    <button
                      type="button"
                      onClick={() => setShowPw(s => !s)}
                      className="absolute end-3 top-1/2 -translate-y-1/2 text-[11.5px] font-medium text-ink-2 hover:text-ink"
                    >
                      {showPw ? (isAr ? 'إخفاء' : 'Hide') : (isAr ? 'إظهار' : 'Show')}
                    </button>
                  </div>
                </div>
              )}

              {!resetMode && mfaRequired && (
                <div>
                  <label className="block text-[12.5px] font-medium text-ink" htmlFor="totp">
                    {isAr ? 'رمز التحقق (2FA)' : '2FA authenticator code'}
                  </label>
                  <input
                    id="totp"
                    type="text"
                    inputMode="numeric"
                    autoComplete="one-time-code"
                    maxLength={6}
                    value={totpCode}
                    onChange={e => { setTotpCode(e.target.value); setError('') }}
                    placeholder="123456"
                    className={cn(inputCls, 'mt-1.5 font-mono tracking-widest')}
                  />
                </div>
              )}

              {!resetMode && (
                <label className="flex cursor-pointer items-center gap-2.5 pt-0.5 text-[12.5px] text-ink-2 select-none">
                  <input
                    type="checkbox"
                    checked={remember}
                    onChange={e => setRemember(e.target.checked)}
                    className="size-4 rounded border-line accent-ink"
                  />
                  <span>{isAr ? 'تذكّرني على هذا الجهاز' : 'Keep me signed in'}</span>
                </label>
              )}

              {error && (
                <p className="rounded-xl bg-danger-soft px-3 py-2 text-[12.5px] font-medium text-[#A62224]">
                  {error}
                </p>
              )}

              <button
                type="submit"
                disabled={busy}
                className="mt-2 flex h-11 w-full items-center justify-center gap-2 rounded-full bg-ink text-[14px] font-medium text-white transition-colors hover:bg-ink/90 disabled:opacity-60"
              >
                <span>
                  {busy
                    ? (isAr ? 'جارٍ التحقق…' : 'Signing in…')
                    : resetMode
                      ? (isAr ? 'إرسال رابط الاستعادة' : 'Send reset link')
                      : mfaRequired
                        ? (isAr ? 'تأكيد الرمز' : 'Verify code')
                        : (isAr ? 'تسجيل الدخول' : 'Sign in')}
                </span>
                <IconArrow className="size-4 rtl:rotate-180" />
              </button>

              {offlineHint && (
                <button
                  type="button"
                  onClick={continueDemo}
                  className="h-10 w-full rounded-full border border-line bg-canvas text-[13px] font-medium text-ink hover:bg-line/30"
                >
                  {isAr ? 'المتابعة بوضع العرض التجريبي' : 'Continue in Demo mode'}
                </button>
              )}

              {resetMode && (
                <button
                  type="button"
                  onClick={() => { setResetMode(false); setError('') }}
                  className="h-10 w-full rounded-full bg-canvas text-[13px] font-medium text-ink-2 hover:text-ink"
                >
                  {isAr ? 'العودة لتسجيل الدخول' : 'Back to sign in'}
                </button>
              )}
            </form>
          )}
        </div>

        {/* Footer */}
        <div className="mt-8 flex items-center justify-between border-t border-line/70 pt-4 text-[11.5px] text-ink-3">
          <span>© 2026 MeelTech</span>
          <span>{isAr ? 'حماية RBAC · دخول آمن' : 'RBAC · JWT + 2FA'}</span>
        </div>
      </div>
    </div>
  )
}
