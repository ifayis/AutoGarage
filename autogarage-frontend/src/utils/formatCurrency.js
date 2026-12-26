const formatter = new Intl.NumberFormat("en-OM", {
  minimumFractionDigits: 3,
  maximumFractionDigits: 3,
});

export function formatCurrency(amount) {
  if (
    amount === null ||
    amount === undefined ||
    amount === ""
  ) {
    return "—";
  }

  const value = Number(amount);

  if (!Number.isFinite(value)) {
    return "—";
  }

  return `OMR ${formatter.format(value)}`;
}