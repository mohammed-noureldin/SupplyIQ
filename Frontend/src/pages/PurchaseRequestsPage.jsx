import { useEffect, useState } from "react";
import { Check, Plus, Trash2, X } from "lucide-react";
import PageHeader from "../components/PageHeader";
import Modal from "../components/Modal";
import FormField from "../components/FormField";
import SearchBar from "../components/SearchBar";
import StatusBadge from "../components/StatusBadge";
import { useApp } from "../context/AppContext";
import { usePurchasing } from "../context/PurchasingContext";
import { dateShort, number } from "../lib/utils";
import { getAllPages } from "../lib/api";
import { useT } from "../i18n"

export default function PurchaseRequestsPage() { const t = useT();
  const { user } = useApp();
  // المخازن بتيجي من الـAPI (مش من داتا الديمو) عشان أمر الشراء يتسجل على مخزن حقيقي.
  const [warehouses, setWarehouses] = useState([]);
  useEffect(() => {
    getAllPages("/api/warehouses")
      .then((rows) => setWarehouses(rows.filter((w) => w.isActive)))
      .catch(() => setWarehouses([]));
  }, []);
  const {
    data,
    canCreateRequest,
    createPurchaseRequest,
    submitRequest,
    approveRequest,
    rejectRequest,
  } = usePurchasing();
  const isManager = user?.role === "Manager";

  const supplierName = (id) =>
    data.suppliers.find((s) => s.supplierId === id)?.name || "—";
  const itemsOf = (id) =>
    data.purchaseRequestItems.filter((i) => i.purchaseRequestId === id);
  const activeSuppliers = data.suppliers.filter((s) => s.isActive);
  // اسم المنتج جاي من الـAPI نفسه (i.productName)، مش من داتا الديمو.
  const productLabel = (productId) =>
    data.supplierProducts.find((x) => x.productId === Number(productId))
      ?.productName || "—";
  const pricedProducts = (sid) =>
    data.supplierProducts
      .filter((x) => x.supplierId === Number(sid))
      .map((x) => x.productId);

  const [query, setQuery] = useState("");
  const [filter, setFilter] = useState("all");
  const [error, setError] = useState("");

  const [open, setOpen] = useState(false);
  const [form, setForm] = useState({ supplierId: "", notes: "", items: [] });
  const [formError, setFormError] = useState("");

  const [approving, setApproving] = useState(null);
  const [warehouseId, setWarehouseId] = useState("");
  const [approveError, setApproveError] = useState("");
  const [rejecting, setRejecting] = useState(null);
  const [reason, setReason] = useState("");
  const [rejectError, setRejectError] = useState("");

  const availableProducts = pricedProducts(form.supplierId);
  const cannotCreatePr = activeSuppliers.length === 0 || availableProducts.length === 0;

  const rows = data.purchaseRequests
    .filter((r) => {
      const text = [
        `PR-${r.purchaseRequestId}`,
        supplierName(r.supplierId),
        ...itemsOf(r.purchaseRequestId).map((i) =>
          i.productName,
        ),
      ]
        .join(" ")
        .toLowerCase();
      return (
        (filter === "all" || r.status === filter) &&
        text.includes(query.toLowerCase())
      );
    })
    .sort((a, b) => b.purchaseRequestId - a.purchaseRequestId);

  const startNew = () => {
    const sid = activeSuppliers[0]?.supplierId || "";
    setForm({
      supplierId: sid,
      notes: "",
      items: [{ productId: pricedProducts(sid)[0] || "", quantity: 1 }],
    });
    setFormError("");
    setOpen(true);
  };
  const changeSupplier = (sid) =>
    setForm({
      ...form,
      supplierId: sid,
      items: [{ productId: pricedProducts(sid)[0] || "", quantity: 1 }],
    });
  const setItem = (idx, patch) =>
    setForm({
      ...form,
      items: form.items.map((it, i) => (i === idx ? { ...it, ...patch } : it)),
    });
  const removeItem = (idx) =>
    setForm({ ...form, items: form.items.filter((_, i) => i !== idx) });
  const addItem = () => {
    const used = form.items.map((i) => Number(i.productId));
    const next = pricedProducts(form.supplierId).find((p) => !used.includes(p));
    if (next)
      setForm({
        ...form,
        items: [...form.items, { productId: next, quantity: 1 }],
      });
  };
  const save = async (submit) => {
    if (cannotCreatePr) return;
    const r = await createPurchaseRequest({ ...form, submit });
    if (!r.ok) return setFormError(r.message);
    setOpen(false);
  };

  const send = async (id) => {
    const r = await submitRequest(id);
    setError(r.ok ? "" : r.message);
  };
  const confirmApprove = async () => {
    if (!warehouseId) return setApproveError(t('اختر مخزن الاستلام أولاً.'));
    const r = await approveRequest(approving.purchaseRequestId, warehouseId);
    if (!r.ok) return setApproveError(r.message);
    setApproveError("");
    setError("");
    setApproving(null);
  };
  const confirmReject = async (e) => {
    e.preventDefault();
    const r = await rejectRequest(rejecting.purchaseRequestId, reason);
    if (!r.ok) return setRejectError(r.message);
    setRejectError("");
    setError("");
    setRejecting(null);
  };

  return (
    <>
      <PageHeader
        title={t('طلبات الشراء')}
        description={t('إنشاء طلبات الشراء ومتابعة المسودات والموافقات والرفض.')}
        action={
          canCreateRequest && (
            <button
              className="btn-primary flex items-center gap-2"
              onClick={startNew}
            >
              <Plus size={18} /> {t('طلب شراء جديد')}</button>
          )
        }
      />

      <div className="card-shadow rounded-2xl border border-slate-100 bg-white p-4">
        <div className="mb-4 flex flex-wrap gap-3">
          <SearchBar
            value={query}
            onChange={setQuery}
            placeholder={t('ابحث بالمورد أو المنتج أو رقم الطلب...')}
          />
          <select
            className="field max-w-[220px]"
            value={filter}
            onChange={(e) => setFilter(e.target.value)}
          >
            <option value="all">{t('كل الحالات')}</option>
            <option value="Draft">{t('مسودة')}</option>
            <option value="PendingApproval">{t('بانتظار الموافقة')}</option>
            <option value="Approved">{t('مقبول')}</option>
            <option value="Rejected">{t('مرفوض')}</option>
          </select>
        </div>
        {error && (
          <p className="mb-3 rounded-xl bg-rose-50 p-3 text-sm text-rose-700">
            {error}
          </p>
        )}

        <div className="overflow-x-auto">
          <table className="w-full min-w-[900px] text-right">
            <thead className="table-head">
              <tr>
                {[
                  t('رقم الطلب'),
                  t('المورد'),
                  t('الأصناف'),
                  t('تاريخ الإنشاء'),
                  t('الحالة'),
                  t('الإجراءات'),
                ].map((x) => (
                  <th key={x} className="px-4 py-3">
                    {x}
                  </th>
                ))}
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-50">
              {rows.map((r) => {
                const items = itemsOf(r.purchaseRequestId);
                return (
                  <tr key={r.purchaseRequestId} className="text-sm">
                    <td className="px-4 py-4 font-mono font-bold text-slate-500">
                      PR-{r.purchaseRequestId}
                    </td>
                    <td className="px-4 py-4 font-bold">
                      {supplierName(r.supplierId)}
                    </td>
                    <td className="px-4 py-4 text-slate-600">
                      {items.slice(0, 2).map((i) => (
                        <div key={i.purchaseRequestItemId}>
                          {i.productName} ×{" "}
                          <b>{number(i.quantity)}</b>
                        </div>
                      ))}
                      {items.length > 2 && (
                        <span className="text-xs text-slate-400">
                          {t('+{{p1}} أصناف أخرى', { p1: items.length - 2 })}
                        </span>
                      )}
                    </td>
                    <td className="px-4 py-4 text-slate-500">
                      {dateShort(r.createdAt)}
                    </td>
                    <td className="px-4 py-4">
                      <StatusBadge status={r.status} />
                      {r.status === "Rejected" && (
                        <p className="mt-1 max-w-[220px] text-xs text-rose-600">
                          {r.rejectionReason}
                        </p>
                      )}
                    </td>
                    <td className="px-4 py-4">
                      {r.status === "PendingApproval" && isManager ? (
                        <div className="flex gap-2">
                          <button
                            className="flex items-center gap-1 rounded-lg bg-emerald-50 px-2.5 py-2 text-xs font-bold text-emerald-700"
                            onClick={() => {
                              setApproveError("");
                              setWarehouseId(warehouses[0]?.warehouseId || "");
                              setApproving(r);
                            }}
                          >
                            <Check size={14} /> {t('موافقة')}</button>
                          <button
                            className="flex items-center gap-1 rounded-lg bg-rose-50 px-2.5 py-2 text-xs font-bold text-rose-700"
                            onClick={() => {
                              setRejectError("");
                              setReason("");
                              setRejecting(r);
                            }}
                          >
                            <X size={14} /> {t('رفض')}</button>
                        </div>
                      ) : r.status === "Draft" && canCreateRequest ? (
                        <button
                          className="rounded-lg bg-blue-50 px-3 py-2 text-xs font-bold text-blue-700"
                          onClick={() => send(r.purchaseRequestId)}
                        >{t('إرسال للموافقة')}</button>
                      ) : (
                        <span className="text-xs text-slate-400">
                          {r.status === "PendingApproval"
                            ? t('بانتظار المدير')
                            : "—"}
                        </span>
                      )}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
          {!rows.length && (
            <p className="p-10 text-center text-sm text-slate-400">{t('لا توجد طلبات مطابقة')}</p>
          )}
        </div>
      </div>

      {/* طلب جديد */}
      <Modal
        open={open}
        onClose={() => setOpen(false)}
        title={t('إنشاء طلب شراء')}
        subtitle={t('اختر المورد ثم أصناف الطلب من أسعاره المسجلة.')}
      >
        <form
          onSubmit={(e) => {
            e.preventDefault();
            save(true);
          }}
          className="space-y-4"
        >
          <FormField label={t('المورد')} required>
            <select
              className="field"
              value={form.supplierId}
              onChange={(e) => changeSupplier(e.target.value)}
            >
              {activeSuppliers.map((s) => (
                <option key={s.supplierId} value={s.supplierId}>
                  {s.name}
                </option>
              ))}
            </select>
          </FormField>

          <div className="space-y-2">
            <p className="text-sm font-bold text-slate-700">{t('الأصناف')}</p>
            {form.items.map((it, idx) => (
              <div key={idx} className="flex items-center gap-2">
                <select
                  className="field flex-1"
                  value={it.productId}
                  onChange={(e) => setItem(idx, { productId: e.target.value })}
                >
                  {pricedProducts(form.supplierId)
                    .filter(
                      (p) =>
                        p === Number(it.productId) ||
                        !form.items.some((o) => Number(o.productId) === p),
                    )
                    .map((p) => (
                      <option key={p} value={p}>
                        {productLabel(p)}
                      </option>
                    ))}
                </select>
                <input
                  className="field w-28"
                  type="number"
                  min="1"
                  required
                  value={it.quantity}
                  onChange={(e) => setItem(idx, { quantity: e.target.value })}
                />
                {form.items.length > 1 && (
                  <button
                    type="button"
                    className="btn-ghost hover:text-rose-600"
                    onClick={() => removeItem(idx)}
                  >
                    <Trash2 size={16} />
                  </button>
                )}
              </div>
            ))}
            {form.items.length < pricedProducts(form.supplierId).length && (
              <button
                type="button"
                className="text-xs font-extrabold text-teal-700 hover:underline"
                onClick={addItem}
              >{t('+ إضافة صنف')}</button>
            )}
          </div>

          <FormField label={t('ملاحظات')}>
            <textarea
              maxLength={300}
              className="field min-h-20"
              value={form.notes}
              onChange={(e) => setForm({ ...form, notes: e.target.value })}
            />
          </FormField>
          {activeSuppliers.length === 0 ? (
            <p className="rounded-xl bg-amber-50 p-3 text-sm font-semibold text-amber-800">
              {t('لا يوجد موردون نشطون. أضف مورداً نشطاً أولاً.')}
            </p>
          ) : availableProducts.length === 0 ? (
            <p className="rounded-xl bg-amber-50 p-3 text-sm font-semibold text-amber-800">
              {t('هذا المورد ليس له منتجات مسعرة بعد. أضف أسعار المنتجات من صفحة الموردين أولاً.')}
            </p>
          ) : null}
          {formError && <p className="text-sm text-rose-600">{formError}</p>}
          <div className="flex gap-2">
            <button disabled={cannotCreatePr} className="btn-primary flex-1 disabled:cursor-not-allowed disabled:opacity-50">{t('إرسال للموافقة')}</button>
            <button
              type="button"
              disabled={cannotCreatePr}
              className="rounded-xl bg-slate-100 px-4 text-sm font-bold text-slate-600 disabled:cursor-not-allowed disabled:opacity-50"
              onClick={() => save(false)}
            >{t('حفظ كمسودة')}</button>
          </div>
        </form>
      </Modal>

      {/* موافقة */}
      <Modal
        open={!!approving}
        onClose={() => setApproving(null)}
        title={t('الموافقة على PR-{{p1}}', { p1: approving?.purchaseRequestId })}
        subtitle={t('سيتم إنشاء أمر شراء بأسعار المورد الحالية.')}
      >
        <div className="space-y-4">
          <FormField label={t('مخزن الاستلام')} required>
            <select
              className="field"
              value={warehouseId}
              onChange={(e) => setWarehouseId(e.target.value)}
            >
              {warehouses.map((w) => (
                <option key={w.warehouseId} value={w.warehouseId}>
                  {w.name}
                </option>
              ))}
            </select>
          </FormField>
          {warehouses.length === 0 && (
            <p className="rounded-xl bg-amber-50 p-3 text-sm font-semibold text-amber-800">
              {t('لا توجد مخازن نشطة للاستلام. أضف أو فعّل مخزناً أولاً.')}
            </p>
          )}
          {approveError && <p className="rounded-xl bg-rose-50 p-3 text-sm text-rose-700">{approveError}</p>}
          <button disabled={warehouses.length === 0} className="btn-primary w-full disabled:cursor-not-allowed disabled:opacity-50" onClick={confirmApprove}>{t('موافقة وإنشاء أمر الشراء')}</button>
        </div>
      </Modal>

      {/* رفض */}
      <Modal
        open={!!rejecting}
        onClose={() => setRejecting(null)}
        title={t('رفض الطلب PR-{{p1}}', { p1: rejecting?.purchaseRequestId })}
      >
        <form onSubmit={confirmReject} className="space-y-4">
          <FormField label={t('سبب الرفض')} required>
            <textarea
              required
              maxLength={300}
              className="field min-h-24"
              value={reason}
              onChange={(e) => setReason(e.target.value)}
            />
          </FormField>
          {rejectError && <p className="rounded-xl bg-rose-50 p-3 text-sm text-rose-700">{rejectError}</p>}
          <button className="btn-primary w-full">{t('تأكيد الرفض')}</button>
        </form>
      </Modal>
    </>
  );
}
