import { useState } from 'react'
import { Boxes, Building2, LockKeyhole, Mail, UserRound } from 'lucide-react'
import { Link, useNavigate } from 'react-router-dom'
import { useApp } from '../context/AppContext'
import { useT } from '../i18n'

// الباك إند بيسجل الشركة ومديرها في خطوة واحدة (POST /api/auth/register)
const fields = [
  { name: 'companyName', label: 'اسم الشركة', placeholder: 'مثال: شركة النور', icon: Building2, type: 'text', maxLength: 100 },
  { name: 'companyEmail', label: 'البريد الإلكتروني للشركة', placeholder: 'info@company.com', icon: Mail, type: 'email', maxLength: 150 },
  { name: 'fullName', label: 'اسم المدير', placeholder: 'الاسم بالكامل', icon: UserRound, type: 'text', maxLength: 100 },
  { name: 'email', label: 'البريد الإلكتروني للمدير', placeholder: 'manager@company.com', icon: Mail, type: 'email', maxLength: 256 },
  { name: 'password', label: 'كلمة المرور', placeholder: '8 أحرف على الأقل', icon: LockKeyhole, type: 'password', maxLength: 100 },
]

export default function RegisterPage() { const t = useT();
  const { registerCompany } = useApp()
  const navigate = useNavigate()
  const [form, setForm] = useState({ companyName: '', companyEmail: '', fullName: '', email: '', password: '' })
  const [error, setError] = useState('')
  const [loading, setLoading] = useState(false)

  const change = e => setForm({ ...form, [e.target.name]: e.target.value })

  const submit = async (e) => {
    e.preventDefault()
    setLoading(true)
    setError('')
    const result = await registerCompany(form)
    setLoading(false)
    if (result.ok) navigate('/')
    else setError(result.message)
  }

  return (
    <div className="flex min-h-screen items-center justify-center bg-[#f3f8f8] p-4">
      <div className="w-full max-w-xl rounded-3xl border border-slate-100 bg-white p-7 shadow-xl md:p-10">
        <div className="mb-7 flex items-center gap-3">
          <div className="rounded-2xl bg-teal-600 p-3 text-white"><Boxes /></div>
          <div>
            <h1 className="text-xl font-extrabold">{t('إنشاء شركة جديدة')}</h1>
            <p className="text-xs text-slate-400">{t('ابدأ مساحة عمل SupplyIQ الخاصة بك')}</p>
          </div>
        </div>

        <form onSubmit={submit} className="space-y-4">
          {fields.map(f => (
            <div key={f.name}>
              <label htmlFor={f.name} className="mb-2 block text-sm font-bold">{t(f.label)}</label>
              <div className="relative">
                <f.icon size={17} className="absolute right-4 top-1/2 -translate-y-1/2 text-slate-400" />
                <input
                  required
                  id={f.name}
                  minLength={f.name === 'password' ? 8 : undefined}
                  maxLength={f.maxLength}
                  type={f.type}
                  name={f.name}
                  value={form[f.name]}
                  onChange={change}
                  className="field pr-11"
                  placeholder={t(f.placeholder)}
                />
              </div>
            </div>
          ))}

          <p className="rounded-xl bg-slate-50 p-3 text-[11px] leading-5 text-slate-500">{t('كلمة المرور: 8 أحرف على الأقل، وفيها حرف كبير وحرف صغير ورقم.')}</p>

          {error && <p className="rounded-xl bg-rose-50 p-3 text-sm text-rose-700">{error}</p>}

          <button disabled={loading} className="btn-primary w-full py-3">
            {loading ? t('جارٍ إنشاء الحساب...') : t('إنشاء الحساب والدخول')}
          </button>
        </form>

        <p className="mt-6 text-center text-sm text-slate-500">{t('لديك حساب؟')} <Link to="/login" className="font-bold text-teal-700">{t('تسجيل الدخول')}</Link>
        </p>
        <p className="mt-4 text-center text-xs text-slate-400">{t('بعد التسجيل، ابدأ بإضافة تصنيف ثم مخزن، لأن المنتج لازم يكون له تصنيف.')}</p>
      </div>
    </div>
  )
}
