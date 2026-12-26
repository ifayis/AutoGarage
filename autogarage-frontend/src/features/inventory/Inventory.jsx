import { Assignments } from "./Storage";
import { useState } from "react";
import { Link, useSearchParams } from "react-router-dom";
import { formatCurrency } from "../../utils/formatCurrency";
import {
  List,
  Table,
  Dialog,
  box,
  btn,
  blue,
  input,
  link,
} from "../buying/Shared";
const money = (n) => (Number.isFinite(n) ? formatCurrency(n) : "—");
function time(s) {
  if (!s) return "—";
  const date = new Date(/Z$|[+-]\d\d:\d\d$/i.test(s) ? s : s + "Z");
  return isNaN(+date)
    ? "—"
    : date.toLocaleString("en-GB", {
        timeZone: "Asia/Muscat",
        dateStyle: "medium",
        timeStyle: "short",
      });
}
function locationText(l) {
  if (!l) return "—";
  return (
    [
      l.roomName,
      l.locationCode,
      ...[
        ["Rack", l.rackNumber],
        ["Shelf", l.shelfNumber],
        ["Bin", l.binNumber],
      ]
        .filter(([, v]) => v != null && v !== "")
        .map(([k, v]) => k + " " + v),
    ]
      .filter(Boolean)
      .join(" · ") || "—"
  );
}
function name(r) {
  return (
    <div>
      <strong>{r.productName}</strong>
      <p className="text-xs text-muted">{r.productCode}</p>
    </div>
  );
}
const statuses = {
  InStock: "In stock",
  LowStock: "Low stock",
  OutOfStock: "Out of stock",
};
function badge(r) {
  const color = {
    InStock: "bg-green-50 text-green-800",
    LowStock: "bg-amber-50 text-amber-900",
    OutOfStock: "bg-red-50 text-red-800",
  };
  return (
    <span
      className={
        "rounded-full px-2 py-1 text-xs font-semibold " +
        (color[r.stockStatus] || "")
      }
    >
      {statuses[r.stockStatus] || r.stockStatus || "Unknown"}
    </span>
  );
}
function history(r) {
  return (
    "/stock-movements?" +
    new URLSearchParams({ productId: r.productId, code: r.productCode })
  );
}
function Info({ row: r, close, movement, changed }) {
  const details = movement
    ? [
        ["Movement", r.movementType],
        ["Lot", r.lotNumber],
        ["Received", r.quantityIn],
        ["Issued", r.quantityOut],
        ["Unit cost", money(r.unitCost)],
        ["Oman time", time(r.movementDate)],
        ["Reference", r.referenceType],
        ["Reference ID", r.referenceId],
        ["Notes", r.notes],
      ]
    : [
        ["Available", r.availableStock],
        ["Unit", r.unit],
        ["Minimum stock", r.minimumStock],
        ["Restock level", r.restockLevel],
        ["Selling price", money(r.sellingPrice)],
        ["Inventory value", money(r.inventoryValue)],
        ["Last movement (Oman)", time(r.lastMovementAt)],
        ["Category", r.categoryName],
      ];
  return (
    <Dialog title={r.productName + " · " + r.productCode} close={close}>
      <dl className="grid grid-cols-2 gap-4 rounded-xl bg-slate-50 p-4 text-sm">
        {details.map(([k, v]) => (
          <div key={k}>
            <dt className="text-muted">{k}</dt>
            <dd className="font-semibold break-words">{v ?? "—"}</dd>
          </div>
        ))}
      </dl>
      {!movement && <Assignments product={r} changed={changed} />}
      {!movement && (
        <Link className={blue} to={history(r)}>
          View movements
        </Link>
      )}
      {movement && r.referenceType === "Purchase" && r.referenceId && (
        <Link
          className={blue + " mt-5"}
          state={{ purchaseId: r.referenceId }}
          to="/purchases"
        >
          Open purchase
        </Link>
      )}
    </Dialog>
  );
}
export default function Inventory({ mode }) {
  const [params] = useSearchParams();
  const movement = mode === "movements",
    low = mode === "low";
  const [status, filter] = useState(""),
    [version, refresh] = useState(0),
    [row, open] = useState(null);
  const id = movement ? params.get("productId") : null;
  const filters = movement
    ? id
      ? { productId: id }
      : {}
    : !low && status
      ? { stockStatus: status }
      : {};
  const path = movement
    ? "/v1/stock-movements"
    : "/v1/stock-balances" + (low ? "/low-stock" : "");
  const cols = [
    ["Product", name],
    ...(movement
      ? [
          ["Oman time", (r) => time(r.movementDate)],
          [
            "Movement",
            (r) => r.movementType?.replace(/([a-z])([A-Z])/g, "$1 $2"),
          ],
          ["Lot", (r) => r.lotNumber],
          [
            "In",
            (r) => (
              <span className="text-green-700">{r.quantityIn ?? "—"}</span>
            ),
          ],
          [
            "Out",
            (r) => <span className="text-red-700">{r.quantityOut ?? "—"}</span>,
          ],
          ["Unit cost", (r) => money(r.unitCost)],
        ]
      : [
          [
            "Available",
            (r) =>
              r.availableStock == null
                ? "—"
                : r.availableStock + " " + (r.unit || ""),
          ],
          ["Minimum", (r) => r.minimumStock],
          ["Restock", (r) => r.restockLevel],
          ["Primary location", (r) => locationText(r.primaryLocation)],
          ["Value", (r) => money(r.inventoryValue)],
          ["Status", badge],
        ]),
    [
      "Actions",
      (r) => (
        <button className={link} onClick={() => open(r)}>
          Details
        </button>
      ),
    ],
  ];
  return (
    <div className="space-y-5">
      <div className="flex justify-between items-center">
        <h1 className="text-2xl font-bold">
          {movement ? "Stock movements" : low ? "Low stock" : "Stock balances"}
        </h1>
        <button className={btn} onClick={() => refresh((n) => n + 1)}>
          Refresh
        </button>
      </div>
      <nav className="flex flex-wrap gap-2">
        {[
          ["balances", "/stock-balances", "All stock"],
          ["low", "/low-stock", "Low stock"],
          ["movements", "/stock-movements", "Movements"],
          ["rooms", "/store-rooms", "Store rooms"],
          ["locations", "/store-room-locations", "Locations"],
        ].map(([k, url, label]) => (
          <Link key={k} className={mode === k ? blue : btn} to={url}>
            {label}
          </Link>
        ))}
      </nav>
      <section className={box + " space-y-4"}>
        {!movement && !low && (
          <div className="max-w-xs">
            <select
              aria-label="Stock status"
              className={input}
              value={status}
              onChange={(e) => filter(e.target.value)}
            >
              <option value="">All statuses</option>
              {Object.entries(statuses).map(([k, v]) => (
                <option key={k} value={k}>
                  {v}
                </option>
              ))}
            </select>
          </div>
        )}
        {id && (
          <p className="text-sm">
            Product · {params.get("code") || id}{" "}
            <Link className={link} to="/stock-movements">
              Clear product filter
            </Link>
          </p>
        )}
        <List
          key={JSON.stringify([path, filters])}
          path={path}
          filters={filters}
          version={version}
          render={(rows) => <Table rows={rows} cols={cols} />}
        />
      </section>
      {row && (
        <Info
          changed={() => refresh((n) => n + 1)}
          row={row}
          close={() => open(null)}
          movement={movement}
        />
      )}
    </div>
  );
}
