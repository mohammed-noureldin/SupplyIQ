import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
} from "react";
import { apiGetAll, apiRequest } from "../lib/api";
import { useApp } from "./AppContext";
import { translate } from "../i18n/language";

const PurchasingContext = createContext(null);
const emptyData = () => ({
  suppliers: [],
  supplierProducts: [],
  recommendations: [],
  purchaseRequests: [],
  purchaseRequestItems: [],
  purchaseOrders: [],
  purchaseOrderItems: [],
  goodsReceipts: [],
  goodsReceiptItems: [],
});
const ok = (extra = {}) => ({ ok: true, ...extra });
const fail = (error) => ({
  ok: false,
  message: error?.message || translate("تعذر تنفيذ العملية."),
  status: error?.status || 0,
});

async function loadPurchasingData(user) {
  const companyId = user.companyId;
  const [supplierRows, recommendationRows, requestRows, orderRows, receiptRows] =
    await Promise.all([
      apiGetAll("/api/Suppliers"),
      apiGetAll("/api/Recommendations"),
      ["Manager", "PurchasingOfficer"].includes(user.role)
        ? apiGetAll("/api/PurchaseRequests")
        : Promise.resolve([]),
      apiGetAll("/api/PurchaseOrders"),
      apiGetAll("/api/GoodsReceipts"),
    ]);

  const supplierProductsBySupplier = await Promise.all(
    supplierRows.map(async (supplier) => {
      const rows = await apiRequest(`/api/Suppliers/${supplier.supplierId}/products`);
      return (rows || []).map((item) => ({
        ...item,
        id: item.supplierProductId,
        companyId,
        supplierId: supplier.supplierId,
      }));
    }),
  );

  const suppliers = supplierRows.map((s) => ({
    ...s,
    id: s.supplierId,
    companyId,
  }));

  const recommendations = recommendationRows.map((r) => ({
    ...r,
    id: r.recommendationId,
    companyId,
  }));

  const purchaseRequests = requestRows.map((r) => ({
    ...r,
    id: r.purchaseRequestId,
    companyId,
  }));
  const purchaseRequestItems = requestRows.flatMap((r) =>
    (r.items || []).map((item) => ({
      ...item,
      id: item.purchaseRequestItemId,
      companyId,
      purchaseRequestId: r.purchaseRequestId,
    })),
  );

  const purchaseOrders = orderRows.map((o) => ({
    ...o,
    id: o.purchaseOrderId,
    companyId,
    createdAt: o.orderDate,
    quantity: o.totalOrderedQuantity,
    receivedQuantity: o.totalReceivedQuantity,
    unitPrice: o.totalAmount,
  }));
  const purchaseOrderItems = orderRows.flatMap((o) =>
    (o.items || []).map((item) => ({
      ...item,
      id: item.purchaseOrderItemId,
      companyId,
      purchaseOrderId: o.purchaseOrderId,
    })),
  );

  const goodsReceipts = receiptRows.map((r) => ({
    ...r,
    id: r.goodsReceiptId,
    companyId,
  }));
  const goodsReceiptItems = receiptRows.flatMap((r) =>
    (r.items || []).map((item) => ({
      ...item,
      id: item.goodsReceiptItemId,
      companyId,
      goodsReceiptId: r.goodsReceiptId,
    })),
  );

  return {
    suppliers,
    supplierProducts: supplierProductsBySupplier.flat(),
    recommendations,
    purchaseRequests,
    purchaseRequestItems,
    purchaseOrders,
    purchaseOrderItems,
    goodsReceipts,
    goodsReceiptItems,
  };
}

export function PurchasingProvider({ children }) {
  const { user, tenantId, refreshData: refreshAppData } = useApp();
  const [data, setData] = useState(emptyData);
  const [loading, setLoading] = useState(Boolean(user));
  const [error, setError] = useState("");

  const reload = useCallback(async () => {
    if (!user || !tenantId) {
      setData(emptyData());
      setLoading(false);
      return { ok: true };
    }

    setLoading(true);
    setError("");
    try {
      const next = await loadPurchasingData(user);
      setData(next);
      return { ok: true };
    } catch (err) {
      setError(err.message || translate("تعذر تحميل بيانات المشتريات."));
      return fail(err);
    } finally {
      setLoading(false);
    }
  }, [tenantId, user?.role, user?.companyId]);

  useEffect(() => {
    reload();
  }, [reload]);

  const canCreateRequest = ["Manager", "PurchasingOfficer"].includes(user?.role);
  // The API restricts creating a goods receipt to WarehouseKeeper.
  const canReceive = user?.role === "WarehouseKeeper";
  const canCancelOrder = ["Manager", "PurchasingOfficer"].includes(user?.role);
  const canGenerate = ["Manager", "PurchasingOfficer"].includes(user?.role);

  const supplierStats = (supplierId) => {
    const orders = data.purchaseOrders.filter((o) => o.supplierId === supplierId);
    const completed = orders.filter(
      (o) => o.status === "FullyReceived" && o.actualDeliveryDate,
    );
    const onTime = completed.length
      ? Math.round(
          (completed.filter(
            (o) => o.actualDeliveryDate <= o.expectedDeliveryDate,
          ).length /
            completed.length) *
            100,
        )
      : null;
    const orderIds = new Set(orders.map((o) => o.purchaseOrderId));
    const items = data.purchaseOrderItems.filter((i) =>
      orderIds.has(i.purchaseOrderId),
    );
    const received = items.reduce((sum, i) => sum + Number(i.receivedQty || 0), 0);
    const damaged = items.reduce((sum, i) => sum + Number(i.damagedQty || 0), 0);
    return {
      orders: orders.length,
      onTime,
      defect: received ? Math.round((damaged / received) * 1000) / 10 : null,
    };
  };

  const addSupplier = async (payload) => {
    try {
      await apiRequest("/api/Suppliers", { method: "POST", body: payload });
      await reload();
      return ok();
    } catch (err) {
      return fail(err);
    }
  };

  const updateSupplier = async (supplierId, payload) => {
    try {
      await apiRequest(`/api/Suppliers/${supplierId}`, {
        method: "PUT",
        body: {
          name: payload.name,
          phone: payload.phone || null,
          email: payload.email || null,
          ...(payload.isActive === undefined ? {} : { isActive: payload.isActive }),
        },
      });
      await reload();
      return ok();
    } catch (err) {
      return fail(err);
    }
  };

  const setSupplierActive = async (supplierId, isActive) => {
    const supplier = data.suppliers.find((s) => s.supplierId === supplierId);
    if (!supplier) return { ok: false, message: translate("المورد غير موجود.") };
    return updateSupplier(supplierId, { ...supplier, isActive });
  };

  const saveSupplierProduct = async ({
    supplierId,
    productId,
    unitCost,
    leadTimeDays,
  }) => {
    try {
      const sid = Number(supplierId);
      const pid = Number(productId);
      const existing = data.supplierProducts.find(
        (x) => x.supplierId === sid && x.productId === pid,
      );
      const body = {
        productId: pid,
        unitCost: Number(unitCost),
        leadTimeDays: Number(leadTimeDays),
      };
      await apiRequest(
        existing
          ? `/api/Suppliers/${sid}/products/${pid}`
          : `/api/Suppliers/${sid}/products`,
        { method: existing ? "PUT" : "POST", body },
      );
      await reload();
      return ok();
    } catch (err) {
      return fail(err);
    }
  };

  // The current API intentionally has no DELETE endpoint for supplier-product links.
  const removeSupplierProduct = async () => ({
    ok: false,
    message: translate("حذف ربط المنتج بالمورد غير متاح في الـ API الحالي. يمكن تعديل السعر ومدة التوريد."),
  });

  const createPurchaseRequest = async ({
    supplierId,
    notes,
    items,
    submit,
  }) => {
    try {
      await apiRequest("/api/PurchaseRequests", {
        method: "POST",
        body: {
          supplierId: Number(supplierId),
          notes: notes?.trim() || null,
          submitForApproval: Boolean(submit),
          items: (items || []).map((item) => ({
            productId: Number(item.productId),
            quantity: Number(item.quantity),
          })),
        },
      });
      await reload();
      return ok();
    } catch (err) {
      return fail(err);
    }
  };

  const submitRequest = async (id) => {
    try {
      await apiRequest(`/api/PurchaseRequests/${id}/submit`, { method: "POST" });
      await reload();
      return ok();
    } catch (err) {
      return fail(err);
    }
  };

  const approveRequest = async (id, warehouseId) => {
    try {
      await apiRequest(`/api/PurchaseRequests/${id}/approve`, {
        method: "POST",
        body: { warehouseId: Number(warehouseId) },
      });
      await reload();
      return ok();
    } catch (err) {
      return fail(err);
    }
  };

  const rejectRequest = async (id, reason) => {
    try {
      await apiRequest(`/api/PurchaseRequests/${id}/reject`, {
        method: "POST",
        body: { rejectionReason: reason?.trim() || "" },
      });
      await reload();
      return ok();
    } catch (err) {
      return fail(err);
    }
  };

  const cancelOrder = async (id) => {
    try {
      await apiRequest(`/api/PurchaseOrders/${id}/cancel`, { method: "POST" });
      await reload();
      return ok();
    } catch (err) {
      return fail(err);
    }
  };

  const receiveOrder = async (id, { notes, lines }) => {
    try {
      const items = (lines || [])
        .map((line) => ({
          purchaseOrderItemId: Number(line.purchaseOrderItemId),
          receivedQty: Number(line.receivedQty || 0),
          damagedQty: Number(line.damagedQty || 0),
        }))
        .filter((line) => line.receivedQty > 0 || line.damagedQty > 0);

      await apiRequest("/api/GoodsReceipts", {
        method: "POST",
        body: {
          purchaseOrderId: Number(id),
          notes: notes?.trim() || null,
          items,
        },
      });
      // AppContext في ريبو يوسف مش بيصدّر refreshData زي نسخة بنداري،
    // فبنستدعيها بس لو موجودة عشان تسجيل الاستلام ميفشلش بعد ما يتحفظ فعلاً.
    await Promise.all([
      reload(),
      typeof refreshAppData === "function" ? refreshAppData() : Promise.resolve(),
    ]);
      return ok();
    } catch (err) {
      return fail(err);
    }
  };

  const generateRecommendations = async () => {
    try {
      const result = await apiRequest("/api/Recommendations/generate", {
        method: "POST",
      });
      await reload();
      return ok({ created: result?.createdCount ?? 0, skipped: result?.skippedExistingCount ?? 0 });
    } catch (err) {
      return fail(err);
    }
  };

  const approveRecommendation = async (id, warehouseId) => {
    try {
      await apiRequest(`/api/Recommendations/${id}/approve`, {
        method: "POST",
        body: { warehouseId: Number(warehouseId) },
      });
      await reload();
      return ok();
    } catch (err) {
      return fail(err);
    }
  };

  const dismissRecommendation = async (id) => {
    try {
      await apiRequest(`/api/Recommendations/${id}/dismiss`, {
        method: "POST",
      });
      await reload();
      return ok();
    } catch (err) {
      return fail(err);
    }
  };

  const value = {
    data,
    loading,
    error,
    reload,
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
