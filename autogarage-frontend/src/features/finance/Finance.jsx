import { useState } from "react";
import { Link } from "react-router-dom";
import api from "../../services/api";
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
} from "../buying/Shared";
import { reports, label, format, filtersFor } from "./model";
import Expenses from "./Expenses";

export const financePages = [
  ["finance", "Overview"],
  ["expenses", "Expenses"],
  ["expense-categories", "Expense categories"],
  ["receivables", "Receivables"],
  ["payables", "Payables"],
  ["reports", "Reports"],
];
function visible(k, v) {
  return (
    !/Id$|^currencyCode$|^generatedAtUtc$|^fromDate$|^toDate$/.test(k) &&
    (v == null || typeof v !== "object")
  );
}
function Rows({ rows }) {
  if (!rows.length)
    return <p className="py-4 text-muted">No matching records.</p>;
  const keys = Object.keys(rows[0]).filter((k) => visible(k, rows[0][k]));
  return (
    <Table
      rows={rows}
      cols={keys.map((k) => [
        label(k),
        (r) =>
          format(
            k === "totalSales" && "totalInvoices" in r ? "grandTotal" : k,
            r[k],
          ),
      ])}
    />
  );
}
function Figures({ data }) {
  if (!data || typeof data !== "object")
    return <Alert text="Summary unavailable." />;
  const fields = Object.entries(data);
  return (
    <div className="space-y-4">
      {data.isPurchaseVATRecoveryVerified === false && (
        <p className="rounded-lg bg-amber-50 p-3 text-sm text-amber-900">
          Purchase VAT recovery is unverified. Estimated VAT may change.
        </p>
      )}
      <dl className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
        {fields
          .filter(([k, v]) => visible(k, v))
          .map(([k, v]) => (
            <div key={k} className="rounded-lg bg-slate-50 p-4">
              <dt className="text-xs text-muted">{label(k)}</dt>
              <dd className="mt-1 font-semibold tabular-nums">
                {format(k, v)}
              </dd>
            </div>
          ))}
      </dl>
      {fields
        .filter(([, v]) => v && typeof v === "object")
        .map(([k, v]) => (
          <section key={k} className="space-y-3">
            <h3 className="font-semibold">{label(k)}</h3>
            {Array.isArray(v) ? <Rows rows={v} /> : <Figures data={v} />}
          </section>
        ))}
    </div>
  );
}
function Result({ data, paginated, page, move }) {
  if (!paginated) return <Figures data={data} />;
  if (
    !Array.isArray(data?.items) ||
    !Number.isFinite(data.totalCount) ||
    !data.pageSize
  )
    return <Alert text="Unexpected report format." />;
  return (
    <div className="space-y-4">
      {data.summary && (
        <details>
          <summary className={link + " cursor-pointer mb-3"}>
            Report summary
          </summary>
          <Figures data={data.summary} />
        </details>
      )}
      <Rows rows={data.items} />
      <div className="flex items-center justify-between text-sm">
        <button
          className={btn}
          disabled={page <= 1}
          onClick={() => move(page - 1)}
        >
          Previous
        </button>
        {data.totalCount} records · Page {page}
        <button
          className={btn}
          disabled={page * data.pageSize >= data.totalCount}
          onClick={() => move(page + 1)}
        >
          Next
        </button>
      </div>
    </div>
  );
}
function Export({ kind, params }) {
  const [busy, set] = useState(false),
    [error, warn] = useState("");
  async function download(format) {
    if (busy) return;
    set(true);
    warn("");
    try {
      const { data } = await api.get("/v1/reports/export/" + kind, {
        params: { ...params, format },
        responseType: "blob",
        timeout: 90000,
      });
      if (!(data instanceof Blob) || !data.size || /json|html/i.test(data.type))
        throw Error();
      if (format === "xlsx" && (await data.slice(0, 2).text()) !== "PK")
        throw Error();
      const a = document.createElement("a");
      a.href = URL.createObjectURL(data);
      a.download =
        "AutoGarage-" + kind + "-" + localTime().slice(0, 10) + "." + format;
      a.click();
      setTimeout(() => URL.revokeObjectURL(a.href), 30000);
    } catch (e) {
      warn(
        "Export failed. Check the date range and API response. " +
          (e.response?.status || ""),
      );
    } finally {
      set(false);
    }
  }
  return (
    <div className="flex flex-wrap gap-2 items-center">
      <button className={btn} disabled={busy} onClick={() => download("xlsx")}>
        Excel
      </button>
      <button className={btn} disabled={busy} onClick={() => download("csv")}>
        CSV
      </button>
      <Alert text={error} />
    </div>
  );
}
function Analytics({ report, kind }) {
  const today = localTime().slice(0, 10);
  const [dates, range] = useState({
      fromDate: today.slice(0, 8) + "01",
      toDate: today,
    }),
    [term, search] = useState(""),
    [page, move] = useState(1),
    [version, reload] = useState(0);
  const params = filtersFor(kind, dates, term);
  const paginated =
    report && !["profit-loss", "cash-flow", "vat"].includes(kind);
  const query = {
    ...params,
    ...(paginated ? { page, pageSize: 12 } : {}),
    ...(kind === "profit-trend" ? { groupBy: "Daily" } : {}),
  };
  const { data, error } = useRead(
    "/v1/" +
      (report ? "reports" : "finance") +
      "/" +
      kind +
      "?" +
      new URLSearchParams(query) +
      "#" +
      version,
  );
  function apply(e) {
    e.preventDefault();
    const f = new FormData(e.currentTarget);
    if (params.fromDate) {
      if (f.get("start") > f.get("end"))
        return window.alert("Choose an end date on or after the start date.");
      range({ fromDate: f.get("start"), toDate: f.get("end") });
    }
    search(f.get("term")?.trim() || "");
    move(1);
    reload((v) => v + 1);
  }
  return (
    <div className="space-y-4">
      <form className="flex flex-wrap items-end gap-3" onSubmit={apply}>
        {params.fromDate && (
          <>
            <Field
              label="From"
              type="date"
              name="start"
              required
              defaultValue={dates.fromDate}
            />
            <Field
              label="To"
              type="date"
              name="end"
              required
              defaultValue={dates.toDate}
            />
          </>
        )}
        {paginated && <Field label="Search" name="term" type="search" />}
        <button className={blue}>Apply / refresh</button>
      </form>
      <div className="flex flex-wrap gap-3 items-center justify-between">
        <p className="text-sm text-muted">
          {params.fromDate
            ? dates.fromDate + " – " + dates.toDate + " · Oman time"
            : "Current position"}
          {term && " · " + term}
          {params.outstandingOnly && " · Outstanding only"}
        </p>
        {report && data && !error && (
          <Export key={JSON.stringify(params)} kind={kind} params={params} />
        )}
      </div>
      {error ? (
        <Alert text={error} />
      ) : !data ? (
        "Loading…"
      ) : (
        <Result data={data} paginated={paginated} page={page} move={move} />
      )}
    </div>
  );
}
function Analysis({ report, route }) {
  const kinds = report
    ? reports
    : [
        "summary",
        "profit-loss",
        "cash-flow",
        "vat-summary",
        "financial-position",
        "profit-trend",
      ];
  const [kind, choose] = useState(
    kinds.find((k) => route.endsWith("/" + k)) || kinds[0],
  );
  return (
    <section className={box + " min-w-0 space-y-5"}>
      <select
        className={input + " max-w-sm"}
        aria-label="Report type"
        value={kind}
        onChange={(e) => choose(e.target.value)}
      >
        {kinds.map((k) => (
          <option key={k} value={k}>
            {label(k)}
          </option>
        ))}
      </select>
      <Analytics key={kind} kind={kind} report={report} />
    </section>
  );
}
function Ledger({ pay }) {
  const base = pay ? "/v1/payables" : "/v1/receivables";
  const [all, toggle] = useState(false),
    [party, open] = useState(null),
    [v, reload] = useState(0);
  const { data, error } = useRead(base + "/summary#" + v);
  return (
    <div className="space-y-4">
      <section className={box}>
        <div className="flex justify-between mb-4">
          <h2 className="font-semibold">Current balances</h2>
          <button className={btn} onClick={() => reload(v + 1)}>
            Refresh
          </button>
        </div>
        {error ? (
          <Alert text={error} />
        ) : data ? (
          <Figures data={data} />
        ) : (
          "Loading…"
        )}
      </section>
      <section className={box + " space-y-4"}>
        <div className="flex gap-4 text-sm">
          <label>
            <input
              type="checkbox"
              checked={!all}
              onChange={() => toggle(!all)}
            />{" "}
            Outstanding only
          </label>
          {!pay && (
            <button
              className={link}
              onClick={() =>
                open({ name: "Unassigned invoices", url: base + "/unassigned" })
              }
            >
              Unassigned invoices
            </button>
          )}
        </div>
        <List
          key={String(all)}
          path={base}
          filters={{ outstandingOnly: !all }}
          version={v}
          render={(rows) => (
            <Table
              rows={rows}
              cols={[
                [
                  pay ? "Supplier" : "Customer",
                  (r) => (pay ? r.companyName : r.customerName),
                ],
                [
                  "Total",
                  (r) =>
                    format(
                      "grandTotal",
                      pay ? r.totalPurchaseAmount : r.totalSales,
                    ),
                ],
                ["Paid", (r) => format("totalPaid", r.totalPaid)],
                [
                  "Outstanding",
                  (r) => format("balanceDue", r.outstandingBalance),
                ],
                [
                  "Actions",
                  (r) => (
                    <button
                      className={link}
                      onClick={() =>
                        open({
                          name: pay ? r.companyName : r.customerName,
                          url:
                            base +
                            "/" +
                            (pay
                              ? r.supplierId + "/purchases"
                              : r.customerId + "/invoices"),
                        })
                      }
                    >
                      View records
                    </button>
                  ),
                ],
              ]}
            />
          )}
        />
      </section>
      {party && (
        <Dialog title={party.name} close={() => open(null)}>
          <Bills path={party.url} pay={pay} />
        </Dialog>
      )}
    </div>
  );
}
function Bills({ path, pay }) {
  const [p, set] = useState(1);
  const { data, error } = useRead(path + "?page=" + p + "&pageSize=10");
  if (error) return <Alert text={error} />;
  if (!data) return "Loading…";
  if (!Array.isArray(data.items))
    return <Alert text="Unexpected account format." />;
  return (
    <>
      <Table
        rows={data.items}
        cols={[
          [
            "Reference",
            (r) => (
              <Link
                className={link}
                to={pay ? "/purchases" : "/sales"}
                state={
                  pay ? { purchaseId: r.purchaseId } : { saleId: r.saleId }
                }
              >
                {pay ? r.purchaseNumber : r.invoiceNumber}
              </Link>
            ),
          ],
          ["Total", (r) => format("grandTotal", r.grandTotal)],
          ["Paid", (r) => format("amountPaid", r.amountPaid)],
          ["Due", (r) => format("balanceDue", r.balanceDue)],
        ]}
      />
      <div className="mt-4 flex justify-between">
        <button className={btn} disabled={p === 1} onClick={() => set(p - 1)}>
          Previous
        </button>
        {data.totalCount} records
        <button
          className={btn}
          disabled={p * data.pageSize >= data.totalCount}
          onClick={() => set(p + 1)}
        >
          Next
        </button>
      </div>
    </>
  );
}
export default function Finance({ section, route }) {
  return (
    <div className="min-w-0 space-y-5">
      <h1 className="text-2xl font-bold">
        {section === "finance" ? "Finance" : label(section)}
      </h1>
      <nav className="flex flex-wrap gap-2">
        {financePages.map(([k, title]) => (
          <Link key={k} className={k === section ? blue : btn} to={"/" + k}>
            {title}
          </Link>
        ))}
      </nav>
      {section.startsWith("expense") ? (
        <Expenses category={section === "expense-categories"} />
      ) : ["payables", "receivables"].includes(section) ? (
        <Ledger pay={section === "payables"} />
      ) : (
        <Analysis report={section === "reports"} route={route} />
      )}
    </div>
  );
}
