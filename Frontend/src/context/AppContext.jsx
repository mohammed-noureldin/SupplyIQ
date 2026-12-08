import { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react'
import seed from '../data/db.json'
import { uid } from '../lib/utils'
import { api, getStoredUser, getToken, setStoredUser, setToken, setUnauthorizedHandler } from '../lib/api'

const AppContext = createContext(null)
const DB_KEY = 'supplyiq_demo_database_v1'
const clone = (value) => JSON.parse(JSON.stringify(value))

// بيانات Team 2 التجريبية (db.json) لسه شغالة على نفس الـtenant الوهمي،
// لحد ما Team 2 يوصلوا صفحاتهم بالـAPI. صفحات Team 1 مبقتش تستخدم الحتة دي.
const DEMO_TENANT_ID = seed.tenants?.[0]?.id ?? 1

// بنحول رد الـAPI (AuthResponseDto) لشكل المستخدم اللي الصفحات بتستخدمه.
function toSessionUser(auth) {
  return {
    id: auth.userId,
    companyId: auth.companyId,
    companyName: auth.companyName || '',
    fullName: auth.fullName,
    email: auth.email,
    role: auth.role,
    expiresAtUtc: auth.expiresAtUtc,
  }
}

export function AppProvider({ children }) {
  const [db, setDb] = useState(() => {
    try {
      const saved = localStorage.getItem(DB_KEY)
      return saved ? JSON.parse(saved) : clone(seed)
    } catch {
      return clone(seed)
    }
  })

  // المستخدم الحقيقي اللي جاي من /api/auth — التوكن محفوظ في lib/api.js
  const [user, setUser] = useState(() => getStoredUser())

  useEffect(() => {
    localStorage.setItem(DB_KEY, JSON.stringify(db))
  }, [db])

  const applySession = useCallback((auth) => {
    const sessionUser = toSessionUser(auth)
    setToken(auth.token)
    setStoredUser(sessionUser)
    setUser(sessionUser)
  }, [])

  const logout = useCallback(() => {
    setToken(null)
    setStoredUser(null)
    setUser(null)
  }, [])

  // لو فيه توكن محفوظ من زيارة سابقة، بنتأكد منه ونحدث بيانات المستخدم.
  useEffect(() => {
    let cancelled = false
    if (!getToken()) return () => { cancelled = true }

    api.get('/api/auth/me')
      .then((me) => {
        if (cancelled) return
        const merged = { ...(getStoredUser() || {}), ...me }
        setStoredUser(merged)
        setUser(merged)
      })
      .catch(() => {
        if (!cancelled) logout()
      })

    return () => { cancelled = true }
  }, [logout])

  // أي رد 401 من الـAPI معناها التوكن خلص أو اتلغى، فبنقفل الجلسة.
  useEffect(() => {
    setUnauthorizedHandler(() => logout())
    return () => setUnauthorizedHandler(null)
  }, [logout])

  const login = useCallback(async (email, password) => {
    try {
      const auth = await api.post('/api/auth/login', { email: email.trim(), password })
      applySession(auth)
      return { ok: true }
    } catch (error) {
      return { ok: false, message: error.message }
    }
  }, [applySession])

  const registerCompany = useCallback(async ({ companyName, companyEmail, fullName, email, password }) => {
    try {
      const auth = await api.post('/api/auth/register', {
        companyName: companyName.trim(),
        companyEmail: companyEmail.trim(),
        fullName: fullName.trim(),
        email: email.trim(),
        password,
      })
      applySession(auth)
      return { ok: true }
    } catch (error) {
      return { ok: false, message: error.message }
    }
  }, [applySession])

  // ===== من هنا لتحت: طبقة الديمو القديمة (db.json) — مستخدمة في صفحات Team 2 بس =====
  const tenantId = DEMO_TENANT_ID
  const mutate = useCallback((fn) => setDb(current => { const next = clone(current); fn(next); return next }), [])
  const add = (table, data) => { const item = { id: uid(), tenantId, ...data }; mutate(d => d[table].push(item)); return item }
  const update = (table, id, data) => mutate(d => { const i = d[table].findIndex(x => x.id === Number(id) && x.tenantId === tenantId); if (i >= 0) d[table][i] = { ...d[table][i], ...data } })
  const remove = (table, id) => mutate(d => { d[table] = d[table].filter(x => !(x.id === Number(id) && x.tenantId === tenantId)) })
  const addMovement = ({ productId, type, quantity, fromWarehouseId = null, toWarehouseId = null, note = '' }) => {
    const q = Number(quantity)
    if (!Number.isInteger(q) || q < 1) return { ok: false, message: 'أدخل كمية صحيحة' }
    if (type === 'IN' && !toWarehouseId) return { ok: false, message: 'اختر المخزن المستلم' }
    if (type === 'OUT' && !fromWarehouseId) return { ok: false, message: 'اختر المخزن الصارف' }
    if (type === 'TRANSFER' && (!fromWarehouseId || !toWarehouseId || Number(fromWarehouseId) === Number(toWarehouseId))) return { ok: false, message: 'اختر مخزنين مختلفين' }
    let result = { ok: true }
    mutate(d => {
      const getBalance = (pid, wid) => d.inventoryBalances.find(x => x.tenantId === tenantId && x.productId === Number(pid) && x.warehouseId === Number(wid))
      const ensure = (pid, wid) => { let b = getBalance(pid, wid); if (!b) { b = { id: uid(), tenantId, productId: Number(pid), warehouseId: Number(wid), quantity: 0 }; d.inventoryBalances.push(b) } return b }
      if (type === 'OUT' || type === 'TRANSFER') {
        const source = getBalance(productId, fromWarehouseId)
        if (!source || source.quantity < q) { result = { ok: false, message: 'الرصيد المتاح غير كافٍ' }; return }
        source.quantity -= q
      }
      if (type === 'IN') ensure(productId, toWarehouseId).quantity += q
      if (type === 'TRANSFER') ensure(productId, toWarehouseId).quantity += q
      d.stockMovements.unshift({ id: uid(), tenantId, productId: Number(productId), type, quantity: q, fromWarehouseId: fromWarehouseId ? Number(fromWarehouseId) : null, toWarehouseId: toWarehouseId ? Number(toWarehouseId) : null, purchaseOrderId: null, createdByUserId: user?.id || 1, createdAt: new Date().toISOString(), note })
    })
    return result
  }
  const createPurchaseRequest = (data) => add('purchaseRequests', { ...data, productId: Number(data.productId), supplierId: Number(data.supplierId), quantity: Number(data.quantity), status: data.status || 'PendingApproval', createdByUserId: user?.id || 1, decidedByUserId: null, createdAt: new Date().toISOString(), decidedAt: null, source: data.source || 'Manual' })
  const submitRequest = (id) => { const request = db.purchaseRequests.find(x => x.id === Number(id) && x.tenantId === tenantId); if (!request || request.status !== 'Draft') return { ok: false, message: 'المسودة غير متاحة' }; update('purchaseRequests', id, { status: 'PendingApproval' }); return { ok: true } }
  const decideRequest = (id, decision) => {
    if (user?.role !== 'Manager') return { ok: false, message: 'هذه العملية متاحة للمدير فقط' }
    const request = db.purchaseRequests.find(x => x.id === Number(id) && x.tenantId === tenantId)
    if (!request || request.status !== 'PendingApproval') return { ok: false, message: 'الطلب غير متاح للموافقة' }
    mutate(d => { const r = d.purchaseRequests.find(x => x.id === Number(id)); r.status = decision; r.decidedByUserId = user.id; r.decidedAt = new Date().toISOString(); if (decision === 'Approved' && !d.purchaseOrders.some(o => o.purchaseRequestId === r.id)) { const sp = d.supplierProducts.find(x => x.tenantId === tenantId && x.supplierId === r.supplierId && x.productId === r.productId); d.purchaseOrders.unshift({ id: uid(), tenantId, purchaseRequestId: r.id, supplierId: r.supplierId, productId: r.productId, quantity: r.quantity, receivedQuantity: 0, unitPrice: sp?.unitPrice ?? 0, status: 'Sent', createdAt: new Date().toISOString() }) } })
    return { ok: true }
  }
  const cancelOrder = (id) => { const order = db.purchaseOrders.find(x => x.id === Number(id) && x.tenantId === tenantId); if (!order || order.status === 'FullyReceived' || order.status === 'Cancelled') return { ok: false, message: 'لا يمكن إلغاء هذا الأمر' }; update('purchaseOrders', id, { status: 'Cancelled' }); return { ok: true } }
  const receiveOrder = (id, quantity, note = 'استلام أمر شراء') => {
    const q = Number(quantity); const order = db.purchaseOrders.find(x => x.id === Number(id) && x.tenantId === tenantId)
    if (!order) return { ok: false, message: 'أمر الشراء غير موجود' }
    if (order.status === 'Cancelled' || order.status === 'FullyReceived') return { ok: false, message: 'حالة أمر الشراء لا تسمح بالاستلام' }
    if (!Number.isInteger(q) || q <= 0) return { ok: false, message: 'أدخل كمية صحيحة' }
    const remaining = order.quantity - order.receivedQuantity
    if (q > remaining) return { ok: false, message: `الكمية المتبقية ${remaining} فقط` }
    if (!db.warehouses.some(w => w.tenantId === tenantId)) return { ok: false, message: 'أضف مخزناً قبل تسجيل الاستلام' }
    mutate(d => { const o = d.purchaseOrders.find(x => x.id === Number(id)); o.receivedQuantity += q; o.status = o.receivedQuantity === o.quantity ? 'FullyReceived' : 'PartiallyReceived'; const receivingWarehouseId = d.warehouses.find(w => w.tenantId === tenantId).id; let b = d.inventoryBalances.find(x => x.tenantId === tenantId && x.productId === o.productId && x.warehouseId === receivingWarehouseId); if (!b) { b = { id: uid(), tenantId, productId: o.productId, warehouseId: receivingWarehouseId, quantity: 0 }; d.inventoryBalances.push(b) } b.quantity += q; d.stockMovements.unshift({ id: uid(), tenantId, productId: o.productId, type: 'IN', quantity: q, fromWarehouseId: null, toWarehouseId: receivingWarehouseId, purchaseOrderId: o.id, createdByUserId: user?.id || 1, createdAt: new Date().toISOString(), note }) })
    return { ok: true }
  }
  const approveRecommendation = (id) => {
    if (user?.role !== 'Manager') return { ok: false, message: 'اعتماد التوصيات متاح للمدير فقط' }
    const rec = db.recommendations.find(x => x.id === Number(id) && x.tenantId === tenantId && x.status === 'Open')
    if (!rec) return { ok: false, message: 'التوصية غير متاحة' }
    mutate(d => { const r = d.recommendations.find(x => x.id === Number(id)); r.status = 'Approved'; d.purchaseRequests.unshift({ id: uid(), tenantId, productId: r.productId, supplierId: r.suggestedSupplierId || d.suppliers[0]?.id, quantity: r.suggestedQuantity, status: 'Approved', createdByUserId: user.id, decidedByUserId: user.id, createdAt: new Date().toISOString(), decidedAt: new Date().toISOString(), source: 'Recommendation' }); const request = d.purchaseRequests[0]; const sp = d.supplierProducts.find(x => x.tenantId === tenantId && x.supplierId === request.supplierId && x.productId === request.productId); d.purchaseOrders.unshift({ id: uid(), tenantId, purchaseRequestId: request.id, supplierId: request.supplierId, productId: request.productId, quantity: request.quantity, receivedQuantity: 0, unitPrice: sp?.unitPrice ?? 0, status: 'Sent', createdAt: new Date().toISOString() }) })
    return { ok: true }
  }
  const dismissRecommendation = (id) => update('recommendations', id, { status: 'Dismissed' })
  const resetDemoData = () => setDb(clone(seed))

  const tenantData = useMemo(() => Object.fromEntries(Object.entries(db).map(([key, value]) => [key, Array.isArray(value) ? value.filter(x => x.tenantId === tenantId || key === 'tenants' && x.id === tenantId) : value])), [db, tenantId])

  const value = {
    // ===== الحقيقة: مستخدم مسجل وتوكن =====
    user,
    companyId: user?.companyId ?? null,
    login,
    logout,
    registerCompany,
    // ===== طبقة الديمو (Team 2) =====
    db,
    tenantData,
    tenantId,
    mutate,
    add,
    update,
    remove,
    addMovement,
    createPurchaseRequest,
    submitRequest,
    decideRequest,
    cancelOrder,
    receiveOrder,
    approveRecommendation,
    dismissRecommendation,
    resetDemoData,
  }

  return <AppContext.Provider value={value}>{children}</AppContext.Provider>
}

export const useApp = () => useContext(AppContext)
