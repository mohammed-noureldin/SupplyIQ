import { useState } from 'react'
import { ArrowLeft, Boxes, Eye, EyeOff, LockKeyhole, Mail, ShieldCheck } from 'lucide-react'
import { Link, useNavigate } from 'react-router-dom'
import { useApp } from '../context/AppContext'
import { useT } from '../i18n'

export default function LoginPage() { const t = useT();
  const { login } = useApp()
  const navigate = useNavigate()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [show, setShow] = useState(false)
  const [error, setError] = useState('')
  const [loading, setLoading] = useState(false)

  // login بيكلم /api/auth/login ويرجع { ok, message }
  const submit = async (e) => {
    e.preventDefault()
    setLoading(true)
    setError('')
    const result = await login(email, password)
    setLoading(false)
    if (result.ok) navigate('/')
    else setError(result.message)
  }

  return (
    <div className="flex min-h-screen bg-white">
      <div className="relative hidden w-1/2 overflow-hidden bg-[#102c3a] p-14 text-white lg:flex lg:flex-col lg:justify-between">
        <div className="absolute -left-32 -top-32 h-96 w-96 rounded-full border border-teal-300/10" />
        <div className="absolute -bottom-44 -right-20 h-[500px] w-[500px] rounded-full border border-teal-300/10" />
        <div className="relative flex items-center gap-3">
          <div className="rounded-2xl bg-teal-400 p-3 text-slate-950"><Boxes size={28} /></div>
          <div>
            <h1 className="text-2xl font-extrabold">Supply<span className="text-teal-300">IQ</span></h1>
            <p className="text-xs tracking-[.2em] text-slate-400">SMART INVENTORY MANAGEMENT</p>
          </div>
        </div>
        <div className="relative max-w-xl">
          <div className="mb-5 inline-flex items-center gap-2 rounded-full border border-teal-300/20 bg-teal-300/10 px-4 py-2 text-xs text-teal-200">
            <ShieldCheck size={15} /> {t('رؤية أوضح لمخزونك ومشترياتك')}</div>
          <h2 className="text-5xl font-extrabold leading-[1.4]">{t('تحكم في مخزونك.')}<br /><span className="text-teal-300">{t('خطط لمشترياتك.')}</span>
          </h2>
          <p className="mt-6 max-w-md text-lg leading-9 text-slate-300">{t('منصة موحدة لإدارة المنتجات والمخازن والموردين، مع تنبيهات وتوصيات تساعدك على اتخاذ قرارات أفضل.')}</p>
          <div className="mt-12 grid grid-cols-3 gap-3">
            {[['01', t('إدارة المخزون')], ['02', t('دورة المشتريات')], ['03', t('توصيات ذكية')]].map(x => (
              <div key={x[0]} className="rounded-2xl border border-white/10 bg-white/5 p-4">
                <p className="text-xs text-teal-300">{x[0]}</p>
                <p className="mt-2 text-sm font-bold">{x[1]}</p>
              </div>
            ))}
          </div>
        </div>
        <p className="relative text-xs text-slate-500">DEPI · Full Stack .NET Graduation Project</p>
      </div>

      <div className="flex flex-1 items-center justify-center px-5 py-12">
        <div className="w-full max-w-md">
          <div className="mb-10 lg:hidden">
            <div className="inline-flex rounded-2xl bg-teal-600 p-3 text-white"><Boxes size={27} /></div>
            <h1 className="mt-3 text-2xl font-extrabold">SupplyIQ</h1>
          </div>
          <p className="text-sm font-bold text-teal-700">{t('مرحباً بعودتك')}</p>
          <h2 className="mt-2 text-3xl font-extrabold text-slate-800">{t('تسجيل الدخول')}</h2>
          <p className="mt-2 text-sm leading-7 text-slate-400">{t('أدخل بيانات حسابك للوصول إلى لوحة إدارة المخزون والمشتريات.')}</p>

          <form onSubmit={submit} className="mt-8 space-y-5">
            <div>
              <label className="mb-2 block text-sm font-bold text-slate-700">{t('البريد الإلكتروني')}</label>
              <div className="relative">
                <Mail className="absolute right-4 top-1/2 -translate-y-1/2 text-slate-400" size={18} />
                <input
                  required
                  type="email"
                  className="field pr-12"
                  value={email}
                  onChange={e => { setEmail(e.target.value); setError('') }}
                  placeholder="name@company.com"
                  autoComplete="username"
                  dir="ltr"
                />
              </div>
            </div>
            <div>
              <label className="mb-2 block text-sm font-bold text-slate-700">{t('كلمة المرور')}</label>
              <div className="relative">
                <LockKeyhole className="absolute right-4 top-1/2 -translate-y-1/2 text-slate-400" size={18} />
                <input
                  required
                  className="field px-12"
                  type={show ? 'text' : 'password'}
                  value={password}
                  onChange={e => { setPassword(e.target.value); setError('') }}
                  placeholder="••••••••"
                  autoComplete="current-password"
                />
                <button type="button" className="absolute left-3 top-1/2 -translate-y-1/2 text-slate-400" onClick={() => setShow(!show)}>
                  {show ? <EyeOff size={18} /> : <Eye size={18} />}
                </button>
              </div>
            </div>

            {error && <div className="rounded-xl bg-rose-50 px-4 py-3 text-sm font-semibold text-rose-700">{error}</div>}

            <button disabled={loading} className="btn-primary flex w-full items-center justify-center gap-2 py-3.5">
              {loading ? t('جارٍ الدخول...') : t('دخول إلى النظام')} <ArrowLeft size={18} />
            </button>
          </form>

          <div className="mt-7 rounded-2xl border border-teal-100 bg-teal-50/70 p-4">
            <p className="text-xs font-extrabold text-teal-800">{t('تسجيل الدخول بحساب الشركة')}</p>
            <p className="mt-2 text-[11px] leading-5 text-teal-700">{t('البيانات بتتأكد من السيرفر مباشرة. لو ظهرت رسالة «تعذر الاتصال بالسيرفر»، شغّل الـAPI من Visual Studio وجرب تاني.')}</p>
          </div>

          <p className="mt-7 text-center text-sm text-slate-500">{t('ليس لديك شركة بعد؟')} <Link to="/register" className="font-extrabold text-teal-700 hover:underline">{t('سجل شركتك')}</Link>
          </p>
          <p className="mt-10 text-center text-[11px] text-slate-300">© 2026 SupplyIQ</p>
        </div>
      </div>
    </div>
  )
}
