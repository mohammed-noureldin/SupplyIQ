import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
} from "react";
import seed from "../data/purchasing.json";
import { useApp } from "./AppContext";

const KEY = "supplyiq_purchasing_v1";
const clone = (v) => JSON.parse(JSON.stringify(v));
const ok = () => ({ ok: true });
const fail = (message, status = 400) => ({ ok: false, message, status });
const nextId = (rows, key) => rows.reduce((m, r) => Math.max(m, r[key]), 0) + 1;

const PurchasingContext = createContext(null);

export function PurchasingProvider({ children }) {
  const { tenantId, tenantData: app, user } = useApp();

  const [db, setDb] = useState(() => {
    try {
      const saved = JSON.parse(localStorage.getItem(KEY));
      return saved?.version === seed.version ? saved : clone(seed);
    } catch {
      return clone(seed);
    }
  });
  useEffect(() => {
    localStorage.setItem(KEY, JSON.stringify(db));
  }, [db]);

  const mutate = useCallback(
    (fn) =>
      setDb((cur) => {
        const next = clone(cur);
        fn(next);
        return next;
      }),
    [],
  );

  // بيانات الشركة الحالية فقط (زي Global Query Filter في الباك)
  const data = useMemo(
    () =>
      Object.fromEntries(
        Object.entries(db).map(([k, rows]) => [
          k,
          Array.isArray(rows)
            ? rows.filter((r) => r.companyId === tenantId)
            : rows,
        ]),
      ),
    [db, tenantId],
  );

  /* ---------------- الموردين ---------------- */

  const addSupplier = ({ name, phone, email }) => {
    const n = name?.trim();
    if (!n) return fail("اسم المورد مطلوب");
    if (data.suppliers.some((s) => s.name.toLowerCase() === n.toLowerCase()))
      return fail("اسم المورد مستخدم بالفعل في الشركة", 409);
    mutate((d) =>
      d.suppliers.push({
        supplierId: nextId(d.suppliers, "supplierId"),
        companyId: tenantId,
        name: n,
        phone: phone?.trim() || null,
        email: email?.trim() || null,
        isActive: true,
      }),
    );
    return ok();
  };

  const updateSupplier = (supplierId, { name, phone, email }) => {
    const n = name?.trim();
    if (!data.suppliers.some((s) => s.supplierId === supplierId))
      return fail("المورد غير موجود", 404);
    if (!n) return fail("اسم المورد مطلوب");
    if (
      data.suppliers.some(
        (s) =>
          s.supplierId !== supplierId &&
          s.name.toLowerCase() === n.toLowerCase(),
      )
    )
      return fail("اسم المورد مستخدم بالفعل في الشركة", 409);
    mutate((d) => {
      const s = d.suppliers.find(
        (x) => x.supplierId === supplierId && x.companyId === tenantId,
      );
      Object.assign(s, {
        name: n,
        phone: phone?.trim() || null,
        email: email?.trim() || null,
      });
    });
    return ok();
  };

  // Soft delete
  const setSupplierActive = (supplierId, isActive) => {
    if (!data.suppliers.some((s) => s.supplierId === supplierId))
      return fail("المورد غير موجود", 404);
    mutate((d) => {
      d.suppliers.find(
        (x) => x.supplierId === supplierId && x.companyId === tenantId,
      ).isActive = isActive;
    });
    return ok();
  };

  const saveSupplierProduct = ({
    supplierId,
    productId,
    unitCost,
    leadTimeDays,
  }) => {
    const sid = Number(supplierId),
      pid = Number(productId),
      cost = Number(unitCost),
      lead = Number(leadTimeDays);
    if (!data.suppliers.some((s) => s.supplierId === sid))
      return fail("المورد غير موجود", 404);
    if (!app.products.some((p) => p.id === pid))
      return fail("المنتج غير موجود", 404);
    if (!(cost > 0)) return fail("سعر المورد يجب أن يكون أكبر من صفر");
    if (!Number.isInteger(lead) || lead < 0)
      return fail("مدة التوريد يجب أن تكون رقماً صحيحاً صفر أو أكثر");
    mutate((d) => {
      const row = d.supplierProducts.find(
        (x) => x.supplierId === sid && x.productId === pid,
      );
      if (row) {
        row.unitCost = cost;
        row.leadTimeDays = lead;
      } else
        d.supplierProducts.push({
          supplierProductId: nextId(d.supplierProducts, "supplierProductId"),
          companyId: tenantId,
          supplierId: sid,
          productId: pid,
          unitCost: cost,
          leadTimeDays: lead,
        });
    });
    return ok();
  };

  const removeSupplierProduct = (supplierProductId) => {
    mutate((d) => {
      d.supplierProducts = d.supplierProducts.filter(
        (x) =>
          !(
            x.supplierProductId === supplierProductId &&
            x.companyId === tenantId
          ),
      );
    });
    return ok();
  };

  // الالتزام والتالف بيتحسبوا من أوامر الشراء (مش أعمدة في Suppliers)
  const supplierStats = (supplierId) => {
    const orders = data.purchaseOrders.filter(
      (o) => o.supplierId === supplierId,
    );
    const done = orders.filter(
      (o) => o.status === "FullyReceived" && o.actualDeliveryDate,
    );
    const onTime = done.length
      ? Math.round(
          (done.filter((o) => o.actualDeliveryDate <= o.expectedDeliveryDate)
            .length /
            done.length) *
            100,
        )
      : null;
    const items = data.purchaseOrderItems.filter((i) =>
      orders.some((o) => o.purchaseOrderId === i.purchaseOrderId),
    );
    const received = items.reduce((a, i) => a + i.receivedQty, 0);
    const damaged = items.reduce((a, i) => a + i.damagedQty, 0);
    const defect = received
      ? Math.round((damaged / received) * 1000) / 10
      : null;
    return { orders: orders.length, onTime, defect };
  };

  /* ---------------- طلبات الشراء ---------------- */

  const canCreateRequest = ["Manager", "PurchasingOfficer"].includes(
    user?.role,
  );
  const requestOf = (id) =>
    data.purchaseRequests.find((r) => r.purchaseRequestId === id);

  const createPurchaseRequest = ({ supplierId, notes, items, submit }) => {
    if (!canCreateRequest)
      return fail("إنشاء طلب الشراء متاح للمدير ومسؤول المشتريات فقط", 403);
    const sid = Number(supplierId);
    if (!data.suppliers.some((s) => s.supplierId === sid && s.isActive))
      return fail("المورد غير موجود", 404);
    if (!items?.length) return fail("أضف صنفاً واحداً على الأقل");
    const clean = items.map((i) => ({
      productId: Number(i.productId),
      quantity: Number(i.quantity),
    }));
    if (new Set(clean.map((i) => i.productId)).size !== clean.length)
      return fail("لا يمكن تكرار نفس المنتج في الطلب");
    for (const i of clean) {
      if (!app.products.some((p) => p.id === i.productId))
        return fail("المنتج غير موجود", 404);
      if (!Number.isInteger(i.quantity) || i.quantity <= 0)
        return fail("الكمية يجب أن تكون رقماً صحيحاً أكبر من صفر");
      if (
        !data.supplierProducts.some(
          (x) => x.supplierId === sid && x.productId === i.productId,
        )
      )
        return fail("أحد المنتجات غير مسجّل في أسعار هذا المورد");
    }
    mutate((d) => {
      const id = nextId(d.purchaseRequests, "purchaseRequestId");
      d.purchaseRequests.push({
        purchaseRequestId: id,
        companyId: tenantId,
        supplierId: sid,
        recommendationId: null,
        status: submit ? "PendingApproval" : "Draft",
        notes: notes?.trim() || null,
        rejectionReason: null,
        createdByUserId: user.id,
        decidedByUserId: null,
        createdAt: new Date().toISOString(),
        decidedAt: null,
      });
      clean.forEach((i) =>
        d.purchaseRequestItems.push({
          purchaseRequestItemId: nextId(
            d.purchaseRequestItems,
            "purchaseRequestItemId",
          ),
          companyId: tenantId,
          purchaseRequestId: id,
          ...i,
        }),
      );
    });
    return ok();
  };

  const submitRequest = (id) => {
    if (!canCreateRequest) return fail("غير مسموح", 403);
    const r = requestOf(id);
    if (!r) return fail("الطلب غير موجود", 404);
    if (r.status !== "Draft") return fail("الإرسال متاح للمسودات فقط");
    mutate((d) => {
      d.purchaseRequests.find(
        (x) => x.purchaseRequestId === id && x.companyId === tenantId,
      ).status = "PendingApproval";
    });
    return ok();
  };

  const rejectRequest = (id, reason) => {
    if (user?.role !== "Manager") return fail("الرفض متاح للمدير فقط", 403);
    const r = requestOf(id);
    if (!r) return fail("الطلب غير موجود", 404);
    if (r.status !== "PendingApproval")
      return fail("الطلب ليس بانتظار الموافقة");
    const text = reason?.trim();
    if (!text) return fail("سبب الرفض مطلوب");
    if (text.length > 300) return fail("سبب الرفض لا يزيد عن 300 حرف");
    mutate((d) => {
      const x = d.purchaseRequests.find(
        (q) => q.purchaseRequestId === id && q.companyId === tenantId,
      );
      Object.assign(x, {
        status: "Rejected",
        rejectionReason: text,
        decidedByUserId: user.id,
        decidedAt: new Date().toISOString(),
      });
    });
    return ok();
  };

  // الموافقة بتعمل PurchaseOrder + أصنافه في نفس العملية
  const approveRequest = (id, warehouseId) => {
    if (user?.role !== "Manager") return fail("الموافقة متاحة للمدير فقط", 403);
    const r = requestOf(id);
    if (!r) return fail("الطلب غير موجود", 404);
    if (r.status !== "PendingApproval")
      return fail("الطلب ليس بانتظار الموافقة");
    if (data.purchaseOrders.some((o) => o.purchaseRequestId === id))
      return fail("تم إنشاء أمر شراء لهذا الطلب بالفعل", 409);
    const wid = Number(warehouseId);
    if (!app.warehouses.some((w) => w.id === wid))
      return fail("مخزن الاستلام غير موجود", 404);
    const lines = data.purchaseRequestItems
      .filter((i) => i.purchaseRequestId === id)
      .map((i) => ({
        item: i,
        price: data.supplierProducts.find(
          (x) => x.supplierId === r.supplierId && x.productId === i.productId,
        ),
      }));
    if (!lines.length) return fail("الطلب لا يحتوي على أصناف");
    if (lines.some((l) => !l.price))
      return fail("سعر المورد غير مسجّل لأحد الأصناف، حدّث أسعار المورد أولاً");
    const lead = Math.max(...lines.map((l) => l.price.leadTimeDays));
    const day = (dt) => dt.toISOString().slice(0, 10);
    const today = new Date();
    const expected = new Date(today);
    expected.setDate(expected.getDate() + lead);
    mutate((d) => {
      const q = d.purchaseRequests.find(
        (x) => x.purchaseRequestId === id && x.companyId === tenantId,
      );
      Object.assign(q, {
        status: "Approved",
        decidedByUserId: user.id,
        decidedAt: new Date().toISOString(),
      });
      const poId = nextId(d.purchaseOrders, "purchaseOrderId");
      d.purchaseOrders.push({
        purchaseOrderId: poId,
        companyId: tenantId,
        purchaseRequestId: id,
        supplierId: r.supplierId,
        warehouseId: wid,
        orderDate: day(today),
        expectedDeliveryDate: day(expected),
        actualDeliveryDate: null,
        status: "Sent",
        createdByUserId: user.id,
      });
      lines.forEach(({ item, price }) =>
        d.purchaseOrderItems.push({
          purchaseOrderItemId: nextId(
            d.purchaseOrderItems,
            "purchaseOrderItemId",
          ),
          companyId: tenantId,
          purchaseOrderId: poId,
          productId: item.productId,
          orderedQty: item.quantity,
          receivedQty: 0,
          damagedQty: 0,
          unitCost: price.unitCost,
        }),
      );
    });
    return ok();
  };

  const value = {
    data,
    mutate,
    canCreateRequest,
    addSupplier,
    updateSupplier,
    setSupplierActive,
    saveSupplierProduct,
    removeSupplierProduct,
    supplierStats,
    createPurchaseRequest,
    submitRequest,
    rejectRequest,
    approveRequest,
  };
  return (
    <PurchasingContext.Provider value={value}>
      {children}
    </PurchasingContext.Provider>
  );
}

export const usePurchasing = () => useContext(PurchasingContext);
