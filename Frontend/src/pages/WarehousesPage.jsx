import { useEffect, useMemo, useState } from 'react'
import { Edit3, MapPin, Plus, Warehouse, Trash2 } from 'lucide-react'
import PageHeader from '../components/PageHeader'
import Modal from '../components/Modal'
import FormField from '../components/FormField'
import ConfirmDialog from '../components/ConfirmDialog'
import EmptyState from '../components/EmptyState'
import { useApp } from '../context/AppContext'
import { api, getAllPages } from '../lib/api'
import { number } from '../lib/utils'
import { useT } from '../i18n'

const emptyForm = { name: '', location: '', isActive: true }

export default function WarehousesPage() { const t = useT();
  const { user } = useApp()
  const isManager = user?.role === 'Manager'

  const [warehouses, setWarehouses] = useState([])
  const [balances, setBalances] = useState([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')

  const [open, setOpen] = useState(false)
  const [editing, setEditing] = useState(null)
  const [deleting, setDeleting] = useState(null)
  const [form, setForm] = useState(emptyForm)
  const [formError, setFormError] = useState('')
  const [saving, setSaving] = useState(false)

  const load = async () => {
    setLoading(true)
    setError('')
    try {
      const [warehouseList, balanceList] = await Promise.all([
        getAllPages('/api/warehouses'),
        getAllPages('/api/stock/balances'),
      ])
      setWarehouses(warehouseList)
      setBalances(balanceList)
    } catch (err) {
      setError(err.message)
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => { load() }, [])

  // إجمالي الوحدات في كل مخزن، محسوب من أرصدة المخزون الحقيقية
  const stockByWarehouse = useMemo(() => {
    const totals = {}
    for (const b of balances) totals[b.warehouseId] = (totals[b.warehouseId] || 0) + b.quantityOnHand
    return totals
  }, [balances])

  const start = (w) => {
    setEditing(w || null)
    setForm(w ? { name: w.name, location: w.location || '', isActive: w.isActive } : emptyForm)
    setFormError('')
    setOpen(true)
  }

  const save = async (e) => {
    e.preventDefault()
    setSaving(true)
    setFormError('')
    const body = { name: form.name.trim(), location: form.location.trim() || null, isActive: form.isActive }
    try {
      if (editing) await api.put(`/api/warehouses/${editing.warehouseId}`, body)
      else await api.post('/api/warehouses', body)
      setOpen(false)
      setNotice(editing ? t('تم تعديل المخزن') : t('تمت إضافة المخزن'))
      load()
    } catch (err) {
      setFormError(err.status === 409
        ? t('فيه مخزن بنفس الاسم «{{p1}}» بالفعل في شركتك.', { p1: body.name })
        : err.message)
    } finally {
      setSaving(false)
    }
  }

  const toggleStatus = async (w) => {
    setError('')
    try {
      await api.patch(`/api/warehouses/${w.warehouseId}/status`, { isActive: !w.isActive })
      load()
    } catch (err) {
      setError(err.message)
    }
  }

  const confirmDelete = async () => {
    const target = deleting
    setDeleting(null)
    setError('')
    try {
      await api.delete(`/api/warehouses/${target.warehouseId}`)
      setNotice(t('تم حذف المخزن'))
      load()
    } catch (err) {
      setError(err.status === 409
        ? t('المخزن ده عليه أرصدة أو حركات مخزون، فمينفعش يتحذف. أوقفه بدل الحذف.')
        : err.message)
    }
  }

  return (
    <>
      <PageHeader
        title={t('إدارة المخازن')}
        description={t('إدارة مواقع التخزين ومتابعة إجمالي الرصيد في كل مخزن.')}
        action={isManager && (
          <button className="btn-primary flex items-center gap-2" onClick={() => start()}>
            <Plus size={18} />{t('إضافة مخزن')}</button>
        )}
      />

      {error && <div className="mb-4 rounded-xl bg-rose-50 px-4 py-3 text-sm font-semibold text-rose-700">{error}</div>}
      {notice && <div className="mb-4 rounded-xl bg-emerald-50 px-4 py-3 text-sm font-semibold text-emerald-700">{notice}</div>}

      {loading ? (
        <p className="py-10 text-center text-sm text-slate-400">{t('جارٍ تحميل المخازن...')}</p>
      ) : (
        <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
          {warehouses.map(w => (
            <div key={w.warehouseId} className="card-shadow rounded-2xl border border-slate-100 bg-white p-5">
              <div className="flex items-start justify-between">
                <div className="rounded-2xl bg-blue-50 p-3 text-blue-700"><Warehouse size={23} /></div>
                {isManager && (
                  <div className="flex gap-1">
                    <button className="btn-ghost" title={t('تعديل')} onClick={() => start(w)}><Edit3 size={16} /></button>
                    <button className="btn-ghost hover:text-rose-600" title={t('حذف')} onClick={() => setDeleting(w)}><Trash2 size={16} /></button>
                  </div>
                )}
              </div>
              <div className="mt-4 flex items-center gap-2">
                <h3 className="text-lg font-extrabold text-slate-800">{w.name}</h3>
                {isManager ? (
                  <button
                    className={`badge ${w.isActive ? 'bg-emerald-50 text-emerald-700' : 'bg-slate-100 text-slate-500'}`}
                    title={t('تغيير حالة المخزن')}
                    onClick={() => toggleStatus(w)}
                  >
                    {w.isActive ? t('نشط') : t('موقوف')}
                  </button>
                ) : (
                  <span className={`badge ${w.isActive ? 'bg-emerald-50 text-emerald-700' : 'bg-slate-100 text-slate-500'}`}>
                    {w.isActive ? t('نشط') : t('موقوف')}
                  </span>
                )}
              </div>
              <p className="mt-2 flex items-center gap-2 text-sm text-slate-400">
                <MapPin size={15} />{w.location || t('لم يتم تحديد الموقع')}
              </p>
              <div className="mt-5 flex items-center justify-between rounded-xl bg-slate-50 p-3">
                <span className="text-xs text-slate-500">{t('إجمالي الوحدات')}</span>
                <b className="text-lg text-teal-700">{number(stockByWarehouse[w.warehouseId] || 0)}</b>
              </div>
            </div>
          ))}
        </div>
      )}

      {!loading && !warehouses.length && <EmptyState title={t('لا توجد مخازن')} description={t('ابدأ بإضافة أول مخزن قبل تسجيل حركات المخزون.')} />}

      <Modal open={open} onClose={() => setOpen(false)} title={editing ? t('تعديل المخزن') : t('إضافة مخزن جديد')}>
        <form onSubmit={save} className="space-y-4">
          <FormField label={t('اسم المخزن')} required>
            <input required maxLength={100} className="field" value={form.name} onChange={e => setForm({ ...form, name: e.target.value })} />
          </FormField>
          <FormField label={t('الموقع')}>
            <input maxLength={150} className="field" value={form.location} onChange={e => setForm({ ...form, location: e.target.value })} />
          </FormField>
          <label className="flex items-center gap-2 text-sm text-slate-600">
            <input type="checkbox" checked={form.isActive} onChange={e => setForm({ ...form, isActive: e.target.checked })} />{t('المخزن نشط')}</label>
          {formError && <p className="rounded-xl bg-rose-50 p-3 text-sm text-rose-700">{formError}</p>}
          <button disabled={saving} className="btn-primary">{saving ? t('جارٍ الحفظ...') : t('حفظ المخزن')}</button>
        </form>
      </Modal>

      <ConfirmDialog
        open={!!deleting}
        onClose={() => setDeleting(null)}
        title={t('حذف المخزن')}
        message={t('لا يمكن حذف مخزن عليه أرصدة أو حركات مخزون مرتبطة به.')}
        onConfirm={confirmDelete}
      />
    </>
  )
}
