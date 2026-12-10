import { useEffect, useMemo, useState } from 'react'
import { Edit3, Plus, Power, Truck } from 'lucide-react'
import PageHeader from '../components/PageHeader'
import Modal from '../components/Modal'
import FormField from '../components/FormField'
import SearchBar from '../components/SearchBar'
import ConfirmDialog from '../components/ConfirmDialog'
import { useApp } from '../context/AppContext'
import { usePurchasing } from '../context/PurchasingContext'
import { currency } from '../lib/utils'
import { getAllPages } from '../lib/api'
import { useT } from "../i18n"

const emptyForm = { name: '', phone: '', email: '' }
const emptyPrice = { productId: '', unitCost: '', leadTimeDays: 3 }

export default function SuppliersPage() { const t = useT();
  const { user } = useApp()
  // المنتجات بتيجي من الـAPI (مش من داتا الديمو) عشان سعر المورد يتسجل على المنتج الصح.
  const [products, setProducts] = useState([])
  useEffect(() => {
    getAllPages('/api/products')
      .then(setProducts)
      .catch(() => setProducts([]))
  }, [])
  const { data, addSupplier, updateSupplier, setSupplierActive, saveSupplierProduct, supplierStats } = usePurchasing()

  const [query, setQuery] = useState('')
  const [showInactive, setShowInactive] = useState(false)
  const [open, setOpen] = useState(false)
  const [editing, setEditing] = useState(null)
  const [form, setForm] = useState(emptyForm)
  const [error, setError] = useState('')
  const [modalError, setModalError] = useState('')
  const [deactivating, setDeactivating] = useState(null)
  const [pricesFor, setPricesFor] = useState(null) // supplierId
  const [priceForm, setPriceForm] = useState(emptyPrice)
  const [priceError, setPriceError] = useState('')

  const canManageSuppliers = ['Manager', 'PurchasingOfficer'].includes(user?.role)
  const activeProducts = products.filter((p) => p.isActive)
  const priceSupplier = data.suppliers.find((s) => s.supplierId === pricesFor)

  const rows = useMemo(() => data.suppliers.filter((s) =>
    (showInactive || s.isActive) &&
    (s.name.toLowerCase().includes(query.toLowerCase()) || s.phone?.includes(query))
  ), [data.suppliers, query, showInactive])

  const start = (s) => {
    setEditing(s || null)
    setForm(s ? { name: s.name, phone: s.phone || '', email: s.email || '' } : emptyForm)
    setModalError('')
    setOpen(true)
  }

  const save = async (e) => {
    e.preventDefault()
    const r = editing ? await updateSupplier(editing.supplierId, form) : await addSupplier(form)
    if (!r.ok) return setModalError(r.message)
    setModalError('')
    setOpen(false)
  }

  const openPrices = (s) => {
    setPricesFor(s.supplierId)
    setPriceForm({ ...emptyPrice, productId: activeProducts[0]?.productId || '' })
    setPriceError('')
  }

  const savePrice = async (e) => {
    e.preventDefault()
    if (!activeProducts.length || !priceForm.productId) return
    const r = await saveSupplierProduct({ supplierId: pricesFor, ...priceForm })
    if (!r.ok) return setPriceError(r.message)
    setPriceError('')
    setPriceForm({ ...emptyPrice, productId: activeProducts[0]?.productId || '' })
  }

  return (
    <>
      <PageHeader
        title={t('إدارة الموردين')}
        description={t('بيانات الموردين وأسعار المنتجات ومدة التوريد.')}
        action={canManageSuppliers && <button className="btn-primary flex items-center gap-2" onClick={() => start()}><Plus size={18} /> {t('إضافة مورد')}</button>}
      />

      {error && <p className="mb-3 rounded-xl bg-rose-50 p-3 text-sm text-rose-700">{error}</p>}
      <div className="mb-4 flex flex-wrap items-center gap-4">
        <div className="min-w-[260px] flex-1"><SearchBar value={query} onChange={setQuery} placeholder={t('ابحث باسم المورد أو الهاتف...')} /></div>
        <label className="flex items-center gap-2 text-sm text-slate-500">
          <input type="checkbox" checked={showInactive} onChange={(e) => setShowInactive(e.target.checked)} /> {t('إظهار الموردين الموقوفين')}</label>
      </div>

      <div className="grid gap-4 lg:grid-cols-2">
        {rows.map((s) => {
          const st = supplierStats(s.supplierId)
          const pricesCount = data.supplierProducts.filter((x) => x.supplierId === s.supplierId).length
          return (
            <div key={s.supplierId} className={`card-shadow rounded-2xl border border-slate-100 bg-white p-5 ${s.isActive ? '' : 'opacity-60'}`}>
              <div className="flex items-start justify-between">
                <div className="flex items-center gap-3">
                  <div className="rounded-2xl bg-violet-50 p-3 text-violet-700"><Truck size={22} /></div>
                  <div>
                    <h3 className="font-extrabold text-slate-800">{s.name} {!s.isActive && <span className="text-xs font-normal text-rose-600">{t('(موقوف)')}</span>}</h3>
                    <p className="mt-1 text-xs text-slate-400" dir="ltr">{s.email || '—'} · {s.phone || '—'}</p>
                  </div>
                </div>
                {canManageSuppliers && <div className="flex gap-1">
                  <button className="btn-ghost" onClick={() => start(s)}><Edit3 size={16} /></button>
                  {s.isActive
                    ? <button className="btn-ghost hover:text-rose-600" title={t('إيقاف المورد')} onClick={() => setDeactivating(s)}><Power size={16} /></button>
                    : <button className="btn-ghost hover:text-emerald-600" title={t('إعادة التفعيل')} onClick={async () => { const r = await setSupplierActive(s.supplierId, true); if (!r.ok) setError(r.message) }}><Power size={16} /></button>}
                </div>}
              </div>

              <div className="mt-5 grid grid-cols-3 gap-2">
                <div className="rounded-xl bg-slate-50 p-3"><p className="text-[11px] text-slate-400">{t('أوامر الشراء')}</p><p className="mt-1 font-extrabold text-slate-700">{st.orders}</p></div>
                <div className="rounded-xl bg-slate-50 p-3"><p className="text-[11px] text-slate-400">{t('الالتزام بالمواعيد')}</p><p className="mt-1 font-extrabold text-emerald-700">{st.onTime === null ? '—' : `${st.onTime}%`}</p></div>
                <div className="rounded-xl bg-slate-50 p-3"><p className="text-[11px] text-slate-400">{t('نسبة التالف')}</p><p className="mt-1 font-extrabold text-rose-600">{st.defect === null ? '—' : `${st.defect}%`}</p></div>
              </div>

              <div className="mt-4 flex items-center justify-between border-t border-slate-100 pt-4">
                <span className="text-xs text-slate-500">{t('{{p1}} منتج مرتبط', { p1: pricesCount })}</span>
                {canManageSuppliers && <button className="text-xs font-extrabold text-teal-700 hover:underline" onClick={() => openPrices(s)}>{t('إدارة أسعار المنتجات ←')}</button>}
              </div>
            </div>
          )
        })}
      </div>
      {!rows.length && <p className="p-10 text-center text-sm text-slate-400">{t('لا يوجد موردون مطابقون')}</p>}

      {/* إضافة / تعديل مورد */}
      <Modal open={open} onClose={() => setOpen(false)} title={editing ? t('تعديل بيانات المورد') : t('إضافة مورد جديد')}>
        <form onSubmit={save} className="space-y-4">
          <FormField label={t('اسم المورد')} required><input required className="field" value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} /></FormField>
          <div className="grid gap-4 sm:grid-cols-2">
            <FormField label={t('رقم الهاتف')}><input className="field" value={form.phone} onChange={(e) => setForm({ ...form, phone: e.target.value })} /></FormField>
            <FormField label={t('البريد الإلكتروني')}><input type="email" className="field" value={form.email} onChange={(e) => setForm({ ...form, email: e.target.value })} /></FormField>
          </div>
          {modalError && <p className="rounded-xl bg-rose-50 p-3 text-sm text-rose-700">{modalError}</p>}
          <button className="btn-primary">{t('حفظ المورد')}</button>
        </form>
      </Modal>

      {/* أسعار المنتجات */}
      <Modal open={!!priceSupplier} onClose={() => setPricesFor(null)} title={t('أسعار المنتجات — {{p1}}', { p1: priceSupplier?.name || '' })}>
        <form onSubmit={savePrice} className="space-y-4">
          <FormField label={t('المنتج')}>
            <select className="field" value={priceForm.productId} onChange={(e) => setPriceForm({ ...priceForm, productId: e.target.value })}>
              {activeProducts.map((p) => <option key={p.productId} value={p.productId}>{p.name}</option>)}
            </select>
          </FormField>
          <FormField label={t('سعر المورد (UnitCost)')}><input required min="0.01" step="0.01" type="number" className="field" value={priceForm.unitCost} onChange={(e) => setPriceForm({ ...priceForm, unitCost: e.target.value })} /></FormField>
          <FormField label={t('مدة التوريد بالأيام')}><input required min="0" type="number" className="field" value={priceForm.leadTimeDays} onChange={(e) => setPriceForm({ ...priceForm, leadTimeDays: e.target.value })} /></FormField>
          {activeProducts.length === 0 && (
            <p className="rounded-xl bg-amber-50 p-3 text-sm font-semibold text-amber-800">
              {t('لا توجد منتجات نشطة لربطها بالمورد. أضف منتجاً نشطاً أولاً.')}
            </p>
          )}
          {priceError && <p className="text-sm text-rose-600">{priceError}</p>}
          <button disabled={activeProducts.length === 0} className="btn-primary disabled:cursor-not-allowed disabled:opacity-50">{t('حفظ السعر')}</button>
        </form>
        <div className="mt-6 border-t pt-4">
          <h4 className="mb-3 font-bold">{t('المنتجات المسجلة للمورد')}</h4>
          {data.supplierProducts.filter((x) => x.supplierId === pricesFor).map((x) => (
            <div key={x.supplierProductId} className="flex items-center justify-between border-b py-2 text-sm">
              <button type="button" className="text-right hover:underline" onClick={() => setPriceForm({ productId: x.productId, unitCost: x.unitCost, leadTimeDays: x.leadTimeDays })}>
                {x.productName}
              </button>
              <span className="flex items-center gap-3 font-bold">
                {currency(x.unitCost)} · {t('{{p1}} أيام', { p1: x.leadTimeDays })}
                <span className="text-[11px] text-slate-400">{t('اضغط على المنتج لتعديل السعر')}</span>
              </span>
            </div>
          ))}
        </div>
      </Modal>

      <ConfirmDialog
        open={!!deactivating}
        onClose={() => setDeactivating(null)}
        title={t('إيقاف المورد')}
        message={t('سيتم إيقاف المورد ولن يظهر في الاختيارات الجديدة، لكن بياناته وأوامره السابقة تبقى محفوظة.')}
        onConfirm={async () => { const r = await setSupplierActive(deactivating.supplierId, false); if (!r.ok) setError(r.message); setDeactivating(null) }}
      />
    </>
  )
}