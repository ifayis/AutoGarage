import { useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import api from "../../services/api";
import { formatCurrency as money } from "../../utils/formatCurrency";
import {
  Dialog,
  Field,
  List,
  Alert,
  blue,
  btn,
  box,
  link,
  problem,
} from "./Shared";
import { calculate, localTime } from "./amounts";

export default function NewPurchase() {
  const go = useNavigate();
  const [supplier, setSupplier] = useState(null),
    [lines, setLines] = useState([]),
    [picker, pick] = useState("");
  const [date, setDate] = useState(() => localTime()),
    [discount, rebate] = useState("0");
  const [busy, setBusy] = useState(false),
    [error, warn] = useState(""),
    [locked, lock] = useState(false);
  let quote, invalid;
  try {
    quote = calculate(lines, discount);
  } catch (e) {
    invalid = e.message;
  }
  function choose(r) {
    if (picker === "supplier") setSupplier(r);
    else if (lines.some((l) => l.productId === r.productId)) {
      warn("Already added. Change the quantity on the existing line.");
      pick("");
      return;
    } else
      setLines([
        ...lines,
        { ...r, qty: "1", cost: "", rate: r.vatApplicable ? "" : "0" },
      ]);
    warn("");
    pick("");
  }
  async function submit(e) {
    e.preventDefault();
    if (busy || locked || !supplier || !quote || !lines.length) return;
    const when = new Date(date + ":00+04:00");
    if (!Number.isFinite(+when) || when > Date.now())
      return warn("Choose a valid Oman date and time up to now.");
    if (
      !window.confirm(
        "Receive stock from " +
          supplier.companyName +
          " for an estimated " +
          money(quote.total) +
          "? This updates inventory.",
      )
    )
      return;
    const notes = e.currentTarget.elements.notes.value.trim() || null;
    setBusy(true);
    warn("");
    try {
      const { data } = await api.post("/purchases", {
        supplierId: supplier.supplierId,
        purchaseDate: when.toISOString(),
        discountAmount: quote.discountAmount,
        items: quote.items,
        notes,
      });
      if (!data?.purchaseId)
        throw Error(
          "Missing purchase ID. Check purchase history before retrying.",
        );
      go("/purchases", {
        replace: true,
        state: { purchaseId: data.purchaseId },
      });
    } catch (err) {
      warn(problem(err));
      lock(
        !err.response ||
          err.response.status >= 500 ||
          err.response.status === 408,
      );
      setBusy(false);
    }
  }
  return (
    <div className="space-y-5">
      <div className="flex justify-between items-center">
        <h1 className="text-2xl font-bold">New purchase</h1>
        <Link className={link} to="/purchases">
          Purchase history
        </Link>
      </div>
      <form onSubmit={submit}>
        <fieldset className="space-y-5" disabled={busy || locked}>
          <section className={box + " grid gap-4 sm:grid-cols-2"}>
            <Field label="Supplier">
              <button
                type="button"
                className={btn + " w-full justify-start"}
                onClick={() => pick("supplier")}
              >
                {supplier?.companyName || "Choose supplier"}
              </button>
            </Field>
            <Field
              label="Purchase time (Oman)"
              type="datetime-local"
              required
              value={date}
              onChange={(e) => setDate(e.target.value)}
            />
          </section>
          <section className={box + " space-y-4"}>
            <div className="flex justify-between items-center">
              <h2 className="font-semibold">Items received</h2>
              <button
                className={btn}
                type="button"
                onClick={() => pick("product")}
              >
                + Add product
              </button>
            </div>
            {!lines.length && (
              <p className="text-sm text-muted">
                Add a product and enter its purchase cost per unit.
              </p>
            )}
            {lines.map((l, i) => (
              <div
                key={l.productId}
                className="grid grid-cols-2 gap-3 border-t border-border pt-4 items-end lg:grid-cols-6"
              >
                <div className="col-span-2">
                  <strong>{l.productName}</strong>
                  <p className="text-sm text-muted">
                    {l.productCode} · {l.unit}
                  </p>
                </div>
                {[
                  ["qty", "Quantity"],
                  ["cost", "Unit cost (OMR)"],
                  ["rate", "VAT (%)"],
                ].map(([key, label]) => (
                  <Field
                    key={key}
                    label={label}
                    required
                    inputMode={key === "qty" ? "numeric" : "decimal"}
                    disabled={key === "rate" && !l.vatApplicable}
                    value={l[key]}
                    onChange={(e) =>
                      setLines(
                        lines.map((r, j) =>
                          j === i ? { ...r, [key]: e.target.value } : r,
                        ),
                      )
                    }
                  />
                ))}
                <button
                  type="button"
                  className={btn + " text-red-700"}
                  onClick={() => setLines(lines.filter((r) => r !== l))}
                >
                  Remove
                </button>
              </div>
            ))}
          </section>
          <section className={box + " grid gap-5 md:grid-cols-2"}>
            <div className="space-y-3">
              <Field
                label="Discount (OMR)"
                required
                inputMode="decimal"
                value={discount}
                onChange={(e) => rebate(e.target.value)}
              />
              <Field label="Notes" name="notes" maxLength={1000} />
            </div>
            <div className="space-y-2 rounded-lg bg-slate-50 p-4 text-sm tabular-nums">
              {quote ? (
                <>
                  {[
                    ["Subtotal", quote.subtotal],
                    ["VAT before discount", quote.vat],
                    ["Discount", quote.discountAmount],
                    ["Estimated total", quote.total],
                  ].map(([label, n]) => (
                    <div
                      key={label}
                      className="flex justify-between last:font-bold"
                    >
                      <span>{label}</span>
                      {money(n)}
                    </div>
                  ))}
                </>
              ) : (
                invalid
              )}
            </div>
          </section>
          <Alert text={error} />
          <div className="flex justify-end">
            <button
              className={blue}
              disabled={!quote || !supplier || !lines.length}
            >
              {busy ? "Receiving…" : "Receive stock"}
            </button>
          </div>
        </fieldset>
      </form>
      {picker && (
        <Dialog title={"Choose " + picker} close={() => pick("")}>
          <List path={"/" + picker + "s"} select={choose} />
        </Dialog>
      )}
    </div>
  );
}
