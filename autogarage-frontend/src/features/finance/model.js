const amounts = new Set(
  "amount amountpaid averagecostprice averageexpenseamount averageinvoicevalue averagepurchasevalue averagesellingprice balancedue confirmedrecoverableinputvat costofgoodssold currentinventoryvalue currentsellingprice customerpayments customerreceivables discountamount estimatedgrossprofit estimatednetvatifallpurchasevatrecoverable estimatedsellingvalue expenseamount expensepayments expensevat expensevatamount finalnetvat grandtotal grossprofit incomingstockvalue inventoryandreceivableslesspayables inventoryvalue labourcharge labourcharges netcashflow netmovementvalue netoperatingprofit netpurchaseamount netreceivablesposition netsalesrevenue nonrecoverableexpensevat nonrecoverablevatamount operatingexpenses outgoingstockvalue outputvat outstandingbalance overpaidamount purchasevat recognizedexpenseamount recoverableexpensevat recoverablepurchasevat recoverablevatamount salesdiscountamount salessubtotal salesvatamount sellingprice subtotal supplierpayments totalamount totalcurrentinventoryvalue totalestimatedgrossprofit totalestimatedsellingvalue totalexpenseamount totalincomingstockvalue totalinflow totalinventoryvalue totalnonrecoverablevatamount totaloutflow totaloutgoingstockvalue totaloutstandingbalance totalpaid totalpaidamount totalpayables totalpurchaseamount totalreceivables totalrecognizedexpenseamount totalrecordedinputvat totalrecoverablevatamount totalsalesamount totalsalesincludingvat totalvatamount unassignedoutstandingbalance unassignedreceivables unitcost vatamount vatbeforepurchaserecovery".split(
    " ",
  ),
);
import { units } from "../buying/amounts.js";
export const methods = ["Cash", "Card", "Bank Transfer", "Other"];
export const reports = [
  "sales",
  "purchases",
  "inventory",
  "stock-movements",
  "customers",
  "suppliers",
  "expenses",
  "product-performance",
  "profit-loss",
  "cash-flow",
  "vat",
  "receivables",
  "payables",
];
export function label(k) {
  return k
    .replace(/-/g, " ")
    .replace(/([a-z])([A-Z])/g, "$1 $2")
    .replace(/([A-Z]+)([A-Z][a-z])/g, "$1 $2")
    .replace(/^./, (x) => x.toUpperCase())
    .replace(/\bVat\b/g, "VAT");
}
export function format(k, v) {
  if (v == null || v === "") return "—";
  if (typeof v === "boolean") return v ? "Yes" : "No";
  if (typeof v === "number") {
    if (!Number.isFinite(v)) return "—";
    if (/(Margin|Rate)$/i.test(k)) return v + "%";
    if (amounts.has(k.toLowerCase()))
      return (
        "OMR " +
        v.toLocaleString("en-GB", {
          minimumFractionDigits: 3,
          maximumFractionDigits: 3,
        })
      );
    return v.toLocaleString("en-GB", { maximumFractionDigits: 3 });
  }
  return String(v).replace(/^(\d{4}-\d\d-\d\d)T00:00:00$/, "$1");
}
export function expenseTotals(amount, rate, recover) {
  const base = units(amount),
    pct = units(rate, 100000);
  if (base === 0) throw Error("Enter an amount greater than zero.");
  if (!/^\d+(\.\d{1,2})?$/.test(String(rate)))
    throw Error("VAT rate allows up to two decimals.");
  const tax = Number((BigInt(base) * BigInt(pct) + 50000n) / 100000n);
  const credit = units(recover);
  if (credit > tax) throw Error("Recoverable VAT exceeds the VAT amount.");
  if (!Number.isSafeInteger(base + tax)) throw Error("Total too large.");
  return {
    amount: base / 1000,
    vatRate: pct / 1000,
    recoverableVATAmount: credit / 1000,
    tax: tax / 1000,
    total: (base + tax) / 1000,
  };
}
export function filtersFor(kind, dates, term) {
  const params = [
    "inventory",
    "financial-position",
    "receivables",
    "payables",
  ].includes(kind)
    ? {}
    : { ...dates };
  if (term && !["profit-loss", "cash-flow", "vat"].includes(kind))
    params.search = term;
  if (["receivables", "payables"].includes(kind)) params.outstandingOnly = true;
  return params;
}
