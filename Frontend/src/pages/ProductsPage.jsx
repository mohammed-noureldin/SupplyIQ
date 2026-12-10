import { useEffect, useMemo, useState } from 'react'
import { Edit3, Package, Plus, Trash2 } from 'lucide-react'
import PageHeader from '../components/PageHeader'
import Modal from '../components/Modal'
import FormField from '../components/FormField'
import SearchBar from '../components/SearchBar'
import ConfirmDialog from '../components/ConfirmDialog'
import EmptyState from '../components/EmptyState'
import { useApp } from '../context/AppContext'
import { api, getAllPages } from '../lib/api'
import { currency, number } from '../lib/utils'
import { useT } from '../i18n'

const emptyForm = { name: '', code: '', barcode: '', description: '', categoryId: '', unit: 'قطعة', price: '', minStockLevel: '10', isActive: true }

export default function ProductsPage() { const t = useT();
  const { user } = useApp()
  const isManager = user?.role === 'Manager'

  const [products, setProducts] = useState([])
  const [categories, setCategories] = useState([])
  const [stockByProduct, setStockByProduct] = useState({})
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')

  const [query, setQuery] = useState('')
  const [category, setCategory] = useState('all')
  const [open, setOpen] = useState(false)
  const [editing, setEditing] = useState(null)
  const [deleting, setDeleting] = useState(null)
  const [form, setForm] = useState(emptyForm)
  const [formError, setFormError] = useState('')
  const [saving, setSaving] = useState(false)

  // بنجيب المنتجات والتصنيفات، وبنحسب رصيد كل منتج من أرصدة المخزون
  const load = async () => {
    setLoading(true)
    setError('')
    try {
      const [productList, categoryList, balances] = await Promise.all([
        getAllPages('/api/products'),
        getAllPages('/api/categories'),
        getAllPages('/api/stock/balances'),
      ])
      const totals = {}
      for (const balance of balances) {
        totals[balance.productId] = (totals[balance.productId] || 0) + balance.quantityOnHand
      }
      setProducts(productList)
      setCategories(categoryList)
      setStockByProduct(totals)
    } catch (err) {
      setError(err.message)
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => { load() }, [])

  const rows = useMemo(() => products.filter(p =>
    (p.name.toLowerCase().includes(query.toLowerCase()) || p.code.toLowerCase().includes(query.toLowerCase())) &&
    (category === 'all' || p.categoryId === Number(category))
  ), [products, query, category])

  const startAdd = () => {
    setEditing(null)
    setForm({ ...emptyForm, unit: t('قطعة'), categoryId: categories[0] ? String(categories[0].categoryId) : '' })
    setFormError('')
    setOpen(true)
  }

  const startEdit = (p) => {
    setEditing(p)
    setForm({
      name: p.name,
      code: p.code,
      barcode: p.barcode || '',
      description: p.description || '',
      categoryId: String(p.categoryId),
      unit: p.unit,
      price: String(p.price),
      minStockLevel: String(p.minStockLevel),
      isActive: p.isActive,
    })
    setFormError('')
    setOpen(true)
  }

  const save = async (e) => {
    e.preventDefault()
    setSaving(true)
    setFormError('')
    const body = {
      categoryId: Number(form.categoryId),
      code: form.code.trim(),
      barcode: form.barcode.trim() || null,
      name: form.name.trim(),
      description: form.description.trim() || null,
      unit: form.unit.trim(),
      price: Number(form.price),
      minStockLevel: Number(form.minStockLevel),
      isActive: form.isActive,
    }
    try {
      if (editing) await api.put(`/api/products/${editing.productId}`, body)
      else await api.post('/api/products', body)
      setOpen(false)
      setNotice(editing ? t('تم تعديل المنتج') : t('تمت إضافة المنتج'))
      load()
    } catch (err) {
      setFormError(err.status === 409
        ? t('فيه منتج تاني بنفس الكود أو الباركود في شركتك. غيّر الكود.')
        : err.message)
    } finally {
      setSaving(false)
    }
  }

  const toggleStatus = async (p) => {
    setError('')
    try {
      await api.patch(`/api/products/${p.productId}/status`, { isActive: !p.isActive })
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
      await api.delete(`/api/products/${target.productId}`)
      setNotice(t('تم حذف المنتج'))
      load()
    } catch (err) {
      // 409 معناها المنتج عليه حركات أو أرصدة، فالباك إند بيرفض الحذف
      setError(err.status === 409
        ? t('المنتج ده عليه حركات أو أرصدة مخزون، فمينفعش يتحذف. اعمل له إخفاء (غير نشط) بدل الحذف.')
        : err.message)
    }
  }

  return (
    <>
      <PageHeader
        title={t('إدارة المنتجات')}
        description={t('إضافة المنتجات وتصنيفها ومتابعة أسعارها وحدود إعادة الطلب.')}
        action={isManager && (
          <button className="btn-primary flex items-center gap-2" onClick={startAdd}>
            <Plus size={18} />{t('إضافة منتج')}</button>
        )}
      />

      {error && <div className="mb-4 rounded-xl bg-rose-50 px-4 py-3 text-sm font-semibold text-rose-700">{error}</div>}
      {notice && <div className="mb-4 rounded-xl bg-emerald-50 px-4 py-3 text-sm font-semibold text-emerald-700">{notice}</div>}

      <div className="card-shadow rounded-2xl border border-slate-100 bg-white p-4">
        <div className="mb-4 flex flex-wrap gap-3">
          <SearchBar value={query} onChange={setQuery} placeholder={t('ابحث بالاسم أو كود المنتج...')} />
          <select className="field max-w-[220px]" value={category} onChange={e => setCategory(e.target.value)}>
            <option value="all">{t('كل التصنيفات')}</option>
            {categories.map(c => <option key={c.categoryId} value={c.categoryId}>{c.name}</option>)}
          </select>
          <span className="self-center text-xs text-slate-400">{t('{{p1}} منتج', { p1: rows.length })}</span>
        </div>

        {loading ? (
          <p className="py-10 text-center text-sm text-slate-400">{t('جارٍ تحميل المنتجات...')}</p>
        ) : rows.length ? (
          <div className="overflow-x-auto">
            <table className="w-full min-w-[850px] text-right">
              <thead className="table-head">
                <tr>
                  {[t('المنتج'), t('كود المنتج'), t('التصنيف'), t('الوحدة'), t('سعر الوحدة'), t('الرصيد الحالي'), t('حد الطلب'), t('الحالة'), t('إجراءات')].map(x => (
                    <th key={x} className="px-4 py-3">{x}</th>
                  ))}
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-50">
                {rows.map(p => (
                  <tr key={p.productId} className="text-sm hover:bg-slate-50/70">
                    <td className="px-4 py-4">
                      <div className="flex items-center gap-3">
                        <div className="rounded-xl bg-teal-50 p-2 text-teal-700"><Package size={18} /></div>
                        <span className="font-bold text-slate-700">{p.name}</span>
                      </div>
                    </td>
                    <td className="px-4 py-4 font-mono text-xs text-slate-500" dir="ltr">{p.code}</td>
                    <td className="px-4 py-4 text-slate-500">{p.categoryName}</td>
                    <td className="px-4 py-4 text-slate-500">{p.unit}</td>
                    <td className="px-4 py-4 font-bold">{currency(p.price)}</td>
                    <td className="px-4 py-4 font-extrabold text-slate-700">{number(stockByProduct[p.productId] || 0)}</td>
                    <td className="px-4 py-4 text-slate-500">{number(p.minStockLevel)}</td>
                    <td className="px-4 py-4">
                      {isManager ? (
                        <button
                          className={`badge ${p.isActive ? 'bg-emerald-50 text-emerald-700' : 'bg-slate-100 text-slate-500'}`}
                          title={t('تغيير حالة المنتج')}
                          onClick={() => toggleStatus(p)}
                        >
                          {p.isActive ? t('نشط') : t('مخفي')}
                        </button>
                      ) : (
                        <span className={`badge ${p.isActive ? 'bg-emerald-50 text-emerald-700' : 'bg-slate-100 text-slate-500'}`}>
                          {p.isActive ? t('نشط') : t('مخفي')}
                        </span>
                      )}
                    </td>
                    <td className="px-4 py-4">
                      {isManager ? (
                        <div className="flex gap-1">
                          <button className="btn-ghost" title={t('تعديل')} onClick={() => startEdit(p)}><Edit3 size={16} /></button>
                          <button className="btn-ghost hover:text-rose-600" title={t('حذف')} onClick={() => setDeleting(p)}><Trash2 size={16} /></button>
                        </div>
                      ) : (
                        <span className="text-xs text-slate-400">{t('للمدير فقط')}</span>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        ) : (
          <EmptyState title={t('لا توجد منتجات مطابقة')} description={t('جرّب تغيير البحث أو أضف منتجاً جديداً.')} />
        )}
      </div>

      <Modal open={open} onClose={() => setOpen(false)} title={editing ? t('تعديل المنتج') : t('إضافة منتج جديد')}>
        <form onSubmit={save} className="space-y-4">
          <FormField label={t('اسم المنتج')} required>
            <input required maxLength={150} className="field" value={form.name} onChange={e => setForm({ ...form, name: e.target.value })} placeholder={t('مثال: ورق تصوير A4')} />
          </FormField>
          <div className="grid gap-4 sm:grid-cols-2">
            <FormField label={t('كود المنتج')} required>
              <input required maxLength={50} className="field" dir="ltr" value={form.code} onChange={e => setForm({ ...form, code: e.target.value })} placeholder="PAP-A4-001" />
            </FormField>
            <FormField label={t('الباركود')}>
              <input maxLength={50} className="field" dir="ltr" value={form.barcode} onChange={e => setForm({ ...form, barcode: e.target.value })} placeholder="6221234567890" />
            </FormField>
            <FormField label={t('التصنيف')} required>
              <select required className="field" value={form.categoryId} onChange={e => setForm({ ...form, categoryId: e.target.value })}>
                <option value="">{t('اختر تصنيفاً')}</option>
                {categories.map(c => <option key={c.categoryId} value={c.categoryId}>{c.name}</option>)}
              </select>
            </FormField>
            <FormField label={t('الوحدة')} required>
              <input required maxLength={20} className="field" value={form.unit} onChange={e => setForm({ ...form, unit: e.target.value })} placeholder={t('قطعة / علبة / كرتونة')} />
            </FormField>
            <FormField label={t('سعر الوحدة (جنيه)')} required>
              <input required min="0" step="0.01" type="number" className="field" value={form.price} onChange={e => setForm({ ...form, price: e.target.value })} />
            </FormField>
            <FormField label={t('حد إعادة الطلب')} required>
              <input required min="0" type="number" className="field" value={form.minStockLevel} onChange={e => setForm({ ...form, minStockLevel: e.target.value })} />
            </FormField>
          </div>
          <FormField label={t('الوصف')}>
            <textarea maxLength={1000} className="field min-h-20" value={form.description} onChange={e => setForm({ ...form, description: e.target.value })} />
          </FormField>
          <label className="flex items-center gap-2 text-sm text-slate-600">
            <input type="checkbox" checked={form.isActive} onChange={e => setForm({ ...form, isActive: e.target.checked })} />{t('المنتج نشط')}</label>
          {formError && <p className="rounded-xl bg-rose-50 p-3 text-sm text-rose-700">{formError}</p>}
          <div className="flex gap-2 pt-2">
            <button disabled={saving} className="btn-primary">{saving ? t('جارٍ الحفظ...') : t('حفظ المنتج')}</button>
            <button type="button" className="btn-secondary" onClick={() => setOpen(false)}>{t('إلغاء')}</button>
          </div>
        </form>
      </Modal>

      <ConfirmDialog
        open={!!deleting}
        onClose={() => setDeleting(null)}
        title={t('حذف المنتج')}
        message={t('هل تريد حذف المنتج {{p1}}؟ لو كان مرتبطاً بحركات أو أرصدة مخزون، السيرفر هيرفض الحذف وهيطلب منك إخفاؤه بدلاً من ذلك.', { p1: deleting?.name })}
        onConfirm={confirmDelete}
      />
    </>
  )
}
