export const currency = (value) => new Intl.NumberFormat('ar-EG', { style: 'currency', currency: 'EGP', maximumFractionDigits: 0 }).format(Number(value || 0))
export const number = (value) => new Intl.NumberFormat('ar-EG').format(Number(value || 0))
export const dateTime = (value) => value ? new Intl.DateTimeFormat('ar-EG', { dateStyle: 'medium' }).format(new Date(value)) : '—'
export const dateShort = (value) => value ? new Date(value).toLocaleDateString('ar-EG') : '—'
export const uid = () => Date.now() + Math.floor(Math.random() * 1000)
export const sum = (arr, key) => arr.reduce((total, item) => total + Number(item[key] || 0), 0)
export const roleLabel = (role) => ({ Manager: 'مدير النظام', PurchasingOfficer: 'مسؤول المشتريات', WarehouseKeeper: 'أمين المخزن' }[role] || role)
export const statusLabel = (status) => ({ Draft:'مسودة', PendingApproval:'بانتظار الموافقة', Approved:'مقبول', Rejected:'مرفوض', Sent:'مرسل للمورد', PartiallyReceived:'مستلم جزئياً', FullyReceived:'مستلم بالكامل', Cancelled:'ملغي', Open:'مفتوحة', Dismissed:'مرفوضة', IN:'إضافة للمخزون', OUT:'صرف من المخزون', TRANSFER:'تحويل بين المخازن' }[status] || status)
export const statusClass = (status) => ({ Draft:'bg-slate-100 text-slate-600', PendingApproval:'bg-amber-50 text-amber-700', Approved:'bg-emerald-50 text-emerald-700', Rejected:'bg-rose-50 text-rose-700', Sent:'bg-blue-50 text-blue-700', PartiallyReceived:'bg-violet-50 text-violet-700', FullyReceived:'bg-emerald-50 text-emerald-700', Cancelled:'bg-slate-100 text-slate-500', Open:'bg-amber-50 text-amber-700', Dismissed:'bg-slate-100 text-slate-500' }[status] || 'bg-slate-100 text-slate-600')
export const getProductName = (db, id) => db.products.find(x => x.id === Number(id))?.name || 'منتج محذوف'
export const getSupplierName = (db, id) => db.suppliers.find(x => x.id === Number(id))?.name || 'غير محدد'
export const getWarehouseName = (db, id) => db.warehouses.find(x => x.id === Number(id))?.name || 'غير محدد'
export const getCategoryName = (db, id) => db.categories.find(x => x.id === Number(id))?.name || 'بدون تصنيف'
export const totalProductStock = (db, productId, tenantId) => db.inventoryBalances.filter(x => x.productId === productId && x.tenantId === tenantId).reduce((a,b)=>a+b.quantity,0)
export const downloadCSV = (filename, rows) => { const csv='\uFEFF'+rows.map(row=>row.map(v=>`"${String(v ?? '').replaceAll('"','""')}"`).join(',')).join('\n'); const blob=new Blob([csv],{type:'text/csv;charset=utf-8;'}); const url=URL.createObjectURL(blob); const a=document.createElement('a'); a.href=url; a.download=filename; a.click(); URL.revokeObjectURL(url) }
