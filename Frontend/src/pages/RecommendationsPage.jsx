import { useState } from "react";
import { Activity, Check, RefreshCw, Sparkles, X } from "lucide-react";
import PageHeader from "../components/PageHeader";
import Modal from "../components/Modal";
import FormField from "../components/FormField";
import StatusBadge from "../components/StatusBadge";
import { useApp } from "../context/AppContext";
import { usePurchasing } from "../context/PurchasingContext";
import { currency, dateShort, getProductName, number } from "../lib/utils";

export default function RecommendationsPage() {
  const { tenantData: app, user } = useApp();
  const {
    data,
    canGenerate,
    generateRecommendations,
    approveRecommendation,
    dismissRecommendation,
  } = usePurchasing();
  const isManager = user?.role === "Manager";

  const [notice, setNotice] = useState({ text: "", error: false });
  const [showAll, setShowAll] = useState(false);
  const [approving, setApproving] = useState(null);
  const [warehouseId, setWarehouseId] = useState("");

  const supplierName = (id) =>
    data.suppliers.find((s) => s.supplierId === id)?.name || "غير محدد";
  const priceOf = (r) =>
    data.supplierProducts.find(
      (x) =>
        x.supplierId === r.suggestedSupplierId && x.productId === r.productId,
    )?.unitCost;
  const requestOf = (r) =>
    data.purchaseRequests.find(
      (q) => q.recommendationId === r.recommendationId,
    );

  const openCount = data.recommendations.filter(
    (r) => r.status === "Open",
  ).length;
  const approvedCount = data.recommendations.filter(
    (r) => r.status === "Approved",
  ).length;
  const list = (
    showAll
      ? data.recommendations
      : data.recommendations.filter((r) => r.status === "Open")
  )
    .slice()
    .sort((a, b) => b.recommendationId - a.recommendationId);

  const refresh = () => {
    const r = generateRecommendations();
    if (!r.ok) return setNotice({ text: r.message, error: true });
    setNotice({
      text: r.created
        ? `تم إنشاء ${r.created} توصية جديدة`
        : "لا توجد توصيات جديدة، كل الأصناف محدّثة",
      error: false,
    });
  };

  const confirmApprove = () => {
    const r = approveRecommendation(approving.recommendationId, warehouseId);
    setNotice(
      r.ok
        ? { text: "تم اعتماد التوصية وإنشاء طلب شراء وأمر شراء", error: false }
        : { text: r.message, error: true },
    );
    setApproving(null);
  };

  const dismiss = (id) => {
    const r = dismissRecommendation(id);
    if (!r.ok) setNotice({ text: r.message, error: true });
  };

  return (
    <>
      <PageHeader
        title="التوصيات الذكية"
        description="اقتراحات إعادة الطلب بناءً على الرصيد وحد إعادة الطلب والاستهلاك المسجل."
        action={
          canGenerate && (
            <button
              className="btn-primary flex items-center gap-2"
              onClick={refresh}
            >
              <RefreshCw size={17} /> تحديث التوصيات
            </button>
          )
        }
      />
      {notice.text && (
        <div
          className={`mb-4 rounded-xl p-3 text-sm font-bold ${notice.error ? "bg-rose-50 text-rose-700" : "bg-teal-50 text-teal-800"}`}
        >
          {notice.text}
        </div>
      )}

      <div className="mb-5 grid gap-4 sm:grid-cols-3">
        <div className="card-shadow rounded-2xl border border-slate-100 bg-white p-4">
          <p className="text-xs text-slate-400">توصيات مفتوحة</p>
          <p className="mt-1 text-2xl font-extrabold text-amber-600">
            {openCount}
          </p>
        </div>
        <div className="card-shadow rounded-2xl border border-slate-100 bg-white p-4">
          <p className="text-xs text-slate-400">توصيات معتمدة</p>
          <p className="mt-1 text-2xl font-extrabold text-teal-700">
            {approvedCount}
          </p>
        </div>
        <div className="card-shadow rounded-2xl border border-slate-100 bg-white p-4">
          <p className="text-xs text-slate-400">إجمالي التوصيات</p>
          <p className="mt-1 text-2xl font-extrabold text-slate-800">
            {data.recommendations.length}
          </p>
        </div>
      </div>

      <div className="mb-4 flex gap-2">
        <button
          onClick={() => setShowAll(false)}
          className={`rounded-xl px-4 py-2 text-sm font-bold ${!showAll ? "bg-teal-700 text-white" : "bg-white text-slate-500"}`}
        >
          المفتوحة
        </button>
        <button
          onClick={() => setShowAll(true)}
          className={`rounded-xl px-4 py-2 text-sm font-bold ${showAll ? "bg-teal-700 text-white" : "bg-white text-slate-500"}`}
        >
          كل التوصيات
        </button>
      </div>

      <div className="grid gap-4 xl:grid-cols-2">
        {list.map((r) => {
          const price = priceOf(r);
          const pr = requestOf(r);
          return (
            <div
              key={r.recommendationId}
              className="card-shadow rounded-2xl border border-slate-100 bg-white p-5"
            >
              <div className="flex items-start justify-between">
                <div className="flex items-center gap-3">
                  <div className="rounded-2xl bg-amber-50 p-3 text-amber-600">
                    <Sparkles size={22} />
                  </div>
                  <div>
                    <h3 className="font-extrabold text-slate-800">
                      {getProductName(app, r.productId)}
                    </h3>
                    <p className="mt-1 text-xs text-slate-400">
                      توصية #{r.recommendationId} · {dateShort(r.createdAt)}
                    </p>
                  </div>
                </div>
                <StatusBadge status={r.status} />
              </div>

              <p className="mt-4 rounded-xl bg-slate-50 p-3 text-sm leading-7 text-slate-600">
                {r.reason}
              </p>

              <div className="mt-4 grid grid-cols-3 gap-2">
                <div className="rounded-xl border border-slate-100 p-3">
                  <p className="text-[11px] text-slate-400">الكمية المقترحة</p>
                  <p className="mt-1 font-extrabold text-teal-700">
                    {number(r.suggestedQuantity)}
                  </p>
                </div>
                <div className="rounded-xl border border-slate-100 p-3">
                  <p className="text-[11px] text-slate-400">المورد المرشح</p>
                  <p className="mt-1 truncate text-xs font-extrabold text-slate-700">
                    {supplierName(r.suggestedSupplierId)}
                  </p>
                </div>
                <div className="rounded-xl border border-slate-100 p-3">
                  <p className="text-[11px] text-slate-400">سعر المورد</p>
                  <p className="mt-1 text-xs font-extrabold text-slate-700">
                    {price ? currency(price) : "—"}
                  </p>
                </div>
                <div className="rounded-xl border border-slate-100 p-3">
                  <p className="text-[11px] text-slate-400">
                    متوسط الاستهلاك اليومي
                  </p>
                  <p className="mt-1 text-xs font-extrabold text-slate-700">
                    {r.avgDailyUsage}
                  </p>
                </div>
                <div className="rounded-xl border border-slate-100 p-3">
                  <p className="text-[11px] text-slate-400">
                    الأيام حتى النفاد
                  </p>
                  <p className="mt-1 text-xs font-extrabold text-slate-700">
                    {r.daysUntilStockout ?? "—"}
                  </p>
                </div>
                <div className="rounded-xl border border-slate-100 p-3">
                  <p className="text-[11px] text-slate-400">تقييم المورد</p>
                  <p className="mt-1 text-xs font-extrabold text-amber-600">
                    {r.supplierScore === null ? "—" : `${r.supplierScore}/100`}
                  </p>
                </div>
              </div>

              {r.status === "Open" && isManager && (
                <div className="mt-4 flex gap-2">
                  <button
                    onClick={() => {
                      setWarehouseId(app.warehouses[0]?.id || "");
                      setApproving(r);
                    }}
                    className="flex flex-1 items-center justify-center gap-2 rounded-xl bg-teal-700 py-2.5 text-sm font-bold text-white hover:bg-teal-800"
                  >
                    <Check size={16} /> اعتماد وتحويل لطلب شراء
                  </button>
                  <button
                    onClick={() => dismiss(r.recommendationId)}
                    className="flex items-center gap-1 rounded-xl bg-rose-50 px-4 text-sm font-bold text-rose-700"
                  >
                    <X size={16} /> تجاهل
                  </button>
                </div>
              )}
              {r.status === "Approved" && pr && (
                <p className="mt-4 text-xs font-bold text-teal-700">
                  تم تحويلها إلى طلب الشراء PR-{pr.purchaseRequestId}
                </p>
              )}
            </div>
          );
        })}
      </div>

      {!list.length && (
        <div className="card-shadow rounded-2xl bg-white">
          <div className="py-14 text-center">
            <Activity className="mx-auto text-slate-300" size={32} />
            <p className="mt-3 font-bold text-slate-700">
              لا توجد توصيات في هذا العرض
            </p>
            <p className="mt-1 text-sm text-slate-400">
              اضغط تحديث التوصيات لتشغيل قواعد إعادة الطلب.
            </p>
          </div>
        </div>
      )}

      <div className="mt-5 rounded-2xl border border-blue-100 bg-blue-50/70 p-4 text-xs leading-7 text-blue-900">
        <b>ملاحظة حول طريقة الحساب:</b> متوسط الاستهلاك اليومي = مجموع حركات OUT
        خلال آخر 30 يوماً ÷ 30، وحركات TRANSFER لا تدخل في الحساب. الأيام حتى
        النفاد = إجمالي الرصيد ÷ الاستهلاك اليومي. تقييم المورد يجمع السعر
        والالتزام بالمواعيد والتالف. هذه قواعد قابلة للشرح والضبط وليست نموذج
        ذكاء اصطناعي.
      </div>

      <Modal
        open={!!approving}
        onClose={() => setApproving(null)}
        title={`اعتماد التوصية #${approving?.recommendationId}`}
        subtitle="سيتم إنشاء طلب شراء مقبول وأمر شراء للمورد المرشح."
      >
        <div className="space-y-4">
          <FormField label="مخزن الاستلام" required>
            <select
              className="field"
              value={warehouseId}
              onChange={(e) => setWarehouseId(e.target.value)}
            >
              {app.warehouses.map((w) => (
                <option key={w.id} value={w.id}>
                  {w.name}
                </option>
              ))}
            </select>
          </FormField>
          <button className="btn-primary w-full" onClick={confirmApprove}>
            اعتماد وإنشاء الطلب والأمر
          </button>
        </div>
      </Modal>
    </>
  );
}
    