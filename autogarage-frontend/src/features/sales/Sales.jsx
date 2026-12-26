import Documents from "./Documents";
import { useState, useRef } from "react";
import { Link, useLocation } from "react-router-dom";
import api from "../../services/api";
import { formatCurrency as money } from "../../utils/formatCurrency";
import { localTime } from "../buying/amounts";
import {
  Field,
  Dialog,
  Table,
  List,
  Alert,
  btn,
  blue,
  box,
  link,
  input,
  useRead,
  problem,
} from "../buying/Shared";
import { sales, payment } from "./billing";
function stamp(s) {
  if (!s) return "—";
  const local = /(Z|[+-]\d\d:\d\d)$/i.test(s) ? localTime(new Date(s)) : s;
  return local.slice(0, 16).replace("T", " ");
}
function status(d) {
  if (d.status !== "Completed") return d.status;
  if (!Number.isFinite(d.balanceDue)) return "Unknown";
  return d.balanceDue === 0
    ? "Paid"
    : d.amountPaid > 0
      ? "Partially paid"
      : "Unpaid";
}
function Invoice({ id, close, refresh }) {
  const path = sales + "/" + id;
  const [version, reload] = useState(0),
    [error, warn] = useState(""),
    [busy, set] = useState(false),
    [locked, lock] = useState(false),
    [notice, tell] = useState("");
  const pending = useRef(false);
  const { data: d, error: failure } = useRead(path + "#" + version);
  function update() {
    reload((n) => n + 1);
    refresh();
  }
  async function record(e) {
    e.preventDefault();
    if (pending.current || locked) return;
    const f = new FormData(e.currentTarget);
    let posting = false;
    warn("");
    tell("");
    try {
      const amount = payment(f.get("amount"), d.balanceDue),
        paymentMethod = f.get("method");
      if (
        !window.confirm(
          "Record " +
            money(amount) +
            " by " +
            paymentMethod +
            " for " +
            d.invoiceNumber +
            "?",
        )
      )
        return;
      pending.current = true;
      set(true);
      const { data: current } = await api.get(path);
      if (
        current.saleId !== id ||
        current.status !== "Completed" ||
        current.balanceDue !== d.balanceDue ||
        current.amountPaid !== d.amountPaid ||
        current.grandTotal !== d.grandTotal
      ) {
        update();
        throw Error("Invoice changed. Review the refreshed balance.");
      }
      posting = true;
      await api.post(path + "/payments", {
        amount,
        paymentMethod,
        paymentReference: f.get("reference").trim() || null,
        notes: f.get("notes").trim() || null,
      });
      tell("Payment recorded.");
      update();
    } catch (e) {
      const uncertain =
        posting &&
        (!e.response || e.response.status >= 500 || e.response.status === 408);
      lock(uncertain);
      warn(
        uncertain
          ? "Payment outcome unknown. Close and verify the balance before any new payment."
          : e.response?.data?.error || problem(e),
      );
    } finally {
      set(false);
      pending.current = false;
    }
  }
  return (
    <Dialog
      title={d?.invoiceNumber || "Sale details"}
      close={close}
      busy={busy}
    >
      {notice && (
        <p role="status" className="text-green-700">
          {notice}
        </p>
      )}
      <Alert text={failure || error} />
      {failure ? (
        <button className={btn} onClick={update}>
          Reload invoice
        </button>
      ) : !d ? (
        "Loading invoice…"
      ) : d.saleId !== id ? (
        <Alert text="Invoice identity mismatch" />
      ) : (
        <div className="space-y-4">
          <p className="text-sm">
            {d.customerName || "Walk-in"} · {stamp(d.saleDate)} Oman ·{" "}
            {status(d)}
          </p>
          <Documents sale={d} />
          {d.notes && <p className="break-words text-sm">{d.notes}</p>}
          {Array.isArray(d.items) && (
            <Table
              rows={d.items}
              cols={[
                ["Product", (r) => r.productName || r.productCode],
                ["Qty", (r) => r.quantity],
                ["Price", (r) => money(r.unitSellingPrice)],
                ["Discount", (r) => money(r.discountAmount)],
                ["VAT", (r) => money(r.vatAmount)],
                ["Total", (r) => money(r.lineTotal)],
              ]}
            />
          )}
          <div className="grid grid-cols-2 gap-3 rounded-lg bg-slate-50 p-4 sm:grid-cols-3">
            {[
              ["Subtotal", d.subTotal],
              ["Discount", d.discountAmount],
              ["Labour", d.labourCharge],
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
          {d.status === "Completed" && d.balanceDue > 0 && (
            <form onSubmit={record}>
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
                  <select name="method" className={input}>
                    {["Cash", "Card", "Bank Transfer", "Other"].map((k) => (
                      <option key={k}>{k}</option>
                    ))}
                  </select>
                </Field>
                <Field
                  label="Payment reference"
                  name="reference"
                  maxLength={150}
                />
                <Field label="Payment notes" name="notes" maxLength={1000} />
                <button className={blue}>
                  {busy ? "Saving…" : "Record payment"}
                </button>
              </fieldset>
            </form>
          )}
          <details>
            <summary className={link + " cursor-pointer"}>
              FIFO cost allocations
            </summary>
            {d.items?.map((r) => (
              <div key={r.saleItemId} className="mt-3 text-sm">
                <strong>
                  {r.productName} · {r.quantity} {r.unit}
                </strong>
                {r.costAllocations?.length ? (
                  <Table
                    rows={r.costAllocations}
                    cols={[
                      ["Inventory lot ID", (a) => a.inventoryLotId],
                      ["Qty", (a) => a.quantityAllocated],
                      ["Unit cost", (a) => money(a.unitCost)],
                      ["Cost", (a) => money(a.totalCost)],
                    ]}
                  />
                ) : (
                  <p>No allocation data returned.</p>
                )}
              </div>
            ))}
          </details>
        </div>
      )}
    </Dialog>
  );
}
export default function Sales() {
  const location = useLocation();
  const [id, open] = useState(location.state?.saleId),
    [version, reload] = useState(0),
    [dates, apply] = useState({});
  function refresh() {
    reload((n) => n + 1);
  }
  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-center gap-3">
        <h1 className="mr-auto text-2xl font-bold">Sales history</h1>
        <button className={btn} onClick={refresh}>
          Refresh
        </button>
        <Link to="/sales/new" className={blue}>
          + New sale
        </Link>
      </div>
      <section className={box + " space-y-4"}>
        <form
          className="flex flex-wrap items-end gap-3"
          onSubmit={(e) => {
            e.preventDefault();
            const d = Object.fromEntries(
              [...new FormData(e.currentTarget)].filter(([, v]) => v),
            );
            if (d.fromDate && d.toDate && d.fromDate > d.toDate)
              return window.alert("Start date must precede or equal end date.");
            apply(d);
          }}
        >
          <Field label="From (Oman)" type="date" name="fromDate" />
          <Field label="To (Oman)" type="date" name="toDate" />
          <button className={btn}>Apply dates</button>
          <button type="reset" className={link} onClick={() => apply({})}>
            Reset dates
          </button>
        </form>
        <p className="text-xs text-muted">Search by invoice number or notes</p>
        <List
          key={JSON.stringify(dates)}
          path={sales}
          version={version}
          filters={dates}
          render={(rows) => (
            <Table
              rows={rows}
              cols={[
                ["Invoice", (r) => <strong>{r.invoiceNumber}</strong>],
                ["Oman time", (r) => stamp(r.saleDate)],
                ["Customer", (r) => r.customerName || "Walk-in"],
                ["Total", (r) => money(r.grandTotal)],
                ["Paid", (r) => money(r.amountPaid)],
                ["Balance", (r) => money(r.balanceDue)],
                ["Status", (r) => status(r)],
                [
                  "Actions",
                  (r) => (
                    <button className={link} onClick={() => open(r.saleId)}>
                      View invoice
                    </button>
                  ),
                ],
              ]}
            />
          )}
        />
      </section>
      {id && <Invoice id={id} close={() => open(null)} refresh={refresh} />}
    </div>
  );
}
