import { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react'
import seed from '../data/purchasing.json'
import { useApp } from './AppContext'

const KEY = 'supplyiq_purchasing_v1'
const clone = (v) => JSON.parse(JSON.stringify(v))
const ok = () => ({ ok: true })
const fail = (message, status = 400) => ({ ok: false, message, status })
const nextId = (rows, key) => rows.reduce((m, r) => Math.max(m, r[key]), 0) + 1

const PurchasingContext = createContext(null)

export function PurchasingProvider({ children }) {
  const { tenantId, tenantData: app } = useApp()

  const [db, setDb] = useState(() => {
    try {
      const saved = JSON.parse(localStorage.getItem(KEY))
      return saved?.version === seed.version ? saved : clone(seed)
    } catch { return clone(seed) }
  })
  useEffect(() => { localStorage.setItem(KEY, JSON.stringify(db)) }, [db])

  const mutate = useCallback((fn) => setDb((cur) => { const next = clone(cur); fn(next); return next }), [])

  // بيانات الشركة الحالية فقط (زي Global Query Filter في الباك)
  const data = useMemo(() => Object.fromEntries(
    Object.entries(db).map(([k, rows]) => [k, Array.isArray(rows) ? rows.filter((r) => r.companyId === tenantId) : rows])
  ), [db, tenantId])

  const addSupplier = ({ name, phone, email }) => {
    const n = name?.trim()
    if (!n) return fail('اسم المورد مطلوب')
    if (data.suppliers.some((s) => s.name.toLowerCase() === n.toLowerCase())) return fail('اسم المورد مستخدم بالفعل في الشركة', 409)
    mutate((d) => d.suppliers.push({
      supplierId: nextId(d.suppliers, 'supplierId'), companyId: tenantId, name: n,
      phone: phone?.trim() || null, email: email?.trim() || null, isActive: true,
    }))
    return ok()
  }

  const updateSupplier = (supplierId, { name, phone, email }) => {
    const n = name?.trim()
    if (!data.suppliers.some((s) => s.supplierId === supplierId)) return fail('المورد غير موجود', 404)
    if (!n) return fail('اسم المورد مطلوب')
    if (data.suppliers.some((s) => s.supplierId !== supplierId && s.name.toLowerCase() === n.toLowerCase())) return fail('اسم المورد مستخدم بالفعل في الشركة', 409)
    mutate((d) => {
      const s = d.suppliers.find((x) => x.supplierId === supplierId && x.companyId === tenantId)
      Object.assign(s, { name: n, phone: phone?.trim() || null, email: email?.trim() || null })
    })
    return ok()
  }

  // Soft delete
  const setSupplierActive = (supplierId, isActive) => {
    if (!data.suppliers.some((s) => s.supplierId === supplierId)) return fail('المورد غير موجود', 404)
    mutate((d) => { d.suppliers.find((x) => x.supplierId === supplierId && x.companyId === tenantId).isActive = isActive })
    return ok()
  }

  const saveSupplierProduct = ({ supplierId, productId, unitCost, leadTimeDays }) => {
    const sid = Number(supplierId), pid = Number(productId), cost = Number(unitCost), lead = Number(leadTimeDays)
    if (!data.suppliers.some((s) => s.supplierId === sid)) return fail('المورد غير موجود', 404)
    if (!app.products.some((p) => p.id === pid)) return fail('المنتج غير موجود', 404)
    if (!(cost > 0)) return fail('سعر المورد يجب أن يكون أكبر من صفر')
    if (!Number.isInteger(lead) || lead < 0) return fail('مدة التوريد يجب أن تكون رقماً صحيحاً صفر أو أكثر')
    mutate((d) => {
      const row = d.supplierProducts.find((x) => x.supplierId === sid && x.productId === pid)
      if (row) { row.unitCost = cost; row.leadTimeDays = lead }
      else d.supplierProducts.push({ supplierProductId: nextId(d.supplierProducts, 'supplierProductId'), companyId: tenantId, supplierId: sid, productId: pid, unitCost: cost, leadTimeDays: lead })
    })
    return ok()
  }

  const removeSupplierProduct = (supplierProductId) => {
    mutate((d) => { d.supplierProducts = d.supplierProducts.filter((x) => !(x.supplierProductId === supplierProductId && x.companyId === tenantId)) })
    return ok()
  }

  // الالتزام والتالف بيتحسبوا من أوامر الشراء (مش أعمدة في Suppliers)
  const supplierStats = (supplierId) => {
    const orders = data.purchaseOrders.filter((o) => o.supplierId === supplierId)
    const done = orders.filter((o) => o.status === 'FullyReceived' && o.actualDeliveryDate)
    const onTime = done.length ? Math.round((done.filter((o) => o.actualDeliveryDate <= o.expectedDeliveryDate).length / done.length) * 100) : null
    const items = data.purchaseOrderItems.filter((i) => orders.some((o) => o.purchaseOrderId === i.purchaseOrderId))
    const received = items.reduce((a, i) => a + i.receivedQty, 0)
    const damaged = items.reduce((a, i) => a + i.damagedQty, 0)
    const defect = received ? Math.round((damaged / received) * 1000) / 10 : null
    return { orders: orders.length, onTime, defect }
  }

  const value = { data, mutate, addSupplier, updateSupplier, setSupplierActive, saveSupplierProduct, removeSupplierProduct, supplierStats }
  return <PurchasingContext.Provider value={value}>{children}</PurchasingContext.Provider>
}

export const usePurchasing = () => useContext(PurchasingContext)