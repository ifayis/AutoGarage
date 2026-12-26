export function omanToday(now = new Date()) {
  const parts = new Intl.DateTimeFormat("en-GB", {
    timeZone: "Asia/Muscat",
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
  }).formatToParts(now);
  const date = Object.fromEntries(parts.map((p) => [p.type, p.value]));
  return [date.year, date.month, date.day].join("-");
}
export function rangeFor(days, now = new Date()) {
  const ToDate = omanToday(now);
  const date = new Date(ToDate + "T00:00:00Z");
  date.setUTCDate(date.getUTCDate() - days + 1);
  return { FromDate: date.toISOString().slice(0, 10), ToDate };
}
export function queries(range) {
  return [
    ["summary", range],
    ["inventory-summary", {}],
    ["trends", { ...range, groupBy: "Daily" }],
    ["stock-alerts", { limit: 5 }],
    ["top-products", { ...range, sortBy: "Quantity", limit: 5 }],
    ["recent-sales", { limit: 5 }],
    ["recent-purchases", { limit: 5 }],
    ["vehicle-count", {}],
  ];
}
