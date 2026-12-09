import { useEffect, useState } from 'react'
import { Plus, Shield, UserRound } from 'lucide-react'
import PageHeader from '../components/PageHeader'
import Modal from '../components/Modal'
import FormField from '../components/FormField'
import EmptyState from '../components/EmptyState'
import { useApp } from '../context/AppContext'
import { api, getAllPages } from '../lib/api'
import { dateShort, roleLabel } from '../lib/utils'
import { useT } from '../i18n'

const emptyForm = { fullName: '', email: '', password: '', role: 'PurchasingOfficer' }

export default function UsersPage() { const t = useT();
  const { user } = useApp()

  const [users, setUsers] = useState([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')

  const [open, setOpen] = useState(false)
  const [form, setForm] = useState(emptyForm)
  const [formError, setFormError] = useState('')
  const [saving, setSaving] = useState(false)

  const load = async () => {
    setLoading(true)
    setError('')
    try {
      setUsers(await getAllPages('/api/users'))
    } catch (err) {
      setError(err.message)
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => { load() }, [])

  const save = async (e) => {
    e.preventDefault()
    setSaving(true)
    setFormError('')
    try {
      await api.post('/api/users', {
        fullName: form.fullName.trim(),
        email: form.email.trim(),
        password: form.password,
        role: form.role,
      })
      setOpen(false)
      setNotice(t('تمت إضافة المستخدم'))
      load()
    } catch (err) {
      setFormError(err.status === 409
        ? t('البريد الإلكتروني ده مستخدم بالفعل. جرّب بريد تاني.')
        : err.message)
    } finally {
      setSaving(false)
    }
  }

  const toggleStatus = async (u) => {
    setError('')
    try {
      await api.patch(`/api/users/${u.id}/status`, { isActive: !u.isActive })
      load()
    } catch (err) {
      setError(err.message)
    }
  }

  // السيرفر بيرفض إيقاف حساب المدير، وبيرفض إيقاف حسابك انت كمان
  const canToggle = (u) => u.id !== user?.id && u.role !== 'Manager'

  return (
    <>
      <PageHeader
        title={t('إدارة المستخدمين')}
        description={t('إضافة حسابات الشركة وتحديد الأدوار والصلاحيات.')}
        action={
          <button className="btn-primary flex items-center gap-2" onClick={() => { setForm(emptyForm); setFormError(''); setOpen(true) }}>
            <Plus size={18} /> {t('مستخدم جديد')}</button>
        }
      />

      {error && <div className="mb-4 rounded-xl bg-rose-50 px-4 py-3 text-sm font-semibold text-rose-700">{error}</div>}
      {notice && <div className="mb-4 rounded-xl bg-emerald-50 px-4 py-3 text-sm font-semibold text-emerald-700">{notice}</div>}

      <div className="card-shadow overflow-hidden rounded-2xl border border-slate-100 bg-white">
        {loading ? (
          <p className="py-10 text-center text-sm text-slate-400">{t('جارٍ تحميل المستخدمين...')}</p>
        ) : users.length ? (
          <div className="overflow-x-auto">
            <table className="w-full min-w-[750px] text-right">
              <thead className="table-head">
                <tr>{[t('المستخدم'), t('البريد الإلكتروني'), t('الدور'), t('تاريخ الإنشاء'), t('الحالة'), t('إجراء')].map(x => <th key={x} className="px-5 py-4">{x}</th>)}</tr>
              </thead>
              <tbody className="divide-y divide-slate-50">
                {users.map(u => (
                  <tr key={u.id} className="text-sm">
                    <td className="px-5 py-4">
                      <div className="flex items-center gap-3">
                        <div className="rounded-xl bg-teal-50 p-2 text-teal-700"><UserRound size={18} /></div>
                        <b>{u.fullName}</b>
                        {u.id === user?.id && <span className="badge bg-teal-50 text-teal-700">{t('أنت')}</span>}
                      </div>
                    </td>
                    <td className="px-5 py-4 text-slate-500" dir="ltr">{u.email}</td>
                    <td className="px-5 py-4">
                      <span className="flex items-center gap-2 text-xs font-bold text-slate-600">
                        <Shield size={14} className="text-teal-600" />{roleLabel(u.role)}
                      </span>
                    </td>
                    <td className="px-5 py-4 text-slate-500">{dateShort(u.createdAt)}</td>
                    <td className="px-5 py-4">
                      <span className={`badge ${u.isActive ? 'bg-emerald-50 text-emerald-700' : 'bg-slate-100 text-slate-500'}`}>
                        {u.isActive ? t('نشط') : t('موقوف')}
                      </span>
                    </td>
                    <td className="px-5 py-4">
                      {canToggle(u) ? (
                        <button
                          className={u.isActive ? 'btn-ghost text-rose-600' : 'btn-ghost text-emerald-700'}
                          onClick={() => toggleStatus(u)}
                        >
                          {u.isActive ? t('إيقاف الحساب') : t('تفعيل الحساب')}
                        </button>
                      ) : (
                        <span className="text-xs text-slate-400">
                          {u.id === user?.id ? t('حسابك') : t('حساب مدير')}
                        </span>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        ) : (
          <EmptyState title={t('لا يوجد مستخدمون')} description={t('أضف أول مستخدم للشركة.')} />
        )}
      </div>

      <div className="mt-5 rounded-2xl border border-amber-100 bg-amber-50 p-4 text-xs leading-6 text-amber-900">
        <b>{t('ملاحظة:')}</b> {t('الـAPI بيسمح بإنشاء مستخدم وإيقافه/تفعيله بس. تعديل بيانات مستخدم موجود أو حذفه مش متاح في الـendpoints الحالية، وكذلك إنشاء حساب مدير جديد — المدير بيتعمل وقت تسجيل الشركة.')}</div>

      <Modal open={open} onClose={() => setOpen(false)} title={t('إضافة مستخدم')}>
        <form onSubmit={save} className="space-y-4">
          <FormField label={t('الاسم بالكامل')} required>
            <input required maxLength={100} className="field" value={form.fullName} onChange={e => setForm({ ...form, fullName: e.target.value })} />
          </FormField>
          <FormField label={t('البريد الإلكتروني')} required>
            <input required type="email" maxLength={256} className="field" dir="ltr" value={form.email} onChange={e => setForm({ ...form, email: e.target.value })} />
          </FormField>
          <FormField label={t('كلمة المرور')} required>
            <input required type="password" minLength={8} maxLength={100} className="field" value={form.password} onChange={e => setForm({ ...form, password: e.target.value })} />
          </FormField>
          <p className="rounded-xl bg-slate-50 p-3 text-[11px] leading-5 text-slate-500">{t('كلمة المرور: 8 أحرف على الأقل، وفيها حرف كبير وحرف صغير ورقم.')}</p>
          <FormField label={t('الدور')} required>
            <select className="field" value={form.role} onChange={e => setForm({ ...form, role: e.target.value })}>
              <option value="PurchasingOfficer">{t('مسؤول مشتريات')}</option>
              <option value="WarehouseKeeper">{t('أمين مخزن')}</option>
            </select>
          </FormField>
          {formError && <p className="rounded-xl bg-rose-50 p-3 text-sm text-rose-700">{formError}</p>}
          <button disabled={saving} className="btn-primary">{saving ? t('جارٍ الحفظ...') : t('حفظ المستخدم')}</button>
        </form>
      </Modal>
    </>
  )
}
