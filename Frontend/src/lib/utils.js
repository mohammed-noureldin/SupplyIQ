import { locale, translate } from '../i18n/language'

export const currency = (value) => new Intl.NumberFormat(locale(), { style: 'currency', currency: 'EGP', maximumFractionDigits: 0 }).format(Number(value || 0))
export const number = (value) => new Intl.NumberFormat(locale()).format(Number(value || 0))
// الباك إند بيرجع تواريخ من غير لاحقة المنطقة الزمنية (2026-11-05T09:00:00)،
// والمتصفح كان بيتعامل معاها كوقت محلي. بنضيف Z عشان تتحسب UTC زي ما هي متخزنة.
const toDate = (value) => {
  if (typeof value === 'string' && value.includes('T')) {
    // .NET بيبعت لحد 7 أرقام في أجزاء الثانية، وبعض المتصفحات بترفض أكتر من 3
    const trimmed = value.replace(/(\.\d{3})\d+/, '$1')
    const hasOffset = /(Z|[+-]\d{2}:?\d{2})$/.test(trimmed)
    return new Date(hasOffset ? trimmed : trimmed + 'Z')
  }
  return new Date(value)
}
export const dateTime = (value) => value ? new Intl.DateTimeFormat(locale(), { dateStyle: 'medium', timeStyle: 'short' }).format(toDate(value)) : '—'
export const dateShort = (value) => value ? toDate(value).toLocaleDateString(locale()) : '—'
export const uid = () => Date.now() + Math.floor(Math.random() * 1000)
export const sum = (arr, key) => arr.reduce((total, item) => total + Number(item[key] || 0), 0)
export const roleLabel = (role) => translate({ Manager: 'مدير النظام', PurchasingOfficer: 'مسؤول المشتريات', WarehouseKeeper: 'أمين المخزن' }[role] || role)
export const statusLabel = (status) => translate({ Draft:'مسودة', PendingApproval:'بانتظار الموافقة', Approved:'مقبول', Rejected:'مرفوض', Sent:'مرسل للمورد', PartiallyReceived:'مستلم جزئياً', FullyReceived:'مستلم بالكامل', Cancelled:'ملغي', Open:'مفتوحة', Dismissed:'مرفوضة', IN:'إضافة للمخزون', OUT:'صرف من المخزون', TRANSFER:'تحويل بين المخازن' }[status] || status)
export const statusClass = (status) => ({ Draft:'bg-slate-100 text-slate-600', PendingApproval:'bg-amber-50 text-amber-700', Approved:'bg-emerald-50 text-emerald-700', Rejected:'bg-rose-50 text-rose-700', Sent:'bg-blue-50 text-blue-700', PartiallyReceived:'bg-violet-50 text-violet-700', FullyReceived:'bg-emerald-50 text-emerald-700', Cancelled:'bg-slate-100 text-slate-500', Open:'bg-amber-50 text-amber-700', Dismissed:'bg-slate-100 text-slate-500' }[status] || 'bg-slate-100 text-slate-600')
export const getProductName = (db, id) => db.products.find(x => x.id === Number(id))?.name || translate('منتج محذوف')
export const getSupplierName = (db, id) => db.suppliers.find(x => x.id === Number(id))?.name || translate('غير محدد')
export const getWarehouseName = (db, id) => db.warehouses.find(x => x.id === Number(id))?.name || translate('غير محدد')
export const getCategoryName = (db, id) => db.categories.find(x => x.id === Number(id))?.name || translate('بدون تصنيف')
export const totalProductStock = (db, productId, tenantId) => db.inventoryBalances.filter(x => x.productId === productId && x.tenantId === tenantId).reduce((a,b)=>a+b.quantity,0)
export const downloadCSV = (filename, rows) => { const csv='\uFEFF'+rows.map(row=>row.map(v=>`"${String(v ?? '').replaceAll('"','""')}"`).join(',')).join('\n'); const blob=new Blob([csv],{type:'text/csv;charset=utf-8;'}); const url=URL.createObjectURL(blob); const a=document.createElement('a'); a.href=url; a.download=filename; a.click(); URL.revokeObjectURL(url) }
