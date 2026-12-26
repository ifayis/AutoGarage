// Positive OMR amounts in baisa. Round each line's VAT as in PurchaseService.CreateAsync.
export function units(value, max = Number.MAX_SAFE_INTEGER) {
  const s = String(value);
  if (!/^\d+(\.\d{1,3})?$/.test(s))
    throw Error("Enter a non-negative amount with up to three decimals.");
  const [whole, part = ""] = s.split(".");
  const n = Number(whole) * 1000 + Number(part.padEnd(3, "0"));
  if (
    !Number.isSafeInteger(n) ||
    n > max ||
    Math.round((n / 1000) * 1000) !== n
  )
    throw Error("Amount exceeds the supported range.");
  return n;
}
export function calculate(lines, discount) {
  const rebate = units(discount, 100000);
  let sum = 0,
    tax = 0;
  const items = lines.map((l) => {
    const qty = Number(l.qty);
    if (!/^\d+$/.test(String(l.qty)) || qty < 1 || qty > 2147483647)
      throw Error("Enter a positive whole quantity.");
    const cost = units(l.cost, 9999000);
    const rate = l.vatApplicable ? units(l.rate, 100000) : 0;
    const amount = cost * qty;
    if (!Number.isSafeInteger(amount))
      throw Error("Line total exceeds the supported range.");
    sum += amount;
    tax += Number((BigInt(amount) * BigInt(rate) + 50000n) / 100000n);
    return {
      productId: l.productId,
      quantity: qty,
      unitCost: cost / 1000,
      vatRate: rate / 1000,
    };
  });
  if (!Number.isSafeInteger(sum + tax))
    throw Error("Total exceeds the supported range.");
  if (rebate > sum) throw Error("Discount exceeds the subtotal.");
  return {
    items,
    discountAmount: rebate / 1000,
    subtotal: sum / 1000,
    vat: tax / 1000,
    total: (sum + tax - rebate) / 1000,
  };
}
export function localTime(now = new Date()) {
  return new Date(now.getTime() + 14400000).toISOString().slice(0, 16);
}
