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
import { uid } from "../lib/utils";

const KEY = "supplyiq_purchasing_v1";
const clone = (v) => JSON.parse(JSON.stringify(v));
const ok = () => ({ ok: true });
const fail = (message, status = 400) => ({ ok: false, message, status });
const nextId = (rows, key) => rows.reduce((m, r) => Math.max(m, r[key]), 0) + 1;

const PurchasingContext = createContext(null);

export function PurchasingProvider({ children }) {
  const { tenantId, tenantData: app, user, mutate: mutateApp } = useApp();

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

  /* ---------------- أوامر الشراء والاستلام ---------------- */

  const canReceive = ["Manager", "WarehouseKeeper"].includes(user?.role);
  const canCancelOrder = ["Manager", "PurchasingOfficer"].includes(user?.role);

  const cancelOrder = (id) => {
    if (!canCancelOrder)
      return fail("إلغاء أمر الشراء متاح للمدير ومسؤول المشتريات فقط", 403);
    const po = data.purchaseOrders.find((o) => o.purchaseOrderId === id);
    if (!po) return fail("أمر الشراء غير موجود", 404);
    if (po.status === "FullyReceived" || po.status === "Cancelled")
      return fail("لا يمكن إلغاء هذا الأمر");
    mutate((d) => {
      d.purchaseOrders.find(
        (o) => o.purchaseOrderId === id && o.companyId === tenantId,
      ).status = "Cancelled";
    });
    return ok();
  };

  // input.lines: [{ purchaseOrderItemId, receivedQty, damagedQty }]
  const receiveOrder = (id, { notes, lines: input }) => {
    if (!canReceive) return fail("الاستلام متاح للمدير وأمين المخزن فقط", 403);
    const po = data.purchaseOrders.find((o) => o.purchaseOrderId === id);
    if (!po) return fail("أمر الشراء غير موجود", 404);
    if (po.status === "FullyReceived" || po.status === "Cancelled")
      return fail("حالة أمر الشراء لا تسمح بالاستلام");

    const lines = [];
    for (const l of input) {
      const received = Number(l.receivedQty || 0);
      const damaged = Number(l.damagedQty || 0);
      if (received === 0 && damaged === 0) continue;
      const item = data.purchaseOrderItems.find(
        (i) =>
          i.purchaseOrderItemId === l.purchaseOrderItemId &&
          i.purchaseOrderId === id,
      );
      if (!item) return fail("صنف الأمر غير موجود", 404);
      if (
        !Number.isInteger(received) ||
        !Number.isInteger(damaged) ||
        received <= 0 ||
        damaged < 0
      )
        return fail("الكميات يجب أن تكون أرقاماً صحيحة، والمستلم أكبر من صفر");
      if (damaged > received) return fail("الكمية التالفة لا تزيد عن المستلمة");
      if (item.receivedQty + received > item.orderedQty)
        return fail(
          `الكمية المتبقية من هذا الصنف ${item.orderedQty - item.receivedQty} فقط`,
        );
      lines.push({
        item,
        received,
        damaged,
        good: received - damaged,
        movementId: uid(),
      });
    }
    if (!lines.length) return fail("أدخل كمية مستلمة لصنف واحد على الأقل");

    // زيادة المخزون: بتمثل IStockService.RecordInAsync في الباك
    mutateApp((d) => {
      lines.forEach((l) => {
        if (l.good <= 0) return;
        let b = d.inventoryBalances.find(
          (x) =>
            x.tenantId === tenantId &&
            x.productId === l.item.productId &&
            x.warehouseId === po.warehouseId,
        );
        if (!b) {
          b = {
            id: uid(),
            tenantId,
            productId: l.item.productId,
            warehouseId: po.warehouseId,
            quantity: 0,
          };
          d.inventoryBalances.push(b);
        }
        b.quantity += l.good;
        d.stockMovements.unshift({
          id: l.movementId,
          tenantId,
          productId: l.item.productId,
          type: "IN",
          quantity: l.good,
          fromWarehouseId: null,
          toWarehouseId: po.warehouseId,
          purchaseOrderId: po.purchaseOrderId,
          createdByUserId: user.id,
          createdAt: new Date().toISOString(),
          note: `استلام أمر شراء PO-${po.purchaseOrderId}`,
        });
      });
    });

    mutate((d) => {
      const grId = nextId(d.goodsReceipts, "goodsReceiptId");
      d.goodsReceipts.push({
        goodsReceiptId: grId,
        companyId: tenantId,
        purchaseOrderId: id,
        receivedByUserId: user.id,
        receivedAt: new Date().toISOString(),
        notes: notes?.trim() || null,
      });
      lines.forEach((l) => {
        d.goodsReceiptItems.push({
          goodsReceiptItemId: nextId(d.goodsReceiptItems, "goodsReceiptItemId"),
          companyId: tenantId,
          goodsReceiptId: grId,
          purchaseOrderItemId: l.item.purchaseOrderItemId,
          receivedQty: l.received,
          damagedQty: l.damaged,
          stockMovementId: l.good > 0 ? l.movementId : null,
        });
        const it = d.purchaseOrderItems.find(
          (x) =>
            x.purchaseOrderItemId === l.item.purchaseOrderItemId &&
            x.companyId === tenantId,
        );
        it.receivedQty += l.received;
        it.damagedQty += l.damaged;
      });
      const order = d.purchaseOrders.find(
        (o) => o.purchaseOrderId === id && o.companyId === tenantId,
      );
      const full = d.purchaseOrderItems
        .filter((x) => x.purchaseOrderId === id)
        .every((x) => x.receivedQty === x.orderedQty);
      order.status = full ? "FullyReceived" : "PartiallyReceived";
      if (full)
        order.actualDeliveryDate = new Date().toISOString().slice(0, 10);
    });
    return ok();
  };

  /* ---------------- التوصيات ---------------- */

  const isManager = user?.role === "Manager";
  const canGenerate = ["Manager", "PurchasingOfficer"].includes(user?.role);

  const computeCandidates = () => {
    const since = Date.now() - 30 * 86400000;
    return app.products
      .filter((p) => p.isActive)
      .map((p) => {
        const stock = app.inventoryBalances
          .filter((b) => b.productId === p.id)
          .reduce((a, b) => a + b.quantity, 0);
        const used = app.stockMovements
          .filter(
            (m) =>
              m.productId === p.id &&
              m.type === "OUT" &&
              new Date(m.createdAt).getTime() >= since,
          )
          .reduce((a, m) => a + m.quantity, 0);
        const avg = used / 30;
        const days = avg > 0 ? stock / avg : null;

        const offers = data.supplierProducts.filter(
          (x) =>
            x.productId === p.id &&
            data.suppliers.some(
              (s) => s.supplierId === x.supplierId && s.isActive,
            ),
        );
        if (!offers.length) return null;
        const minCost = Math.min(...offers.map((o) => o.unitCost));
        const ranked = offers
          .map((o) => {
            const st = supplierStats(o.supplierId);
            const parts = [{ w: 0.5, v: minCost / o.unitCost }];
            if (st.onTime !== null) parts.push({ w: 0.3, v: st.onTime / 100 });
            if (st.defect !== null)
              parts.push({ w: 0.2, v: 1 - Math.min(st.defect / 100, 1) });
            const score =
              (parts.reduce((a, x) => a + x.w * x.v, 0) /
                parts.reduce((a, x) => a + x.w, 0)) *
              100;
            return { offer: o, score: Math.round(score * 100) / 100 };
          })
          .sort(
            (a, b) =>
              b.score - a.score || a.offer.leadTimeDays - b.offer.leadTimeDays,
          );
        const best = ranked[0];

        const lowStock = stock <= p.reorderLevel;
        const nearStockout = days !== null && days < best.offer.leadTimeDays;
        if (!lowStock && !nearStockout) return null;

        const qty = Math.max(
          1,
          Math.ceil(
            p.reorderLevel + avg * (best.offer.leadTimeDays + 7) - stock,
          ),
        );
        const reason = nearStockout
          ? `الرصيد ${stock} يكفي ${days.toFixed(1)} يوماً فقط، أقل من مدة التوريد (${best.offer.leadTimeDays} أيام)`
          : `الرصيد ${stock} أقل من أو يساوي حد إعادة الطلب (${p.reorderLevel})`;
        return {
          productId: p.id,
          suggestedQuantity: qty,
          suggestedSupplierId: best.offer.supplierId,
          avgDailyUsage: Math.round(avg * 100) / 100,
          daysUntilStockout: days === null ? null : Math.round(days * 10) / 10,
          supplierScore: best.score,
          reason: reason.slice(0, 300),
        };
      })
      .filter(Boolean);
  };

  const generateRecommendations = () => {
    if (!canGenerate)
      return fail("تحديث التوصيات متاح للمدير ومسؤول المشتريات فقط", 403);
    const fresh = computeCandidates().filter(
      (c) =>
        !data.recommendations.some(
          (r) => r.productId === c.productId && r.status === "Open",
        ),
    );
    mutate((d) =>
      fresh.forEach((c) =>
        d.recommendations.push({
          recommendationId: nextId(d.recommendations, "recommendationId"),
          companyId: tenantId,
          ...c,
          status: "Open",
          createdAt: new Date().toISOString(),
        }),
      ),
    );
    return { ok: true, created: fresh.length };
  };

  // اعتماد التوصية: طلب شراء Approved مباشرة (المدير هو اللي قرر) + أمر الشراء
  const approveRecommendation = (id, warehouseId) => {
    if (!isManager) return fail("اعتماد التوصيات متاح للمدير فقط", 403);
    const rec = data.recommendations.find((r) => r.recommendationId === id);
    if (!rec) return fail("التوصية غير موجودة", 404);
    if (rec.status !== "Open") return fail("التوصية ليست مفتوحة");
    if (data.purchaseRequests.some((r) => r.recommendationId === id))
      return fail("تم إنشاء طلب شراء لهذه التوصية بالفعل", 409);
    const wid = Number(warehouseId);
    if (!app.warehouses.some((w) => w.id === wid))
      return fail("مخزن الاستلام غير موجود", 404);
    const sup = data.suppliers.find(
      (s) => s.supplierId === rec.suggestedSupplierId && s.isActive,
    );
    if (!sup) return fail("المورد المقترح غير متاح", 404);
    const price = data.supplierProducts.find(
      (x) => x.supplierId === sup.supplierId && x.productId === rec.productId,
    );
    if (!price) return fail("سعر المورد غير مسجّل لهذا المنتج");
    const now = new Date();
    const expected = new Date(now);
    expected.setDate(expected.getDate() + price.leadTimeDays);
    const day = (dt) => dt.toISOString().slice(0, 10);
    mutate((d) => {
      d.recommendations.find(
        (r) => r.recommendationId === id && r.companyId === tenantId,
      ).status = "Approved";
      const prId = nextId(d.purchaseRequests, "purchaseRequestId");
      d.purchaseRequests.push({
        purchaseRequestId: prId,
        companyId: tenantId,
        supplierId: sup.supplierId,
        recommendationId: id,
        status: "Approved",
        notes: "من توصية النظام",
        rejectionReason: null,
        createdByUserId: user.id,
        decidedByUserId: user.id,
        createdAt: now.toISOString(),
        decidedAt: now.toISOString(),
      });
      d.purchaseRequestItems.push({
        purchaseRequestItemId: nextId(
          d.purchaseRequestItems,
          "purchaseRequestItemId",
        ),
        companyId: tenantId,
        purchaseRequestId: prId,
        productId: rec.productId,
        quantity: rec.suggestedQuantity,
      });
      const poId = nextId(d.purchaseOrders, "purchaseOrderId");
      d.purchaseOrders.push({
        purchaseOrderId: poId,
        companyId: tenantId,
        purchaseRequestId: prId,
        supplierId: sup.supplierId,
        warehouseId: wid,
        orderDate: day(now),
        expectedDeliveryDate: day(expected),
        actualDeliveryDate: null,
        status: "Sent",
        createdByUserId: user.id,
      });
      d.purchaseOrderItems.push({
        purchaseOrderItemId: nextId(
          d.purchaseOrderItems,
          "purchaseOrderItemId",
        ),
        companyId: tenantId,
        purchaseOrderId: poId,
        productId: rec.productId,
        orderedQty: rec.suggestedQuantity,
        receivedQty: 0,
        damagedQty: 0,
        unitCost: price.unitCost,
      });
    });
    return ok();
  };

  const dismissRecommendation = (id) => {
    if (!isManager) return fail("تجاهل التوصيات متاح للمدير فقط", 403);
    const rec = data.recommendations.find((r) => r.recommendationId === id);
    if (!rec) return fail("التوصية غير موجودة", 404);
    if (rec.status !== "Open") return fail("التوصية ليست مفتوحة");
    mutate((d) => {
      d.recommendations.find(
        (r) => r.recommendationId === id && r.companyId === tenantId,
      ).status = "Dismissed";
    });
    return ok();
  };

  const value = {
    data,
    mutate,
    canCreateRequest,
    canReceive,
    canCancelOrder,
    canGenerate,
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
    receiveOrder,
    cancelOrder,
    generateRecommendations,
    approveRecommendation,
    dismissRecommendation,
  };
  return (
    <PurchasingContext.Provider value={value}>
      {children}
    </PurchasingContext.Provider>
  );
}

export const usePurchasing = () => useContext(PurchasingContext);
