import { useEffect, useMemo, useState } from 'react'
import { AlertTriangle, Plus } from 'lucide-react'
import PageHeader from '../components/PageHeader'
import Modal from '../components/Modal'
import FormField from '../components/FormField'
import SearchBar from '../components/SearchBar'
import StatusBadge from '../components/StatusBadge'
import { useApp } from '../context/AppContext'
import { api, getAllPages } from '../lib/api'
import { dateTime, number } from '../lib/utils'
import { useT } from '../i18n'

const emptyForm = { productId: '', type: 'IN', quantity: 1, fromWarehouseId: '', toWarehouseId: '', reason: '' }

export default function StockPage() { const t = useT();
  const { user } = useApp()
  // تسجيل الحركات مسموح للمدير وأمين المخزن بس (زي [Authorize] في StockController)
  const canRecord = user?.role === 'Manager' || user?.role === 'WarehouseKeeper'

  const [tab, setTab] = useState('balances')
  const [balances, setBalances] = useState([])
  const [movements, setMovements] = useState([])
  const [lowStock, setLowStock] = useState([])
  const [products, setProducts] = useState([])
  const [warehouses, setWarehouses] = useState([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [query, setQuery] = useState('')

  const [open, setOpen] = useState(false)
  const [form, setForm] = useState(emptyForm)
  const [formError, setFormError] = useState('')
  const [saving, setSaving] = useState(false)

  const load = async () => {
    setLoading(true)
    setError('')
    try {
      const [balanceList, movementList, lowStockList, productList, warehouseList] = await Promise.all([
        getAllPages('/api/stock/balances'),
        getAllPages('/api/stock/movements'),
        getAllPages('/api/stock/low-stock'),
        getAllPages('/api/products'),
        getAllPages('/api/warehouses'),
      ])
      setBalances(balanceList)
      setMovements(movementList)
      setLowStock(lowStockList)
      setProducts(productList)
      setWarehouses(warehouseList)
    } catch (err) {
      setError(err.message)
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => { load() }, [])

  const search = query.trim().toLowerCase()
  const balanceRows = useMemo(() => balances.filter(b => b.productName.toLowerCase().includes(search)), [balances, search])
  const movementRows = useMemo(() => movements.filter(m => m.productName.toLowerCase().includes(search)), [movements, search])
  const lowStockRows = useMemo(() => lowStock.filter(p => p.productName.toLowerCase().includes(search)), [lowStock, search])

  // في المودال بنعرض النشط بس: الباك إند بيرفض حركة على منتج أو مخزن متوقف (400)
  const activeProducts = useMemo(() => products.filter(p => p.isActive), [products])
  const activeWarehouses = useMemo(() => warehouses.filter(w => w.isActive), [warehouses])
  const missingCatalog = activeProducts.length === 0 || activeWarehouses.length === 0
  const transferNeedsTwoWarehouses = form.type === 'TRANSFER' && activeWarehouses.length < 2
  const movementBlocked = missingCatalog || transferNeedsTwoWarehouses

  const startMovement = () => {
    setForm({
      ...emptyForm,
      productId: activeProducts[0] ? String(activeProducts[0].productId) : '',
      fromWarehouseId: activeWarehouses[0] ? String(activeWarehouses[0].warehouseId) : '',
      toWarehouseId: activeWarehouses[1] ? String(activeWarehouses[1].warehouseId) : (activeWarehouses[0] ? String(activeWarehouses[0].warehouseId) : ''),
    })
    setFormError('')
    setOpen(true)
  }

  const save = async (e) => {
    e.preventDefault()
    if (movementBlocked) return
    setSaving(true)
    setFormError('')
    const quantity = Number(form.quantity)
    const reason = form.reason.trim() || null

    try {
      if (form.type === 'IN') {
        // في الباك إند: IN بياخد warehouseId = المخزن المستلم
        await api.post('/api/stock/in', { productId: Number(form.productId), warehouseId: Number(form.toWarehouseId), quantity, reason })
      } else if (form.type === 'OUT') {
        // OUT بياخد warehouseId = المخزن الصارف
        await api.post('/api/stock/out', { productId: Number(form.productId), warehouseId: Number(form.fromWarehouseId), quantity, reason })
      } else {
        await api.post('/api/stock/transfer', {
          productId: Number(form.productId),
          fromWarehouseId: Number(form.fromWarehouseId),
          toWarehouseId: Number(form.toWarehouseId),
          quantity,
          reason,
        })
      }
      setOpen(false)
      load()
    } catch (err) {
      // 409 من الباك إند هنا معناها تعارض تحديث على نفس الرصيد (RowVersion)
      setFormError(err.status === 409
        ? t('حاول تاني، حد تاني عدّل نفس الرصيد في نفس اللحظة')
        : err.message)
    } finally {
      setSaving(false)
    }
  }

  return (
    <>
      <PageHeader
        title={t('أرصدة المخزون')}
        description={t('متابعة رصيد كل منتج في كل مخزن وتسجيل الإضافة والصرف والتحويل.')}
        action={canRecord && (
          <button className="btn-primary flex items-center gap-2" onClick={startMovement}>
            <Plus size={18} />{t('حركة مخزون جديدة')}</button>
        )}
      />

      {error && <div className="mb-4 rounded-xl bg-rose-50 px-4 py-3 text-sm font-semibold text-rose-700">{error}</div>}

      <div className="mb-4 flex gap-2 rounded-xl bg-slate-100 p-1.5 sm:w-fit">
        {[['balances', t('الأرصدة')], ['movements', t('سجل الحركات')], ['low', t('تحت حد الطلب')]].map(([key, label]) => (
          <button
            key={key}
            onClick={() => setTab(key)}
            className={`rounded-lg px-5 py-2 text-sm font-bold ${tab === key ? 'bg-white text-teal-700 shadow-sm' : 'text-slate-500'}`}
          >
            {label}
          </button>
        ))}
      </div>

      <div className="card-shadow rounded-2xl border border-slate-100 bg-white p-4">
        <div className="mb-4 flex flex-wrap items-center gap-3">
          <SearchBar value={query} onChange={setQuery} placeholder={t('ابحث عن منتج...')} />
          <span className="text-xs text-slate-400">
            {t('{{p1}} سجل', { p1: tab === 'balances' ? balanceRows.length : tab === 'movements' ? movementRows.length : lowStockRows.length })}
          </span>
        </div>

        {loading ? (
          <p className="py-10 text-center text-sm text-slate-400">{t('جارٍ تحميل بيانات المخزون...')}</p>
        ) : tab === 'balances' ? (
          <div className="overflow-x-auto">
            <table className="w-full min-w-[760px] text-right">
              <thead className="table-head">
                <tr>{[t('المنتج'), t('كود المنتج'), t('المخزن'), t('الرصيد'), t('إجمالي المنتج'), t('الحالة')].map(x => <th key={x} className="px-4 py-3">{x}</th>)}</tr>
              </thead>
              <tbody className="divide-y divide-slate-50">
                {balanceRows.map(b => (
                  <tr key={`${b.productId}-${b.warehouseId}`} className="text-sm">
                    <td className="px-4 py-4 font-bold">{b.productName}</td>
                    <td className="px-4 py-4 font-mono text-xs text-slate-500" dir="ltr">{b.productCode}</td>
                    <td className="px-4 py-4 text-slate-500">{b.warehouseName}</td>
                    <td className="px-4 py-4 font-extrabold">{number(b.quantityOnHand)}</td>
                    <td className="px-4 py-4 text-slate-600">{number(b.totalProductQuantity)}</td>
                    <td className="px-4 py-4">
                      {b.isLowStock
                        ? <span className="badge bg-rose-50 text-rose-700">{t('منخفض')}</span>
                        : <span className="badge bg-emerald-50 text-emerald-700">{t('متاح')}</span>}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
            {!balanceRows.length && <p className="py-8 text-center text-sm text-slate-400">{t('لا توجد أرصدة مسجلة بعد. سجّل حركة إضافة للمخزون الأول.')}</p>}
          </div>
        ) : tab === 'movements' ? (
          <div className="overflow-x-auto">
            <table className="w-full min-w-[850px] text-right">
              <thead className="table-head">
                <tr>{[t('المنتج'), t('نوع الحركة'), t('الكمية'), t('من مخزن'), t('إلى مخزن'), t('التاريخ'), t('ملاحظات')].map(x => <th key={x} className="px-4 py-3">{x}</th>)}</tr>
              </thead>
              <tbody className="divide-y divide-slate-50">
                {movementRows.map(m => (
                  <tr key={m.movementId} className="text-sm">
                    <td className="px-4 py-3 font-bold">{m.productName}</td>
                    <td className="px-4 py-3"><StatusBadge status={m.movementType} /></td>
                    <td className="px-4 py-3 font-bold">{number(m.quantity)}</td>
                    <td className="px-4 py-3 text-slate-500">{m.fromWarehouseName || '—'}</td>
                    <td className="px-4 py-3 text-slate-500">{m.toWarehouseName || '—'}</td>
                    <td className="px-4 py-3 text-slate-500">{dateTime(m.movementDate)}</td>
                    <td className="px-4 py-3 text-slate-400">{m.reason || '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
            {!movementRows.length && <p className="py-8 text-center text-sm text-slate-400">{t('لا توجد حركات مخزون بعد.')}</p>}
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full min-w-[700px] text-right">
              <thead className="table-head">
                <tr>{[t('المنتج'), t('كود المنتج'), t('الرصيد الكلي'), t('حد الطلب'), t('عدد المخازن')].map(x => <th key={x} className="px-4 py-3">{x}</th>)}</tr>
              </thead>
              <tbody className="divide-y divide-slate-50">
                {lowStockRows.map(p => (
                  <tr key={p.productId} className="text-sm">
                    <td className="px-4 py-4">
                      <span className="flex items-center gap-2 font-bold text-slate-700">
                        <AlertTriangle size={16} className="text-rose-500" />{p.productName}
                      </span>
                    </td>
                    <td className="px-4 py-4 font-mono text-xs text-slate-500" dir="ltr">{p.productCode}</td>
                    <td className="px-4 py-4 font-extrabold text-rose-600">{number(p.totalQuantityOnHand)}</td>
                    <td className="px-4 py-4 text-slate-500">{number(p.minStockLevel)}</td>
                    <td className="px-4 py-4 text-slate-500">{number(p.warehouseCount)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
            {!lowStockRows.length && <p className="py-8 text-center text-sm text-slate-400">{t('كل المنتجات فوق حد إعادة الطلب.')}</p>}
          </div>
        )}
      </div>

      <Modal open={open} onClose={() => setOpen(false)} title={t('تسجيل حركة مخزون')} subtitle={t('سيتم تحديث الأرصدة وسجل الحركات معاً.')}>
        <form onSubmit={save} className="space-y-4">
          <FormField label={t('المنتج')} required>
            <select required className="field" value={form.productId} onChange={e => setForm({ ...form, productId: e.target.value })}>
              <option value="">{t('اختر منتجاً')}</option>
              {activeProducts.map(p => <option key={p.productId} value={p.productId}>{p.name}</option>)}
            </select>
          </FormField>
          <FormField label={t('نوع الحركة')} required>
            <select className="field" value={form.type} onChange={e => setForm({ ...form, type: e.target.value })}>
              <option value="IN">{t('إضافة للمخزون')}</option>
              <option value="OUT">{t('صرف من المخزون')}</option>
              <option value="TRANSFER">{t('تحويل بين المخازن')}</option>
            </select>
          </FormField>
          <FormField label={t('الكمية')} required>
            <input type="number" min="1" required className="field" value={form.quantity} onChange={e => setForm({ ...form, quantity: e.target.value })} />
          </FormField>
          {form.type !== 'IN' && (
            <FormField label={t('من مخزن')} required>
              <select required className="field" value={form.fromWarehouseId} onChange={e => setForm({ ...form, fromWarehouseId: e.target.value })}>
                <option value="">{t('اختر مخزناً')}</option>
                {activeWarehouses.map(w => <option key={w.warehouseId} value={w.warehouseId}>{w.name}</option>)}
              </select>
            </FormField>
          )}
          {form.type !== 'OUT' && (
            <FormField label={t('إلى مخزن')} required>
              <select required className="field" value={form.toWarehouseId} onChange={e => setForm({ ...form, toWarehouseId: e.target.value })}>
                <option value="">{t('اختر مخزناً')}</option>
                {activeWarehouses.map(w => <option key={w.warehouseId} value={w.warehouseId}>{w.name}</option>)}
              </select>
            </FormField>
          )}
          <FormField label={t('ملاحظات')}>
            <textarea maxLength={200} className="field min-h-20" value={form.reason} onChange={e => setForm({ ...form, reason: e.target.value })} />
          </FormField>
          {missingCatalog && (
            <p className="rounded-xl bg-amber-50 p-3 text-sm font-semibold text-amber-800">
              {t('أضف منتجاً نشطاً ومخزناً نشطاً أولاً لتسجيل حركة مخزون.')}
            </p>
          )}
          {!missingCatalog && transferNeedsTwoWarehouses && (
            <p className="rounded-xl bg-amber-50 p-3 text-sm font-semibold text-amber-800">
              {t('التحويل بين المخازن يتطلب وجود مخزنين نشطين على الأقل.')}
            </p>
          )}
          {formError && <p className="rounded-xl bg-rose-50 p-3 text-sm text-rose-700">{formError}</p>}
          <div className="flex gap-2">
            <button disabled={saving || movementBlocked} className="btn-primary disabled:cursor-not-allowed disabled:opacity-50">{saving ? t('جارٍ التنفيذ...') : t('تنفيذ الحركة')}</button>
            <button type="button" className="btn-secondary" onClick={() => setOpen(false)}>{t('إلغاء')}</button>
          </div>
        </form>
      </Modal>
    </>
  )
}
