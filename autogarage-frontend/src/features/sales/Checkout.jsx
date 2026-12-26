import { useState, useRef } from "react";
import { Link, useNavigate } from "react-router-dom";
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
  useRead,
  problem,
} from "../buying/Shared";
import { sales, quote, integer, exact } from "./billing";

export default function Checkout() {
  const go = useNavigate(),
    scan = useRef(null),
    pending = useRef(false);
  const [customer, select] = useState(null),
    [lines, update] = useState([]),
    [picker, pick] = useState(""),
    [discount, rebate] = useState("0"),
    [labour, charge] = useState("0"),
    [notes, note] = useState(""),
    [busy, set] = useState(false),
    [locked, lock] = useState(false),
    [error, warn] = useState(""),
    [version, reload] = useState(0);
  const day = localTime().slice(0, 10);
  const vat = useRead("/v1/settings/vat?effectiveDate=" + day + "#" + version);
  const rate = vat.data?.effectiveVatRate;
  let bill, invalid;
  if (lines.length && Number.isFinite(rate)) {
    try {
      bill = quote(lines, discount, labour, rate);
    } catch (e) {
      invalid = e.message;
    }
  }
  function add(p) {
    pick("");
    warn("");
    try {
      if (!p.productId || !p.isActive || p.isDeleted)
        throw Error("Choose an active product.");
      const old = lines.find((l) => l.productId === p.productId);
      const qty = old ? integer(old.qty) + 1 : 1;
      if (!Number.isFinite(p.availableStock) || qty > p.availableStock)
        throw Error("Insufficient stock for " + p.productCode + ".");
      update([
        ...(old
          ? lines.map((l) => (l === old ? { ...p, qty } : l))
          : [...lines, { ...p, qty }]),
      ]);
      scan.current.value = "";
    } catch (e) {
      warn(e.message);
    }
  }
  async function lookup(e) {
    e.preventDefault();
    const code = scan.current.value.trim();
    if (!code || pending.current || locked) return;
    pending.current = true;
    set(true);
    warn("");
    try {
      const r = await api.get("/products", {
        params: { search: code, pageSize: 50, page: 1 },
      });
      add(exact(r.data, code));
    } catch (e) {
      warn(e.isAxiosError ? "Lookup failed. Check the connection." : e.message);
    } finally {
      set(false);
      pending.current = false;
      requestAnimationFrame(() => scan.current?.focus());
    }
  }
  async function submit() {
    if (pending.current || locked || !bill) return;
    if (
      !window.confirm(
        "Create sale for " +
          money(bill.total) +
          " and deduct stock? Payment is recorded separately.",
      )
    )
      return;
    pending.current = true;
    set(true);
    warn("");
    let posting = false;
    try {
      const fresh = [];
      for (const item of lines) {
        const { data } = await api.get("/products/" + item.productId);
        if (
          data?.productId !== item.productId ||
          !data.isActive ||
          data.isDeleted
        )
          throw Error(
            "Product no longer available. Remove it and review the sale.",
          );
        fresh.push({ ...data, qty: item.qty });
      }
      update(fresh);
      const { data: settings } = await api.get("/v1/settings/vat", {
        params: { effectiveDate: localTime().slice(0, 10) },
      });
      if (
        settings?.effectiveVatRate !== rate ||
        fresh.some(
          (p, i) =>
            p.sellingPrice !== lines[i].sellingPrice ||
            p.vatApplicable !== lines[i].vatApplicable,
        )
      ) {
        reload((n) => n + 1);
        throw Error(
          "Pricing or VAT changed. Review the updated amounts before continuing.",
        );
      }
      const { items, discountAmount, labourCharge } = quote(
        fresh,
        discount,
        labour,
        rate,
      );
      posting = true;
      const { data } = await api.post(sales, {
        customerId: customer?.customerId ?? null,
        items,
        discountAmount,
        labourCharge,
        notes: notes.trim() || null,
      });
      if (!data?.saleId) throw Error("Missing sale ID.");
      go("/sales", { replace: true, state: { saleId: data.saleId } });
    } catch (e) {
      const unknown =
        posting &&
        (!e.response || e.response.status >= 500 || e.response.status === 408);
      lock(unknown);
      warn(
        unknown
          ? "Sale result uncertain. Open Sales history and check before trying again."
          : e.response?.data?.error || problem(e),
      );
    } finally {
      set(false);
      pending.current = false;
    }
  }
  return (
    <div className="space-y-5">
      <div className="flex justify-between items-center">
        <h1 className="text-2xl font-bold">New sale</h1>
        <Link className={link} to="/sales">
          Sales history
        </Link>
      </div>
      <Alert text={error} />
      <fieldset
        disabled={busy || locked}
        className="grid min-w-0 items-start gap-5 xl:grid-cols-[minmax(0,1fr)_340px]"
      >
        <section className={box + " min-w-0 space-y-5"}>
          <form onSubmit={lookup} className="flex flex-wrap gap-2">
            <input
              ref={scan}
              aria-label="Barcode or product code"
              autoComplete="off"
              placeholder="Scan barcode or type product code"
              className="min-w-40 flex-1 rounded-lg border border-border px-3 py-2 text-sm"
              maxLength={150}
            />
            <button className={blue}>Add</button>
            <button
              type="button"
              className={btn}
              onClick={() => pick("products")}
            >
              Find product
            </button>
          </form>
          {lines.length ? (
            <Table
              rows={lines}
              cols={[
                [
                  "Product",
                  (r) => (
                    <div>
                      <strong>{r.productName}</strong>
                      <p className="text-xs text-muted">
                        {r.productCode} · {r.availableStock} {r.unit} available
                      </p>
                    </div>
                  ),
                ],
                ["Unit price", (r) => money(r.sellingPrice)],
                [
                  "Qty",
                  (r) => (
                    <input
                      className="w-20 rounded-lg border border-border p-2"
                      aria-label={"Quantity " + r.productCode}
                      inputMode="numeric"
                      value={r.qty}
                      onChange={(e) => {
                        warn("");
                        update(
                          lines.map((l) =>
                            l === r ? { ...l, qty: e.target.value } : l,
                          ),
                        );
                      }}
                    />
                  ),
                ],
                [
                  "Line total",
                  (r) => (bill ? money(bill.rows[lines.indexOf(r)]) : "—"),
                ],
                [
                  "",
                  (r) => (
                    <button
                      className="text-red-700"
                      onClick={() => {
                        warn("");
                        update(lines.filter((l) => l !== r));
                      }}
                    >
                      Remove
                    </button>
                  ),
                ],
              ]}
            />
          ) : (
            <div className="rounded-lg bg-slate-50 p-10 text-center text-sm text-muted">
              Add a product to begin the invoice.
            </div>
          )}
          <Alert text={invalid} />
          <Field
            label="Invoice notes"
            maxLength={1000}
            value={notes}
            onChange={(e) => note(e.target.value)}
          />
        </section>
        <aside className={box + " space-y-4"}>
          <h2 className="font-semibold">Sale summary</h2>
          <div className="flex gap-2 items-center">
            <button
              className={btn + " flex-1"}
              onClick={() => pick("customers")}
            >
              {customer?.customerName || "Walk-in · Choose customer"}
            </button>
            {customer && (
              <button className={link} onClick={() => select(null)}>
                Clear
              </button>
            )}
          </div>
          <div className="grid grid-cols-2 gap-3">
            <Field
              label="Discount (OMR)"
              value={discount}
              inputMode="decimal"
              onChange={(e) => rebate(e.target.value)}
            />
            <Field
              label="Labour (OMR)"
              value={labour}
              inputMode="decimal"
              onChange={(e) => charge(e.target.value)}
            />
          </div>
          {!Number.isFinite(rate) &&
            (vat.error || vat.data ? (
              <button className={btn} onClick={() => reload((v) => v + 1)}>
                VAT unavailable · Retry
              </button>
            ) : (
              <p>Loading VAT…</p>
            ))}
          {[
            ["Products", bill?.subtotal],
            ["VAT", bill?.vat],
            ["Estimated total", bill?.total],
          ].map(([k, n]) => (
            <div
              key={k}
              className="flex justify-between border-t border-border pt-3 text-sm tabular-nums"
            >
              <span>{k}</span>
              <strong>{n == null ? "—" : money(n)}</strong>
            </div>
          ))}
          <button
            className={blue + " w-full"}
            disabled={!bill || busy || locked}
            onClick={submit}
          >
            {busy ? "Checking…" : "Create sale"}
          </button>
          <p className="text-xs text-muted">
            Record payment on the saved invoice.
          </p>
        </aside>
      </fieldset>
      {picker && (
        <Dialog
          title={picker === "products" ? "Find product" : "Choose customer"}
          close={() => pick("")}
        >
          <List
            path={picker === "products" ? "/products" : "/v1/customers"}
            render={(rows) => (
              <Table
                rows={rows}
                cols={
                  picker === "products"
                    ? [
                        ["Product", (r) => r.productName],
                        ["Code", (r) => r.productCode],
                        ["Stock", (r) => r.availableStock],
                        ["Price", (r) => money(r.sellingPrice)],
                        [
                          "",
                          (r) => (
                            <button
                              className={link}
                              disabled={!r.isActive || !(r.availableStock > 0)}
                              onClick={() => add(r)}
                            >
                              Add
                            </button>
                          ),
                        ],
                      ]
                    : [
                        ["Customer", (r) => r.customerName],
                        ["Mobile", (r) => r.mobileNumber],
                        [
                          "",
                          (r) => (
                            <button
                              className={link}
                              disabled={!r.isActive || r.isDeleted}
                              onClick={() => {
                                select(r);
                                pick("");
                              }}
                            >
                              Select
                            </button>
                          ),
                        ],
                      ]
                }
              />
            )}
          />
        </Dialog>
      )}
    </div>
  );
}
