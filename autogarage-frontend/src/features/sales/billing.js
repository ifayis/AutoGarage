import { units } from "../buying/amounts.js";
export const sales = "/v1/sales";
export function integer(value) {
  if (
    !/^\d+$/.test(String(value)) ||
    Number(value) < 1 ||
    Number(value) > 2147483647
  )
    throw Error("Enter a positive whole quantity.");
  return Number(value);
}
function round(a, b) {
  return (a + b / 2n) / b;
}
export function quote(lines, discount, labour, vat) {
  const d = BigInt(units(discount)),
    work = BigInt(units(labour));
  const amounts = lines.map((l) => {
    const q = integer(l.qty);
    if (!Number.isFinite(l.availableStock) || q > l.availableStock)
      throw Error("Insufficient stock for " + l.productCode + ".");
    if (
      !Number.isFinite(l.sellingPrice) ||
      typeof l.vatApplicable !== "boolean"
    )
      throw Error("Missing price or VAT information.");
    return BigInt(units(l.sellingPrice)) * BigInt(q);
  });
  const sum = amounts.reduce((a, b) => a + b, 0n);
  if (d > sum) throw Error("Discount exceeds the product subtotal.");
  let remaining = d,
    tax = 0n;
  const rows = amounts.map((a, i) => {
    const share =
      i === amounts.length - 1 ? remaining : sum ? round(a * d, sum) : 0n;
    const off = share > remaining ? remaining : share;
    if (off > a)
      throw Error(
        "Discount rounding exceeds a line amount. Adjust the discount.",
      );
    remaining -= off;
    const rate = lines[i].vatApplicable ? BigInt(units(vat, 100000)) : 0n;
    const value = round((a - off) * rate, 100000n);
    tax += value;
    return Number(a - off + value) / 1000;
  });
  if (sum + tax + work > 9007199254740991n) throw Error("Total too large.");
  return {
    rows,
    subtotal: Number(sum) / 1000,
    vat: Number(tax) / 1000,
    total: Number(sum - d + tax + work) / 1000,
    items: lines.map((l) => ({
      productId: l.productId,
      quantity: integer(l.qty),
    })),
    discountAmount: Number(d) / 1000,
    labourCharge: Number(work) / 1000,
  };
}
export function payment(value, due) {
  const n = units(value);
  if (!Number.isFinite(due) || !n || n > units(due))
    throw Error(
      "Enter an amount above zero and within the outstanding balance.",
    );
  return n / 1000;
}
export function exact(data, code) {
  if (!Array.isArray(data?.items) || data.totalCount !== data.items.length)
    throw Error(
      "Search returned too many matches. Select the product manually.",
    );
  const matches = data.items.filter(
    (p) =>
      p.productCode?.toLowerCase() === code.toLowerCase() ||
      p.barcodes?.includes(code),
  );
  if (matches.length !== 1)
    throw Error("No unique barcode or product code match. Use Find product.");
  return matches[0];
}
