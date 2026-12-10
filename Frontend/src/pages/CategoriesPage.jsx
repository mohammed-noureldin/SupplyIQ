import { useEffect, useMemo, useState } from 'react'
import { Edit3, Plus, Tags, Trash2 } from 'lucide-react'
import PageHeader from '../components/PageHeader'
import Modal from '../components/Modal'
import FormField from '../components/FormField'
import ConfirmDialog from '../components/ConfirmDialog'
import EmptyState from '../components/EmptyState'
import { useApp } from '../context/AppContext'
import { api, getAllPages } from '../lib/api'
import { useT } from '../i18n'

const emptyForm = { name: '', description: '', isActive: true }

export default function CategoriesPage() { const t = useT();
  const { user } = useApp()
  const isManager = user?.role === 'Manager'

  const [categories, setCategories] = useState([])
  const [products, setProducts] = useState([])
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
      const [categoryList, productList] = await Promise.all([
        getAllPages('/api/categories'),
        getAllPages('/api/products'),
      ])
      setCategories(categoryList)
      setProducts(productList)
    } catch (err) {
      setError(err.message)
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => { load() }, [])

  // عدد المنتجات في كل تصنيف، محسوب من قائمة المنتجات الحقيقية
  const productCounts = useMemo(() => {
    const counts = {}
    for (const p of products) counts[p.categoryId] = (counts[p.categoryId] || 0) + 1
    return counts
  }, [products])

  const start = (c) => {
    setEditing(c || null)
    setForm(c ? { name: c.name, description: c.description || '', isActive: c.isActive } : emptyForm)
    setFormError('')
    setOpen(true)
  }

  const save = async (e) => {
    e.preventDefault()
    setSaving(true)
    setFormError('')
    const body = {
      name: form.name.trim(),
      description: form.description.trim() || null,
      isActive: form.isActive,
    }
    try {
      if (editing) await api.put(`/api/categories/${editing.categoryId}`, body)
      else await api.post('/api/categories', body)
      setOpen(false)
      setNotice(editing ? t('تم تعديل التصنيف') : t('تمت إضافة التصنيف'))
      load()
    } catch (err) {
      setFormError(err.status === 409
        ? t('فيه تصنيف بنفس الاسم «{{p1}}» بالفعل في شركتك.', { p1: body.name })
        : err.message)
    } finally {
      setSaving(false)
    }
  }

  const confirmDelete = async () => {
    const target = deleting
    setDeleting(null)
    setError('')
    try {
      await api.delete(`/api/categories/${target.categoryId}`)
      setNotice(t('تم حذف التصنيف'))
      load()
    } catch (err) {
      // 409 معناها فيه منتجات واقفة على التصنيف ده
      setError(err.status === 409
        ? t('التصنيف ده عليه منتجات، فمينفعش يتحذف. غيّر تصنيف المنتجات الأول أو أوقف التصنيف.')
        : err.message)
    }
  }

  return (
    <>
      <PageHeader
        title={t('التصنيفات')}
        description={t('تنظيم المنتجات في مجموعات لتسهيل البحث والتقارير.')}
        action={isManager && (
          <button className="btn-primary flex items-center gap-2" onClick={() => start()}>
            <Plus size={18} />{t('تصنيف جديد')}</button>
        )}
      />

      {error && <div className="mb-4 rounded-xl bg-rose-50 px-4 py-3 text-sm font-semibold text-rose-700">{error}</div>}
      {notice && <div className="mb-4 rounded-xl bg-emerald-50 px-4 py-3 text-sm font-semibold text-emerald-700">{notice}</div>}

      {loading ? (
        <p className="py-10 text-center text-sm text-slate-400">{t('جارٍ تحميل التصنيفات...')}</p>
      ) : (
        <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
          {categories.map(c => (
            <div key={c.categoryId} className="card-shadow rounded-2xl border border-slate-100 bg-white p-5">
              <div className="flex items-start justify-between">
                <div className="rounded-2xl bg-teal-50 p-3 text-teal-700"><Tags size={22} /></div>
                {isManager && (
                  <div className="flex gap-1">
                    <button className="btn-ghost" title={t('تعديل')} onClick={() => start(c)}><Edit3 size={16} /></button>
                    <button className="btn-ghost hover:text-rose-600" title={t('حذف')} onClick={() => setDeleting(c)}><Trash2 size={16} /></button>
                  </div>
                )}
              </div>
              <div className="mt-4 flex items-center gap-2">
                <h3 className="font-extrabold text-slate-800">{c.name}</h3>
                {!c.isActive && <span className="badge bg-slate-100 text-slate-500">{t('موقوف')}</span>}
              </div>
              <p className="mt-1 min-h-6 text-sm text-slate-400">{c.description || t('بدون وصف')}</p>
              <div className="mt-4 border-t border-slate-100 pt-3 text-xs text-slate-500">
                {t('{{p1}} منتج', { p1: productCounts[c.categoryId] || 0 })}
              </div>
            </div>
          ))}
        </div>
      )}

      {!loading && !categories.length && <EmptyState title={t('لا توجد تصنيفات')} description={t('ابدأ بإضافة أول تصنيف قبل إضافة المنتجات.')} />}

      <Modal open={open} onClose={() => setOpen(false)} title={editing ? t('تعديل التصنيف') : t('إضافة تصنيف')}>
        <form onSubmit={save} className="space-y-4">
          <FormField label={t('اسم التصنيف')} required>
            <input required maxLength={100} className="field" value={form.name} onChange={e => setForm({ ...form, name: e.target.value })} />
          </FormField>
          <FormField label={t('الوصف')}>
            <textarea maxLength={500} className="field min-h-24" value={form.description} onChange={e => setForm({ ...form, description: e.target.value })} />
          </FormField>
          <label className="flex items-center gap-2 text-sm text-slate-600">
            <input type="checkbox" checked={form.isActive} onChange={e => setForm({ ...form, isActive: e.target.checked })} />{t('التصنيف نشط')}</label>
          {formError && <p className="rounded-xl bg-rose-50 p-3 text-sm text-rose-700">{formError}</p>}
          <button disabled={saving} className="btn-primary">{saving ? t('جارٍ الحفظ...') : t('حفظ')}</button>
        </form>
      </Modal>

      <ConfirmDialog
        open={!!deleting}
        onClose={() => setDeleting(null)}
        title={t('حذف التصنيف')}
        message={t('لا يمكن حذف تصنيف مرتبط بمنتجات. احذف أو غيّر تصنيف المنتجات أولاً.')}
        onConfirm={confirmDelete}
      />
    </>
  )
}
