import { useState, useEffect } from "react";
import { Link } from "react-router-dom";
import { RefreshCw, Plus, ShoppingBag, Package, Users } from "lucide-react";
import api from "../../services/api";
import { formatCurrency as money } from "../../utils/formatCurrency";
import { queries, rangeFor } from "./dashboardData";

function useDashboard(range) {
  const [data, set] = useState({});
  useEffect(() => {
    const c = new AbortController();
    const queue = queries(range).values();
    async function load() {
      for (const [name, params] of queue) {
        if (c.signal.aborted) return;
        try {
          const result = await api.get("/v1/dashboard/" + name, {
            params,
            signal: c.signal,
          });
          if (c.signal.aborted) return;
          set((prev) => ({
            ...(prev.range === range ? prev : {}),
            range,
            [name]: { body: result.data },
          }));
        } catch (e) {
          if (c.signal.aborted || e.response?.status === 401) return;
          const error = e.response?.status
            ? "HTTP " + e.response.status
            : "Connection error";
          set((prev) => ({
            ...(prev.range === range ? prev : {}),
            range,
            [name]: { error },
          }));
        }
      }
    }
    Promise.resolve().then(() => Promise.all([load(), load()]));
    return () => c.abort();
  }, [range]);
  return data.range === range ? data : {};
}
function Panel({ title, subtitle, result, children }) {
  return (
    <section className="min-w-0 rounded-xl border border-border bg-white p-5 shadow-card">
      <h2 className="font-semibold text-heading">{title}</h2>
      <p className="mb-4 mt-1 text-xs text-muted">{subtitle}</p>
      {!result ? (
        <p className="text-sm text-muted">Loading…</p>
      ) : result.error ? (
        <p role="alert" className="text-sm text-danger">
          {result.error} · Select Refresh to retry.
        </p>
      ) : (
        children(result.body)
      )}
    </section>
  );
}
function Table({ rows, columns }) {
  if (!Array.isArray(rows)) return <p>Unexpected response format.</p>;
  if (!rows.length)
    return <p className="text-sm text-muted">No records to display.</p>;
  return (
    <div className="overflow-x-auto">
      <table className="w-full whitespace-nowrap text-left text-sm">
        <thead className="bg-slate-50 text-xs text-muted">
          <tr>
            {columns.map(([label]) => (
              <th className="p-3 font-medium last:text-right" key={label}>
                {label}
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {rows.map((r, i) => (
            <tr key={i} className="border-b border-border last:border-0">
              {columns.map(([label, get]) => (
                <td
                  className="px-3 py-3 tabular-nums last:text-right"
                  key={label}
                >
                  {get(r) ?? "—"}
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
function Figures({ items }) {
  return (
    <dl className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
      {items.map(([name, val]) => (
        <div key={name} className="rounded-lg bg-slate-50 p-4">
          <dt className="text-sm text-muted">{name}</dt>
          <dd className="mt-2 break-words text-xl font-semibold tabular-nums text-heading">
            {val ?? "—"}
          </dd>
        </div>
      ))}
    </dl>
  );
}
function Trend({ items }) {
  if (
    !Array.isArray(items) ||
    items.some(
      (i) =>
        !Number.isFinite(i.netSalesRevenue) ||
        !Number.isFinite(i.netOperatingProfit),
    )
  )
    return <p>Trend values unavailable.</p>;
  if (!items.length) return <p>No activity in this period.</p>;
  const values = items.flatMap((i) => [
    i.netSalesRevenue,
    i.netOperatingProfit,
  ]);
  const high = Math.max(0, ...values),
    low = Math.min(0, ...values);
  const y = (n) => (100 * (high - n)) / (high - low || 1);
  return (
    <>
      <div className="mb-4 flex flex-wrap gap-4 text-xs font-medium">
        <span className="text-blue-700">● Net sales</span>
        <span className="text-emerald-700">● Operating profit</span>
      </div>
      {high === low ? (
        <p>All reported values are zero.</p>
      ) : (
        <div aria-hidden="true">
          <div className="text-xs text-muted">{money(high)}</div>
          <div className="relative my-2 flex h-40 justify-around gap-1 border-y border-border bg-slate-50">
            <div
              className="absolute inset-x-0 border-t border-slate-400"
              style={{ top: y(0) + "%" }}
            />
            {items.map((i, index) => (
              <div
                key={index}
                className="relative flex max-w-16 flex-1 justify-center gap-px"
                title={
                  (i.label || i.periodStart) +
                  " · Sales " +
                  money(i.netSalesRevenue) +
                  " · Profit " +
                  money(i.netOperatingProfit)
                }
              >
                {[i.netSalesRevenue, i.netOperatingProfit].map((n, k) => (
                  <div
                    key={k}
                    className={
                      k
                        ? "relative w-2/5 bg-emerald-500"
                        : "relative w-2/5 bg-blue-600"
                    }
                    style={{
                      top: Math.min(y(n), y(0)) + "%",
                      height: Math.abs(y(n) - y(0)) + "%",
                    }}
                  />
                ))}
              </div>
            ))}
          </div>
          <div className="text-xs text-muted">{money(low)}</div>
          <div className="mt-1 flex justify-between text-xs text-muted">
            <span>{items[0].periodStart}</span>
            <span>{items.at(-1).periodEnd}</span>
          </div>
        </div>
      )}
      <details className="mt-4">
        <summary className="cursor-pointer text-sm text-primary-700">
          Daily figures
        </summary>
        <Table
          rows={items}
          columns={[
            ["Date", (r) => r.periodStart],
            ["Net sales", (r) => money(r.netSalesRevenue)],
            ["Operating profit", (r) => money(r.netOperatingProfit)],
          ]}
        />
      </details>
    </>
  );
}
const actions = [
  ["New sale", "/sales/new", Plus],
  ["New purchase", "/purchases/new", ShoppingBag],
  ["Products", "/products", Package],
  ["Customers", "/customers", Users],
];
const tables = [
  [
    "stock-alerts",
    "Stock alerts",
    "Current stock",
    [
      ["Product", (r) => r.productName],
      ["Status", (r) => r.stockStatus],
      ["Available", (r) => r.availableStock],
    ],
  ],
  [
    "top-products",
    "Top products",
    "Selected period · Ranked by quantity",
    [
      ["Product", (r) => r.productName],
      ["Sold", (r) => r.quantitySold],
      ["Net sales", (r) => money(r.netSalesRevenue)],
    ],
  ],
  [
    "recent-sales",
    "Recent sales",
    "Latest five across all dates",
    [
      ["Invoice", (r) => r.invoiceNumber],
      ["Customer", (r) => r.customerName],
      ["Total", (r) => money(r.grandTotal)],
    ],
  ],
  [
    "recent-purchases",
    "Recent purchases",
    "Latest five across all dates",
    [
      ["Purchase", (r) => r.purchaseNumber],
      ["Supplier", (r) => r.supplierName],
      ["Total", (r) => money(r.grandTotal)],
    ],
  ],
];
export default function DashboardPage() {
  const [days, choose] = useState(7);
  const [range, change] = useState(() => rangeFor(7));
  const data = useDashboard(range);
  function update(n) {
    choose(n);
    change(rangeFor(n));
  }
  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h2 className="text-2xl font-bold tracking-tight text-heading">
            Business overview
          </h2>
          <p className="mt-1 text-sm text-muted">
            {range.FromDate} – {range.ToDate} · Oman time
          </p>
        </div>
        <div className="flex gap-2 text-sm">
          <select
            aria-label="Reporting period"
            className="rounded-lg border border-border bg-white px-3"
            value={days}
            onChange={(e) => update(Number(e.target.value))}
          >
            <option value="1">Today</option>
            <option value="7">Last 7 days</option>
            <option value="30">Last 30 days</option>
          </select>
          <button
            onClick={() => update(days)}
            className="flex items-center gap-2 rounded-lg bg-primary-600 px-4 py-2.5 text-white hover:bg-primary-700"
          >
            <RefreshCw size={16} />
            Refresh
          </button>
        </div>
      </div>
      <div className="flex flex-wrap gap-2">
        {actions.map(([label, path, Icon]) => (
          <Link
            className="flex items-center gap-2 rounded-lg border border-border bg-white px-3 py-2 text-sm font-medium hover:text-primary-600"
            key={path}
            to={path}
          >
            <Icon size={16} className="text-primary-600" />
            {label}
          </Link>
        ))}
      </div>
      <Panel
        result={data.summary}
        title="Financial summary"
        subtitle="Selected period"
      >
        {(s) => (
          <Figures
            items={[
              ["Sales", money(s?.totalSalesAmount)],
              ["Purchases", money(s?.totalPurchaseAmount)],
              [
                "Operating expenses",
                money(s?.finance?.profitLoss?.operatingExpenses),
              ],
              [
                "Net operating profit",
                money(s?.finance?.profitLoss?.netOperatingProfit),
              ],
            ]}
          />
        )}
      </Panel>
      <Panel
        result={data.trends}
        title="Sales and profit"
        subtitle="Daily figures for the selected period"
      >
        {(d) => <Trend items={d?.items} />}
      </Panel>
      <Panel
        result={data["inventory-summary"]}
        title="Inventory"
        subtitle="Current stock across the shop"
      >
        {(s) => (
          <Figures
            items={[
              ["Active products", s?.totalActiveProducts],
              ["Low stock", s?.lowStockProducts],
              ["Out of stock", s?.outOfStockProducts],
              ["Inventory value", money(s?.inventoryValue)],
            ]}
          />
        )}
      </Panel>
      <div className="grid gap-5 xl:grid-cols-2">
        {tables.map(([key, title, subtitle, columns]) => (
          <Panel key={key} result={data[key]} title={title} subtitle={subtitle}>
            {(rows) => <Table rows={rows} columns={columns} />}
          </Panel>
        ))}
      </div>
      <Panel
        result={data["vehicle-count"]}
        title="Vehicles"
        subtitle="Current vehicle register and visits"
      >
        {(s) => (
          <Figures
            items={[
              ["Total vehicles", s?.totalVehicles],
              ["Active vehicles", s?.activeVehicles],
              ["Visits today", s?.totalVisitsToday],
              ["Visits this month", s?.totalVisitsThisMonth],
            ]}
          />
        )}
      </Panel>
    </div>
  );
}
