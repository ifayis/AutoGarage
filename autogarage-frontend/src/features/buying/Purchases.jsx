import { useState } from "react";
import { Link, useLocation } from "react-router-dom";
import api from "../../services/api";
import { formatCurrency as money } from "../../utils/formatCurrency";
import {
  Dialog,
  Field,
  List,
  Table,
  Alert,
  blue,
  btn,
  box,
  link,
  input,
  problem,
  useRead,
} from "./Shared";
import { units } from "./amounts";
function stamp(s) {
  if (!s) return "—";
  const d = new Date(/(Z|[+-]\d\d:\d\d)$/i.test(s) ? s : s + "Z");
  return Number.isFinite(+d)
    ? d.toLocaleString("en-GB", {
        timeZone: "Asia/Muscat",
        dateStyle: "medium",
        timeStyle: "short",
      })
    : "—";
}
function Detail({ id, close, refresh }) {
  const path = "/purchases/" + id;
  const [v, reload] = useState(0),
    [error, warn] = useState(""),
    [busy, set] = useState(false),
    [locked, lock] = useState(false);
  const { data: d, error: failure } = useRead(path + "#" + v);
  async function pay(e) {
    e.preventDefault();
    if (busy || locked) return;
    const f = new FormData(e.currentTarget);
    warn("");
    try {
      const n = units(f.get("amount"), units(d.balanceDue));
      if (!n) throw Error("Payment must be positive.");
      const paymentMethod = f.get("method");
      if (
        !window.confirm(
          "Record " +
            money(n / 1000) +
            " by " +
            paymentMethod +
            " for " +
            d.purchaseNumber +
            "?",
        )
      )
        return;
      set(true);
      await api.post(path + "/payments", {
        amount: n / 1000,
        paymentMethod,
        paymentReference: f.get("reference").trim() || null,
        notes: f.get("notes").trim() || null,
      });
      reload(v + 1);
      refresh();
    } catch (e) {
      warn(problem(e));
      if (
        e.isAxiosError &&
        (!e.response || e.response.status >= 500 || e.response.status === 408)
      )
        lock(true);
    } finally {
      set(false);
    }
  }
  return (
    <Dialog
      title={d?.purchaseNumber || "Purchase details"}
      close={close}
      busy={busy}
    >
      {v > 0 && (
        <p role="status" className="text-green-700">
          Payment recorded.
        </p>
      )}
      <Alert text={failure || error} />
      {!d && !failure && "Loading…"}
      {d && (
        <div className="space-y-4">
          <p>
            {d.supplierName} · {stamp(d.purchaseDate)} · {d.status}
          </p>
          {d.notes && <p className="break-words text-sm">{d.notes}</p>}
          {Array.isArray(d.items) && (
            <Table
              rows={d.items}
              cols={[
                ["Product", (r) => r.productName || r.productCode],
                ["Qty", (r) => r.quantity + " " + r.unit],
                ["Cost", (r) => money(r.unitCost)],
                ["VAT", (r) => money(r.vatAmount)],
                ["Total", (r) => money(r.lineTotal)],
              ]}
            />
          )}
          <div className="grid grid-cols-2 gap-3 rounded-xl bg-slate-50 p-4 sm:grid-cols-3">
            {[
              ["Subtotal", d.subTotal],
              ["Discount", d.discountAmount],
              ["VAT", d.vatAmount],
              ["Total", d.grandTotal],
              ["Paid", d.amountPaid],
              ["Balance due", d.balanceDue],
            ].map(([k, n]) => (
              <div key={k}>
                <p className="text-xs text-muted">{k}</p>
                <strong>{money(n)}</strong>
              </div>
            ))}
          </div>
          <h3 className="font-semibold">Payments</h3>
          {!Array.isArray(d.payments) ? (
            "History unavailable"
          ) : d.payments.length ? (
            <Table
              rows={d.payments}
              cols={[
                ["Date & time", (r) => stamp(r.paidAt)],
                ["Method", (r) => r.paymentMethod],
                ["Reference", (r) => r.paymentReference],
                ["Amount", (r) => money(r.amount)],
              ]}
            />
          ) : (
            <p className="text-sm text-muted">No payments recorded.</p>
          )}
          {d.balanceDue > 0 &&
            d.status === "Received" &&
            Array.isArray(d.payments) && (
              <form onSubmit={pay}>
                <fieldset
                  disabled={busy || locked}
                  className="grid gap-3 sm:grid-cols-2"
                >
                  <Field
                    label="Payment (OMR)"
                    name="amount"
                    inputMode="decimal"
                    required
                  />
                  <Field label="Method">
                    <select className={input} name="method">
                      {["Cash", "Card", "Bank Transfer", "Other"].map((x) => (
                        <option key={x}>{x}</option>
                      ))}
                    </select>
                  </Field>
                  <Field label="Reference" name="reference" maxLength={150} />
                  <Field label="Notes" name="notes" maxLength={1000} />
                  <button className={blue}>
                    {busy ? "Saving…" : "Record payment"}
                  </button>
                </fieldset>
              </form>
            )}
        </div>
      )}
    </Dialog>
  );
}
export default function Purchases() {
  const location = useLocation();
  const [id, view] = useState(location.state?.purchaseId),
    [version, set] = useState(0);
  function refresh() {
    set((v) => v + 1);
  }
  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-center gap-3">
        <h1 className="mr-auto text-2xl font-bold">Purchases</h1>
        <button className={btn} onClick={refresh}>
          Refresh
        </button>
        <Link className={blue} to="/purchases/new">
          + New purchase
        </Link>
      </div>
      <section className={box}>
        <List
          path="/purchases"
          version={version}
          render={(rows) => (
            <Table
              rows={rows}
              cols={[
                ["Purchase", (r) => r.purchaseNumber],
                ["Supplier", (r) => r.supplierName],
                ["Date & time", (r) => stamp(r.purchaseDate)],
                ["Total", (r) => money(r.grandTotal)],
                ["Balance", (r) => money(r.balanceDue)],
                ["Status", (r) => r.paymentStatus],
                [
                  "Actions",
                  (r) => (
                    <button className={link} onClick={() => view(r.purchaseId)}>
                      View details
                    </button>
                  ),
                ],
              ]}
            />
          )}
        />
      </section>
      {id && <Detail id={id} close={() => view(null)} refresh={refresh} />}
    </div>
  );
}
