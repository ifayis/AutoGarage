export function payload(product, fields) {
  const text = (key, min, max) => {
    const s = String(fields[key] ?? "").trim();
    if (s.length < min || s.length > max)
      throw Error("Check the length of " + key + ".");
    return s;
  };
  const isActive = fields.isActive === "on";
  if (!product) return { categoryName: text("categoryName", 2, 150), isActive };
  const barcodes = String(fields.barcodes ?? "")
    .split(/\r?\n/)
    .map((x) => x.trim())
    .filter(Boolean);
  if (barcodes.some((x) => x.length > 150))
    throw Error("Maximum 150 characters per barcode.");
  if (new Set(barcodes.map((x) => x.toUpperCase())).size !== barcodes.length)
    throw Error("Remove duplicate barcodes.");
  const sellingPrice = Number(fields.sellingPrice);
  if (!/^\d+(\.\d{1,3})?$/.test(fields.sellingPrice) || sellingPrice > 99.99)
    throw Error(
      "Enter a price from 0 to 99.990 OMR with up to three decimals.",
    );
  function count(k) {
    if (!/^\d+$/.test(fields[k]) || Number(fields[k]) > 2147483647)
      throw Error(
        "Stock thresholds must be non-negative whole numbers within the API range.",
      );
    return Number(fields[k]);
  }
  return {
    productName: text("productName", 2, 250),
    productCode: text("productCode", 1, 100),
    categoryId: text("categoryId", 1, 36),
    brand: text("brand", 0, 150) || null,
    unit: text("unit", 1, 50),
    sellingPrice,
    minimumStock: count("minimumStock"),
    restockLevel: count("restockLevel"),
    isActive,
    vatApplicable: fields.vatApplicable === "on",
    barcodes,
    locations: null,
  };
}
