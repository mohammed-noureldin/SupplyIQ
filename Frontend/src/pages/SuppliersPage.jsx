import { useMemo, useState } from 'react'
import { Edit3, Plus, Power, Truck } from 'lucide-react'
import PageHeader from '../components/PageHeader'
import Modal from '../components/Modal'
import FormField from '../components/FormField'
import SearchBar from '../components/SearchBar'
import ConfirmDialog from '../components/ConfirmDialog'
import { useApp } from '../context/AppContext'
import { usePurchasing } from '../context/PurchasingContext'
import { currency, getProductName } from '../lib/utils'

const emptyForm = { name: '', phone: '', email: '' }
const emptyPrice = { productId: '', unitCost: '', leadTimeDays: 3 }

export default function SuppliersPage() {
  const { tenantData: app } = useApp()
  const { data, addSupplier, updateSupplier, setSupplierActive, saveSupplierProduct, removeSupplierProduct, supplierStats } = usePurchasing()

  const [query, setQuery] = useState('')
  const [showInactive, setShowInactive] = useState(false)
  const [open, setOpen] = useState(false)
  const [editing, setEditing] = useState(null)
  const [form, setForm] = useState(emptyForm)
  const [error, setError] = useState('')
  const [deactivating, setDeactivating] = useState(null)
  const [pricesFor, setPricesFor] = useState(null) // supplierId
  const [priceForm, setPriceForm] = useState(emptyPrice)
  const [priceError, setPriceError] = useState('')

  const activeProducts = app.products.filter((p) => p.isActive)
  const priceSupplier = data.suppliers.find((s) => s.supplierId === pricesFor)

  const rows = useMemo(() => data.suppliers.filter((s) =>
    (showInactive || s.isActive) &&
    (s.name.toLowerCase().includes(query.toLowerCase()) || s.phone?.includes(query))
  ), [data.suppliers, query, showInactive])

  const start = (s) => {
    setEditing(s || null)
    setForm(s ? { name: s.name, phone: s.phone || '', email: s.email || '' } : emptyForm)
    setError('')
    setOpen(true)
  }

  const save = (e) => {
    e.preventDefault()
    const r = editing ? updateSupplier(editing.supplierId, form) : addSupplier(form)
    if (!r.ok) return setError(r.message)
    setOpen(false)
  }

  const openPrices = (s) => {
    setPricesFor(s.supplierId)
    setPriceForm({ ...emptyPrice, productId: activeProducts[0]?.id || '' })
    setPriceError('')
  }

  const savePrice = (e) => {
    e.preventDefault()
    const r = saveSupplierProduct({ supplierId: pricesFor, ...priceForm })
    if (!r.ok) return setPriceError(r.message)
    setPriceError('')
    setPriceForm({ ...emptyPrice, productId: activeProducts[0]?.id || '' })
  }

  return (
    <>
      <PageHeader
        title="إدارة الموردين"
        description="بيانات الموردين وأسعار المنتجات ومدة التوريد."
        action={<button className="btn-primary flex items-center gap-2" onClick={() => start()}><Plus size={18} /> إضافة مورد</button>}
      />

      <div className="mb-4 flex flex-wrap items-center gap-4">
        <div className="min-w-[260px] flex-1"><SearchBar value={query} onChange={setQuery} placeholder="ابحث باسم المورد أو الهاتف..." /></div>
        <label className="flex items-center gap-2 text-sm text-slate-500">
          <input type="checkbox" checked={showInactive} onChange={(e) => setShowInactive(e.target.checked)} /> إظهار الموردين الموقوفين
        </label>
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
                    <h3 className="font-extrabold text-slate-800">{s.name} {!s.isActive && <span className="text-xs font-normal text-rose-600">(موقوف)</span>}</h3>
                    <p className="mt-1 text-xs text-slate-400" dir="ltr">{s.email || '—'} · {s.phone || '—'}</p>
                  </div>
                </div>
                <div className="flex gap-1">
                  <button className="btn-ghost" onClick={() => start(s)}><Edit3 size={16} /></button>
                  {s.isActive
                    ? <button className="btn-ghost hover:text-rose-600" title="إيقاف المورد" onClick={() => setDeactivating(s)}><Power size={16} /></button>
                    : <button className="btn-ghost hover:text-emerald-600" title="إعادة التفعيل" onClick={() => setSupplierActive(s.supplierId, true)}><Power size={16} /></button>}
                </div>
              </div>

              <div className="mt-5 grid grid-cols-3 gap-2">
                <div className="rounded-xl bg-slate-50 p-3"><p className="text-[11px] text-slate-400">أوامر الشراء</p><p className="mt-1 font-extrabold text-slate-700">{st.orders}</p></div>
                <div className="rounded-xl bg-slate-50 p-3"><p className="text-[11px] text-slate-400">الالتزام بالمواعيد</p><p className="mt-1 font-extrabold text-emerald-700">{st.onTime === null ? '—' : `${st.onTime}%`}</p></div>
                <div className="rounded-xl bg-slate-50 p-3"><p className="text-[11px] text-slate-400">نسبة التالف</p><p className="mt-1 font-extrabold text-rose-600">{st.defect === null ? '—' : `${st.defect}%`}</p></div>
              </div>

              <div className="mt-4 flex items-center justify-between border-t border-slate-100 pt-4">
                <span className="text-xs text-slate-500">{pricesCount} منتج مرتبط</span>
                <button className="text-xs font-extrabold text-teal-700 hover:underline" onClick={() => openPrices(s)}>إدارة أسعار المنتجات ←</button>
              </div>
            </div>
          )
        })}
      </div>
      {!rows.length && <p className="p-10 text-center text-sm text-slate-400">لا يوجد موردون مطابقون</p>}

      {/* إضافة / تعديل مورد */}
      <Modal open={open} onClose={() => setOpen(false)} title={editing ? 'تعديل بيانات المورد' : 'إضافة مورد جديد'}>
        <form onSubmit={save} className="space-y-4">
          <FormField label="اسم المورد" required><input required className="field" value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} /></FormField>
          <div className="grid gap-4 sm:grid-cols-2">
            <FormField label="رقم الهاتف"><input className="field" value={form.phone} onChange={(e) => setForm({ ...form, phone: e.target.value })} /></FormField>
            <FormField label="البريد الإلكتروني"><input type="email" className="field" value={form.email} onChange={(e) => setForm({ ...form, email: e.target.value })} /></FormField>
          </div>
          {error && <p className="text-sm text-rose-600">{error}</p>}
          <button className="btn-primary">حفظ المورد</button>
        </form>
      </Modal>

      {/* أسعار المنتجات */}
      <Modal open={!!priceSupplier} onClose={() => setPricesFor(null)} title={`أسعار المنتجات — ${priceSupplier?.name || ''}`}>
        <form onSubmit={savePrice} className="space-y-4">
          <FormField label="المنتج">
            <select className="field" value={priceForm.productId} onChange={(e) => setPriceForm({ ...priceForm, productId: e.target.value })}>
              {activeProducts.map((p) => <option key={p.id} value={p.id}>{p.name}</option>)}
            </select>
          </FormField>
          <FormField label="سعر المورد (UnitCost)"><input required min="0.01" step="0.01" type="number" className="field" value={priceForm.unitCost} onChange={(e) => setPriceForm({ ...priceForm, unitCost: e.target.value })} /></FormField>
          <FormField label="مدة التوريد بالأيام"><input required min="0" type="number" className="field" value={priceForm.leadTimeDays} onChange={(e) => setPriceForm({ ...priceForm, leadTimeDays: e.target.value })} /></FormField>
          {priceError && <p className="text-sm text-rose-600">{priceError}</p>}
          <button className="btn-primary">حفظ السعر</button>
        </form>
        <div className="mt-6 border-t pt-4">
          <h4 className="mb-3 font-bold">المنتجات المسجلة للمورد</h4>
          {data.supplierProducts.filter((x) => x.supplierId === pricesFor).map((x) => (
            <div key={x.supplierProductId} className="flex items-center justify-between border-b py-2 text-sm">
              <button type="button" className="text-right hover:underline" onClick={() => setPriceForm({ productId: x.productId, unitCost: x.unitCost, leadTimeDays: x.leadTimeDays })}>
                {getProductName(app, x.productId)}
              </button>
              <span className="flex items-center gap-3 font-bold">
                {currency(x.unitCost)} · {x.leadTimeDays} أيام
                <button type="button" className="text-xs font-normal text-rose-600 hover:underline" onClick={() => removeSupplierProduct(x.supplierProductId)}>حذف</button>
              </span>
            </div>
          ))}
        </div>
      </Modal>

      <ConfirmDialog
        open={!!deactivating}
        onClose={() => setDeactivating(null)}
        title="إيقاف المورد"
        message="سيتم إيقاف المورد ولن يظهر في الاختيارات الجديدة، لكن بياناته وأوامره السابقة تبقى محفوظة."
        onConfirm={() => { setSupplierActive(deactivating.supplierId, false); setDeactivating(null) }}
      />
    </>
  )
}