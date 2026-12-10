import { useState } from "react";
import { PackageCheck } from "lucide-react";
import PageHeader from "../components/PageHeader";
import Modal from "../components/Modal";
import FormField from "../components/FormField";
import SearchBar from "../components/SearchBar";
import StatusBadge from "../components/StatusBadge";
import ConfirmDialog from "../components/ConfirmDialog";
import { usePurchasing } from "../context/PurchasingContext";
import { currency, dateShort, number } from "../lib/utils";
import { useT } from "../i18n"

export default function PurchaseOrdersPage() { const t = useT();
  const { data, canReceive, canCancelOrder, receiveOrder, cancelOrder } =
    usePurchasing();

  const supplierName = (id) =>
    data.suppliers.find((s) => s.supplierId === id)?.name || "—";
  // اسم المخزن جاي من الـAPI نفسه (order.warehouseName) بدل داتا الديمو.
  const warehouseName = (order) => order?.warehouseName || "—";
  const itemsOf = (id) =>
    data.purchaseOrderItems.filter((i) => i.purchaseOrderId === id);

  const [query, setQuery] = useState("");
  const [error, setError] = useState("");
  const [receiving, setReceiving] = useState(null);
  const [lines, setLines] = useState([]);
  const [notes, setNotes] = useState("");
  const [recvError, setRecvError] = useState("");
  const [cancelling, setCancelling] = useState(null);

  const rows = data.purchaseOrders
    .filter((o) => {
      const text = [
        `PO-${o.purchaseOrderId}`,
        supplierName(o.supplierId),
        ...itemsOf(o.purchaseOrderId).map((i) =>
          i.productName,
        ),
      ]
        .join(" ")
        .toLowerCase();
      return text.includes(query.toLowerCase());
    })
    .sort((a, b) => b.purchaseOrderId - a.purchaseOrderId);

  const openReceive = (po) => {
    setLines(
      itemsOf(po.purchaseOrderId).map((i) => ({
        purchaseOrderItemId: i.purchaseOrderItemId,
        receivedQty: String(i.orderedQty - i.receivedQty),
        damagedQty: "0",
      })),
    );
    setNotes("");
    setRecvError("");
    setReceiving(po);
  };

  const setLine = (id, patch) =>
    setLines(
      lines.map((l) => (l.purchaseOrderItemId === id ? { ...l, ...patch } : l)),
    );

  const submit = async (e) => {
    e.preventDefault();
    const parsed = lines.map((l) => ({
      receivedQty: Number(l.receivedQty || 0),
      damagedQty: Number(l.damagedQty || 0),
    }));
    if (!parsed.some((l) => l.receivedQty > 0)) {
      return setRecvError(t('أدخل كمية مستلمة أكبر من صفر لصنف واحد على الأقل.'));
    }
    if (parsed.some((l) => l.receivedQty < 0 || l.damagedQty < 0 || l.damagedQty > l.receivedQty)) {
      return setRecvError(t('الكمية التالفة يجب أن تكون بين 0 والكمية المستلمة لكل صنف.'));
    }
    const r = await receiveOrder(receiving.purchaseOrderId, { notes, lines });
    if (!r.ok) return setRecvError(r.message);
    setError("");
    setReceiving(null);
  };

  const confirmCancel = async () => {
    const r = await cancelOrder(cancelling.purchaseOrderId);
    setError(r.ok ? "" : r.message);
    if (r.ok) setCancelling(null);
  };

  return (
    <>
      <PageHeader
        title={t('أوامر الشراء والاستلام')}
        description={t('متابعة الأوامر المرسلة للموردين وتسجيل الاستلام الجزئي أو الكامل.')}
      />

      <div className="card-shadow rounded-2xl border border-slate-100 bg-white p-4">
        <div className="mb-4">
          <SearchBar
            value={query}
            onChange={setQuery}
            placeholder={t('ابحث بالمورد أو المنتج أو رقم الأمر...')}
          />
        </div>
        {error && (
          <p className="mb-3 rounded-xl bg-rose-50 p-3 text-sm text-rose-700">
            {error}
          </p>
        )}

        <div className="overflow-x-auto">
          <table className="w-full min-w-[1000px] text-right">
            <thead className="table-head">
              <tr>
                {[
                  t('رقم الأمر'),
                  t('المورد'),
                  t('الأصناف'),
                  t('التقدم'),
                  t('مخزن الاستلام'),
                  t('التسليم المتوقع'),
                  t('الإجمالي'),
                  t('الحالة'),
                  t('إجراء'),
                ].map((x) => (
                  <th key={x} className="px-4 py-3">
                    {x}
                  </th>
                ))}
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-50">
              {rows.map((o) => {
                const items = itemsOf(o.purchaseOrderId);
                const ordered = items.reduce((a, i) => a + i.orderedQty, 0);
                const received = items.reduce((a, i) => a + i.receivedQty, 0);
                const damaged = items.reduce((a, i) => a + i.damagedQty, 0);
                const total = items.reduce(
                  (a, i) => a + i.orderedQty * i.unitCost,
                  0,
                );
                const open =
                  o.status === "Sent" || o.status === "PartiallyReceived";
                return (
                  <tr key={o.purchaseOrderId} className="text-sm">
                    <td className="px-4 py-4 font-mono font-bold text-slate-500">
                      PO-{o.purchaseOrderId}
                    </td>
                    <td className="px-4 py-4 font-bold">
                      {supplierName(o.supplierId)}
                    </td>
                    <td className="px-4 py-4 text-slate-600">
                      {items.slice(0, 2).map((i) => (
                        <div key={i.purchaseOrderItemId}>
                          {i.productName} ×{" "}
                          <b>{number(i.orderedQty)}</b>
                        </div>
                      ))}
                      {items.length > 2 && (
                        <span className="text-xs text-slate-400">
                          {t('+{{p1}} أصناف أخرى', { p1: items.length - 2 })}
                        </span>
                      )}
                    </td>
                    <td className="px-4 py-4">
                      <span className="font-bold text-emerald-700">
                        {number(received)}
                      </span>{" "}
                      / {number(ordered)}
                      {damaged > 0 && (
                        <p className="text-xs text-rose-600">
                          {t('تالف: {{p1}}', { p1: number(damaged) })}
                        </p>
                      )}
                    </td>
                    <td className="px-4 py-4 text-slate-500">
                      {warehouseName(o)}
                    </td>
                    <td className="px-4 py-4 text-slate-500">
                      {dateShort(o.expectedDeliveryDate)}
                    </td>
                    <td className="px-4 py-4">{currency(total)}</td>
                    <td className="px-4 py-4">
                      <StatusBadge status={o.status} />
                    </td>
                    <td className="px-4 py-4">
                      {open ? (
                        <div className="flex gap-2">
                          {canReceive && (
                            <button
                              className="flex items-center gap-1 rounded-lg bg-teal-50 px-3 py-2 text-xs font-bold text-teal-700"
                              onClick={() => openReceive(o)}
                            >
                              <PackageCheck size={15} /> {t('استلام')}</button>
                          )}
                          {canCancelOrder && (
                            <button
                              className="rounded-lg bg-rose-50 px-2.5 py-2 text-xs font-bold text-rose-700"
                              onClick={() => setCancelling(o)}
                            >{t('إلغاء')}</button>
                          )}
                          {!canReceive && !canCancelOrder && (
                            <span className="text-xs text-slate-400">—</span>
                          )}
                        </div>
                      ) : (
                        <span className="text-xs text-slate-400">
                          {o.status === "Cancelled" ? t('ملغي') : t('مكتمل')}
                        </span>
                      )}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
          {!rows.length && (
            <p className="p-10 text-center text-sm text-slate-400">{t('لا توجد أوامر شراء حتى الآن')}</p>
          )}
        </div>
      </div>

      {/* استلام */}
      <Modal
        open={!!receiving}
        onClose={() => setReceiving(null)}
        title={t('استلام أمر الشراء PO-{{p1}}', { p1: receiving?.purchaseOrderId })}
        subtitle={t('سيتم زيادة رصيد مخزن: {{p1}}. الكمية التالفة لا تدخل المخزون.', { p1: warehouseName(receiving) })}
      >
        <form onSubmit={submit} className="space-y-4">
          <div className="space-y-3">
            {receiving &&
              itemsOf(receiving.purchaseOrderId).map((i) => {
                const remaining = i.orderedQty - i.receivedQty;
                const line = lines.find(
                  (l) => l.purchaseOrderItemId === i.purchaseOrderItemId,
                );
                return (
                  <div
                    key={i.purchaseOrderItemId}
                    className="rounded-xl bg-slate-50 p-3"
                  >
                    <p className="font-bold">
                      {i.productName}
                    </p>
                    <p className="mt-1 text-xs text-slate-500">
                      {t('المطلوب {{p1}} · المستلم سابقاً {{p2}} · المتبقي {{p3}}', { p1: i.orderedQty, p2: i.receivedQty, p3: remaining })}
                    </p>
                    {remaining > 0 ? (
                      <div className="mt-2 grid grid-cols-2 gap-3">
                        <FormField label={t('الكمية المستلمة')}>
                          <input
                            className="field"
                            type="number"
                            min="0"
                            max={remaining}
                            value={line?.receivedQty ?? ""}
                            onChange={(e) =>
                              setLine(i.purchaseOrderItemId, {
                                receivedQty: e.target.value,
                              })
                            }
                          />
                        </FormField>
                        <FormField label={t('منها تالف')}>
                          <input
                            className="field"
                            type="number"
                            min="0"
                            max={Number(line?.receivedQty || 0)}
                            value={line?.damagedQty ?? ""}
                            onChange={(e) =>
                              setLine(i.purchaseOrderItemId, {
                                damagedQty: e.target.value,
                              })
                            }
                          />
                        </FormField>
                      </div>
                    ) : (
                      <p className="mt-2 text-xs font-bold text-emerald-700">{t('تم استلام هذا الصنف بالكامل')}</p>
                    )}
                  </div>
                );
              })}
          </div>
          <FormField label={t('ملاحظات الاستلام')}>
            <textarea
              maxLength={300}
              className="field min-h-20"
              value={notes}
              onChange={(e) => setNotes(e.target.value)}
            />
          </FormField>
          {recvError && <p className="text-sm text-rose-600">{recvError}</p>}
          <button className="btn-primary w-full">{t('تأكيد الاستلام وتحديث المخزون')}</button>
        </form>
      </Modal>

      <ConfirmDialog
        open={!!cancelling}
        onClose={() => setCancelling(null)}
        title={t('إلغاء أمر الشراء')}
        message={t('هل تريد إلغاء أمر الشراء؟ لا يمكن التراجع عن الإلغاء.')}
        onConfirm={confirmCancel}
      />
    </>
  );
}
