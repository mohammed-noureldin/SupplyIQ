import { useEffect, useMemo, useState } from 'react'
import { Download, FileText, ShoppingCart, TrendingUp } from 'lucide-react'
import PageHeader from '../components/PageHeader'
import StatCard from '../components/StatCard'
import { useApp } from '../context/AppContext'
import { usePurchasing } from '../context/PurchasingContext'
import { getAllPages } from '../lib/api'
import { currency, dateShort, downloadCSV, number, statusLabel } from '../lib/utils'
import { useT } from '../i18n'

const isoDay = (offsetDays = 0) => {
  const d = new Date()
  d.setDate(d.getDate() + offsetDays)
  const y = d.getFullYear()
  const m = String(d.getMonth() + 1).padStart(2, '0')
  const day = String(d.getDate()).padStart(2, '0')
  return `${y}-${m}-${day}`
}

const orderProductsLabel = (o) =>
  (o.items || []).map(i => i.productName).filter(Boolean).join('، ') || '—'

export default function ReportsPage() {
  const t = useT()
  const { user } = useApp()
  const { data: purchasingData, loading: purchasingLoading } = usePurchasing()

  const [defaultFrom] = useState(() => isoDay(-45))
  const [defaultTo] = useState(() => isoDay(0))
  const [from, setFrom] = useState(defaultFrom)
  const [to, setTo] = useState(defaultTo)
  const [type, setType] = useState('all')

  const [movements, setMovements] = useState([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')

  useEffect(() => {
    let cancelled = false
    const load = async () => {
      setLoading(true)
      setError('')
      try {
        const list = await getAllPages('/api/stock/movements', {
          fromDate: from || undefined,
          toDate: to || undefined,
          movementType: type === 'all' ? undefined : type,
        })
        if (!cancelled) setMovements(list)
      } catch (err) {
        if (!cancelled) setError(err.message)
      } finally {
        if (!cancelled) setLoading(false)
      }
    }
    load()
    return () => { cancelled = true }
  }, [from, to, type, user?.companyId])

  const orders = useMemo(
    () => (purchasingData?.purchaseOrders || []).filter(o => {
      const raw = o.orderDate || o.createdAt
      if (!raw) return false
      const d = String(raw).slice(0, 10)
      if (from && d < from) return false
      if (to && d > to) return false
      return true
    }),
    [purchasingData, from, to],
  )

  const totalIn = useMemo(
    () => movements.filter(m => m.movementType === 'IN').reduce((sum, m) => sum + Number(m.quantity || 0), 0),
    [movements],
  )
  const totalOut = useMemo(
    () => movements.filter(m => m.movementType === 'OUT').reduce((sum, m) => sum + Number(m.quantity || 0), 0),
    [movements],
  )
  const totalSpend = useMemo(
    () => orders.reduce((sum, o) => sum + Number(o.totalAmount || 0), 0),
    [orders],
  )

  const exportMovements = () =>
    downloadCSV('SupplyIQ-stock-movements.csv', [
      [t('المنتج'), t('النوع'), t('الكمية'), t('التاريخ'), t('ملاحظات')],
      ...movements.map(m => [
        m.productName,
        statusLabel(m.movementType),
        m.quantity,
        dateShort(m.movementDate),
        m.reason || '',
      ]),
    ])

  const exportOrders = () =>
    downloadCSV('SupplyIQ-purchase-orders.csv', [
      [t('رقم الأمر'), t('المنتج'), t('المورد'), t('الكمية'), t('المستلم'), t('الإجمالي'), t('الحالة')],
      ...orders.map(o => [
        `PO-${o.purchaseOrderId}`,
        orderProductsLabel(o),
        o.supplierName,
        o.totalOrderedQuantity,
        o.totalReceivedQuantity,
        o.totalAmount,
        statusLabel(o.status),
      ]),
    ])

  const isLoading = loading || purchasingLoading

  return (
    <>
      <PageHeader
        title={t('التقارير')}
        description={t('تحليل حركات المخزون والمشتريات خلال فترة زمنية تختارها.')}
      />

      {error && (
        <div className="mb-5 rounded-xl bg-rose-50 p-4 text-sm font-semibold text-rose-700">
          {error}
        </div>
      )}

      <div className="card-shadow mb-5 rounded-2xl border border-slate-100 bg-white p-4">
        <div className="grid gap-3 sm:grid-cols-4">
          <label className="text-xs font-bold text-slate-500">
            {t('من تاريخ')}
            <input type="date" className="field mt-2" value={from} onChange={e => setFrom(e.target.value)} />
          </label>
          <label className="text-xs font-bold text-slate-500">
            {t('إلى تاريخ')}
            <input type="date" className="field mt-2" value={to} onChange={e => setTo(e.target.value)} />
          </label>
          <label className="text-xs font-bold text-slate-500">
            {t('نوع الحركة')}
            <select className="field mt-2" value={type} onChange={e => setType(e.target.value)}>
              <option value="all">{t('كل الحركات')}</option>
              <option value="IN">{t('إضافة')}</option>
              <option value="OUT">{t('صرف')}</option>
              <option value="TRANSFER">{t('تحويل')}</option>
            </select>
          </label>
          <div className="flex items-end">
            <button
              className="btn-secondary flex w-full items-center justify-center gap-2"
              onClick={() => {
                setFrom(defaultFrom)
                setTo(defaultTo)
                setType('all')
              }}
            >
              {t('إعادة ضبط الفلاتر')}
            </button>
          </div>
        </div>
      </div>

      {isLoading ? (
        <div className="card-shadow rounded-2xl border border-slate-100 bg-white p-12 text-center text-sm text-slate-400">
          {t('جارٍ تحميل التقارير...')}
        </div>
      ) : (
        <>
          <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
            <StatCard title={t('إجمالي الوارد')} value={number(totalIn)} subtitle={t('وحدة دخلت المخازن')} icon={TrendingUp} tone="teal" />
            <StatCard title={t('إجمالي المنصرف')} value={number(totalOut)} subtitle={t('وحدة خرجت من المخازن')} icon={FileText} tone="rose" />
            <StatCard title={t('أوامر الشراء')} value={number(orders.length)} subtitle={t('خلال الفترة المحددة')} icon={ShoppingCart} tone="blue" />
            <StatCard title={t('قيمة أوامر الشراء')} value={currency(totalSpend)} subtitle={t('قيمة الكميات المطلوبة')} icon={FileText} tone="amber" />
          </div>

          <div className="mt-5 grid gap-5 xl:grid-cols-2">
            <div className="card-shadow overflow-hidden rounded-2xl border border-slate-100 bg-white">
              <div className="flex items-center justify-between border-b p-5">
                <div>
                  <h3 className="font-extrabold">{t('تقرير حركات المخزون')}</h3>
                  <p className="mt-1 text-xs text-slate-400">
                    {t('{{p1}} حركة ضمن الفترة', { p1: number(movements.length) })}
                  </p>
                </div>
                <button onClick={exportMovements} className="btn-secondary flex items-center gap-2 text-xs">
                  <Download size={15} /> CSV
                </button>
              </div>
              <div className="max-h-[430px] overflow-auto">
                <table className="w-full text-right">
                  <thead className="table-head">
                    <tr>
                      <th className="px-4 py-3">{t('المنتج')}</th>
                      <th className="px-4 py-3">{t('الحركة')}</th>
                      <th className="px-4 py-3">{t('الكمية')}</th>
                      <th className="px-4 py-3">{t('التاريخ')}</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-slate-50">
                    {movements.map(m => (
                      <tr key={m.movementId} className="text-xs">
                        <td className="px-4 py-3 font-bold">{m.productName}</td>
                        <td className="px-4 py-3">
                          {{ IN: t('وارد'), OUT: t('منصرف'), TRANSFER: t('تحويل') }[m.movementType] || m.movementType}
                        </td>
                        <td className="px-4 py-3 font-bold">{number(m.quantity)}</td>
                        <td className="px-4 py-3 text-slate-500">{dateShort(m.movementDate)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
                {!movements.length && (
                  <p className="p-8 text-center text-sm text-slate-400">{t('لا توجد حركات في الفترة')}</p>
                )}
              </div>
            </div>

            <div className="card-shadow overflow-hidden rounded-2xl border border-slate-100 bg-white">
              <div className="flex items-center justify-between border-b p-5">
                <div>
                  <h3 className="font-extrabold">{t('تقرير المشتريات')}</h3>
                  <p className="mt-1 text-xs text-slate-400">
                    {t('{{p1}} أمر شراء ضمن الفترة', { p1: number(orders.length) })}
                  </p>
                </div>
                <button onClick={exportOrders} className="btn-secondary flex items-center gap-2 text-xs">
                  <Download size={15} /> CSV
                </button>
              </div>
              <div className="max-h-[430px] overflow-auto">
                <table className="w-full text-right">
                  <thead className="table-head">
                    <tr>
                      <th className="px-4 py-3">{t('المنتج')}</th>
                      <th className="px-4 py-3">{t('المورد')}</th>
                      <th className="px-4 py-3">{t('الكمية')}</th>
                      <th className="px-4 py-3">{t('القيمة')}</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-slate-50">
                    {orders.map(o => (
                      <tr key={o.purchaseOrderId} className="text-xs">
                        <td className="px-4 py-3 font-bold">{orderProductsLabel(o)}</td>
                        <td className="px-4 py-3">{o.supplierName}</td>
                        <td className="px-4 py-3">{number(o.totalOrderedQuantity)}</td>
                        <td className="px-4 py-3 font-bold">{currency(o.totalAmount)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
                {!orders.length && (
                  <p className="p-8 text-center text-sm text-slate-400">{t('لا توجد أوامر شراء في الفترة')}</p>
                )}
              </div>
            </div>
          </div>
        </>
      )}
    </>
  )
}
