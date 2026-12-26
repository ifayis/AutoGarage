import test from "node:test";
import assert from "node:assert/strict";
import {
  expenseTotals,
  format,
  filtersFor,
  reports,
} from "../src/features/finance/model.js";
test("Half baisa rounds up", () =>
  assert.equal(expenseTotals("0.010", 5, 0).tax, 0.001));
test("Expense VAT and recovery", () =>
  assert.deepEqual(expenseTotals("10", "5", "0.250"), {
    amount: 10,
    vatRate: 5,
    recoverableVATAmount: 0.25,
    tax: 0.5,
    total: 10.5,
  }));
test("Reject excessive credit and invalid precision", () => {
  for (const params of [
    [10, 5, 0.501],
    [10, 5.123, 0],
    [0, 0, 0],
    [10.0001, 0, 0],
    [10, 101, 0],
  ])
    assert.throws(() => expenseTotals(...params));
});
test("Missing values, OMR, counts and margins", () => {
  assert.equal(format("finalNetVAT", null), "—");
  assert.equal(format("grossProfit", -4.5), "OMR -4.500");
  assert.equal(format("totalSales", 3), "3");
  assert.equal(format("grossProfitMargin", 5), "5%");
});
test("Report parameters", () => {
  const d = { fromDate: "2026-01-01", toDate: "2026-01-31" };
  assert.equal(reports.length, 13);
  assert.deepEqual(filtersFor("inventory", d, "pads"), { search: "pads" });
  assert.deepEqual(filtersFor("receivables", d, ""), { outstandingOnly: true });
  assert.deepEqual(filtersFor("vat", d, "x"), d);
  assert.deepEqual(filtersFor("sales", d, "x"), { ...d, search: "x" });
});
