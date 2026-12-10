import { useEffect, useMemo, useState } from 'react'
import { AlertTriangle, ArrowLeft, Boxes, ClipboardList, Package, ShoppingCart } from 'lucide-react'
import { Link } from 'react-router-dom'
import { Bar, BarChart, CartesianGrid, Cell, Pie, PieChart, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts'
import { useApp } from '../context/AppContext'
import { usePurchasing } from '../context/PurchasingContext'
import { api, getAllPages } from '../lib/api'
import { dateShort, number, statusLabel } from '../lib/utils'
import PageHeader from '../components/PageHeader'
import StatCard from '../components/StatCard'
import StatusBadge from '../components/StatusBadge'
import { useT } from '../i18n'

export default function DashboardPage() {
  const t = useT()
  const { user } = useApp()
  const { data: purchasingData, loading: purchasingLoading } = usePurchasing()

  const [products, setProducts] = useState([])
  const [categories, setCategories] = useState([])
  const [balances, setBalances] = useState([])
  const [lowStock, setLowStock] = useState([])
  const [movements, setMovements] = useState([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')

  useEffect(() => {
    let cancelled = false
    const load = async () => {
      setLoading(true)
      setError('')
      try {
        const [productList, categoryList, balanceList, lowStockList, movementPage] = await Promise.all([
          getAllPages('/api/products'),
          getAllPages('/api/categories'),
          getAllPages('/api/stock/balances'),
          getAllPages('/api/stock/low-stock'),
          api.get('/api/stock/movements', { page: 1, pageSize: 6 }),
        ])
        if (cancelled) return
        setProducts(productList)
        setCategories(categoryList)
        setBalances(balanceList)
        setLowStock(lowStockList)
        setMovements(movementPage?.items || [])
      } catch (err) {
        if (!cancelled) setError(err.message)
      } finally {
        if (!cancelled) setLoading(false)
      }
    }
    load()
    return () => { cancelled = true }
  }, [user?.companyId])

  const activeProducts = useMemo(() => products.filter(p => p.isActive), [products])
  const productsById = useMemo(
    () => Object.fromEntries(products.map(p => [p.productId, p])),
    [products],
  )
  const stockByProduct = useMemo(() => {
    const map = {}
    for (const b of balances) {
      map[b.productId] = (map[b.productId] || 0) + Number(b.quantityOnHand || 0)
    }
    return map
  }, [balances])
  const totalStock = useMemo(
    () => balances.reduce((sum, b) => sum + Number(b.quantityOnHand || 0), 0),
    [balances],
  )

  const canViewPurchaseRequests = ['Manager', 'PurchasingOfficer'].includes(user?.role)
  const pendingRequests = useMemo(
    () => (purchasingData?.purchaseRequests || []).filter(r => r.status === 'PendingApproval'),
    [purchasingData],
  )
  const openOrders = useMemo(
    () => (purchasingData?.purchaseOrders || []).filter(o => ['Sent', 'PartiallyReceived'].includes(o.status)),
    [purchasingData],
  )
  const openRecs = useMemo(
    () => (purchasingData?.recommendations || []).filter(r => r.status === 'Open'),
    [purchasingData],
  )

  const chart = useMemo(
    () => categories.map(c => ({
      name: c.name,
      qty: activeProducts
        .filter(p => p.categoryId === c.categoryId)
        .reduce((sum, p) => sum + (stockByProduct[p.productId] || 0), 0),
    })),
    [categories, activeProducts, stockByProduct],
  )

  const pie = useMemo(
    () => [
      { name: t('متاح'), value: Math.max(totalStock, 0) },
      { name: t('حد إعادة الطلب'), value: lowStock.reduce((sum, p) => sum + Number(p.minStockLevel || 0), 0) },
    ],
    [totalStock, lowStock, t],
  )

  const isLoading = loading || purchasingLoading

  return (
    <>
      <PageHeader
        title={t('لوحة التحكم')}
        description={t('نظرة عامة على المخزون والمشتريات وأهم التنبيهات.')}
        eyebrow={t('مرحباً بك في SupplyIQ')}
        action={
          <Link to="/reports" className="btn-secondary flex items-center gap-2 text-sm">
            {t('عرض التقارير')} <ArrowLeft size={16} />
          </Link>
        }
      />

      {error && (
        <div className="mb-5 rounded-xl bg-rose-50 p-4 text-sm font-semibold text-rose-700">
          {error}
        </div>
      )}

      {isLoading ? (
        <div className="card-shadow rounded-2xl border border-slate-100 bg-white p-12 text-center text-sm text-slate-400">
          {t('جارٍ تحميل لوحة التحكم...')}
        </div>
      ) : (
        <>
          <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
            <StatCard
              title={t('إجمالي المنتجات')}
              value={number(activeProducts.length)}
              subtitle={t('منتج نشط')}
              icon={Package}
              tone="teal"
            />
            <StatCard
              title={t('إجمالي وحدات المخزون')}
              value={number(totalStock)}
              subtitle={t('في جميع المخازن')}
              icon={Boxes}
              tone="blue"
            />
            <StatCard
              title={t('أصناف منخفضة المخزون')}
              value={number(lowStock.length)}
              subtitle={t('تحتاج متابعة')}
              icon={AlertTriangle}
              tone="amber"
            />
            {canViewPurchaseRequests ? (
              <StatCard
                title={t('طلبات بانتظار الموافقة')}
                value={number(pendingRequests.length)}
                subtitle={t('طلبات شراء معلقة')}
                icon={ClipboardList}
                tone="rose"
              />
            ) : (
              <StatCard
                title={t('أوامر بانتظار الاستلام')}
                value={number(openOrders.length)}
                subtitle={t('أوامر شراء مفتوحة')}
                icon={ShoppingCart}
                tone="rose"
              />
            )}
          </div>

          <div className="mt-6 grid gap-5 xl:grid-cols-3">
            <div className="card-shadow rounded-2xl border border-slate-100 bg-white p-5 xl:col-span-2">
              <div className="mb-5 flex items-center justify-between">
                <div>
                  <h3 className="font-extrabold text-slate-800">{t('توزيع المخزون حسب التصنيف')}</h3>
                  <p className="mt-1 text-xs text-slate-400">{t('إجمالي الكميات المسجلة لكل تصنيف')}</p>
                </div>
                <span className="rounded-lg bg-teal-50 px-3 py-1.5 text-xs font-bold text-teal-700">
                  {t('تحليل المخزون')}
                </span>
              </div>
              <div className="h-[260px]" dir="ltr">
                <ResponsiveContainer width="100%" height="100%">
                  <BarChart data={chart} margin={{ top: 5, right: 10, left: -20, bottom: 5 }}>
                    <CartesianGrid strokeDasharray="3 3" vertical={false} stroke="#edf1f3" />
                    <XAxis dataKey="name" tick={{ fontSize: 11, fill: '#82939b' }} axisLine={false} tickLine={false} />
                    <YAxis tick={{ fontSize: 11, fill: '#82939b' }} axisLine={false} tickLine={false} />
                    <Tooltip cursor={{ fill: '#f4f8f8' }} />
                    <Bar dataKey="qty" name={t('الكمية')} fill="#159b87" radius={[7, 7, 0, 0]} barSize={38} />
                  </BarChart>
                </ResponsiveContainer>
              </div>
            </div>

            <div className="card-shadow rounded-2xl border border-slate-100 bg-white p-5">
              <h3 className="font-extrabold text-slate-800">{t('ملخص حالة المخزون')}</h3>
              <p className="mt-1 text-xs text-slate-400">{t('مؤشرات سريعة')}</p>
              <div className="relative mt-4 h-[190px]" dir="ltr">
                <ResponsiveContainer width="100%" height="100%">
                  <PieChart>
                    <Pie data={pie} dataKey="value" innerRadius={58} outerRadius={82} paddingAngle={4}>
                      <Cell fill="#159b87" />
                      <Cell fill="#f5b84b" />
                    </Pie>
                    <Tooltip />
                  </PieChart>
                </ResponsiveContainer>
                <div className="pointer-events-none absolute inset-0 flex flex-col items-center justify-center">
                  <b className="text-2xl text-slate-800">{number(activeProducts.length)}</b>
                  <span className="text-[11px] text-slate-400">{t('منتج نشط')}</span>
                </div>
              </div>
              <div className="space-y-3">
                <div className="flex items-center justify-between text-sm">
                  <span className="flex items-center gap-2 text-slate-500">
                    <i className="h-2.5 w-2.5 rounded-full bg-teal-600" /> {t('إجمالي الرصيد')}
                  </span>
                  <b>{number(totalStock)}</b>
                </div>
                <div className="flex items-center justify-between text-sm">
                  <span className="flex items-center gap-2 text-slate-500">
                    <i className="h-2.5 w-2.5 rounded-full bg-amber-400" /> {t('أصناف منخفضة')}
                  </span>
                  <b>{number(lowStock.length)}</b>
                </div>
              </div>
            </div>
          </div>

          <div className="mt-5 grid gap-5 xl:grid-cols-2">
            <div className="card-shadow overflow-hidden rounded-2xl border border-slate-100 bg-white">
              <div className="flex items-center justify-between border-b border-slate-100 p-5">
                <div>
                  <h3 className="font-extrabold">{t('تنبيهات المخزون')}</h3>
                  <p className="mt-1 text-xs text-slate-400">{t('الأصناف عند حد إعادة الطلب أو أقل')}</p>
                </div>
                <Link to="/stock" className="text-xs font-bold text-teal-700">{t('كل المخزون ←')}</Link>
              </div>
              {lowStock.length ? (
                <div className="divide-y divide-slate-50">
                  {lowStock.slice(0, 5).map(p => {
                    const unit = productsById[p.productId]?.unit || ''
                    return (
                      <div key={p.productId} className="flex items-center justify-between gap-3 px-5 py-3">
                        <div className="min-w-0">
                          <p className="truncate text-sm font-bold text-slate-700">{p.productName}</p>
                          <p className="mt-1 text-xs text-slate-400">{p.productCode}</p>
                        </div>
                        <div className="text-left">
                          <p className="text-sm font-extrabold text-rose-600">
                            {number(p.totalQuantityOnHand)}{unit ? ` ${unit}` : ''}
                          </p>
                          <p className="text-[11px] text-slate-400">
                            {t('الحد: {{p1}}', { p1: number(p.minStockLevel) })}
                          </p>
                        </div>
                      </div>
                    )
                  })}
                </div>
              ) : (
                <p className="p-8 text-center text-sm text-slate-400">{t('لا توجد تنبيهات حالياً')}</p>
              )}
            </div>

            <div className="card-shadow overflow-hidden rounded-2xl border border-slate-100 bg-white">
              <div className="flex items-center justify-between border-b border-slate-100 p-5">
                <div>
                  <h3 className="font-extrabold">{t('التوصيات المفتوحة')}</h3>
                  <p className="mt-1 text-xs text-slate-400">{t('اقتراحات النظام للشراء')}</p>
                </div>
                <Link to="/recommendations" className="text-xs font-bold text-teal-700">{t('عرض الكل ←')}</Link>
              </div>
              {openRecs.length ? (
                <div className="divide-y divide-slate-50">
                  {openRecs.slice(0, 4).map(r => {
                    const unit = productsById[r.productId]?.unit || t('وحدة')
                    return (
                      <div key={r.recommendationId} className="flex items-center justify-between gap-3 px-5 py-3">
                        <div className="min-w-0">
                          <p className="truncate text-sm font-bold text-slate-700">{r.productName}</p>
                          <p className="mt-1 truncate text-xs text-slate-400">
                            {r.suggestedSupplierName || t('غير محدد')}
                          </p>
                        </div>
                        <div className="text-left">
                          <p className="text-sm font-extrabold text-teal-700">
                            {number(r.suggestedQuantity)} {unit}
                          </p>
                          <StatusBadge status={r.status} />
                        </div>
                      </div>
                    )
                  })}
                </div>
              ) : (
                <p className="p-8 text-center text-sm text-slate-400">{t('لا توجد توصيات مفتوحة')}</p>
              )}
            </div>
          </div>

          <div className="card-shadow mt-5 overflow-hidden rounded-2xl border border-slate-100 bg-white">
            <div className="flex items-center justify-between border-b border-slate-100 p-5">
              <div>
                <h3 className="font-extrabold">{t('آخر حركات المخزون')}</h3>
                <p className="mt-1 text-xs text-slate-400">{t('أحدث العمليات المسجلة')}</p>
              </div>
              <Link to="/stock" className="text-xs font-bold text-teal-700">{t('سجل الحركات ←')}</Link>
            </div>
            {movements.length ? (
              <div className="overflow-x-auto">
                <table className="w-full min-w-[650px] text-right">
                  <thead className="table-head">
                    <tr>
                      <th className="px-5 py-3">{t('المنتج')}</th>
                      <th className="px-5 py-3">{t('نوع الحركة')}</th>
                      <th className="px-5 py-3">{t('الكمية')}</th>
                      <th className="px-5 py-3">{t('التاريخ')}</th>
                      <th className="px-5 py-3">{t('ملاحظات')}</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-slate-50">
                    {movements.map(m => (
                      <tr key={m.movementId} className="text-sm">
                        <td className="px-5 py-3 font-bold text-slate-700">{m.productName}</td>
                        <td className="px-5 py-3">
                          <span className="text-xs font-bold text-slate-600">{statusLabel(m.movementType)}</span>
                        </td>
                        <td className="px-5 py-3 font-bold">{number(m.quantity)}</td>
                        <td className="px-5 py-3 text-slate-500">{dateShort(m.movementDate)}</td>
                        <td className="px-5 py-3 text-slate-400">{m.reason || '—'}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            ) : (
              <p className="p-8 text-center text-sm text-slate-400">{t('لا توجد حركات مخزون بعد.')}</p>
            )}
          </div>
        </>
      )}
    </>
  )
}
