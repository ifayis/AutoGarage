import { useState, useRef } from "react";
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
  problem,
} from "../buying/Shared";
import { methods, expenseTotals, format } from "./model";
const cats = "/v1/expense-categories";
function Editor({ category, base, task, close, done }) {
  const { action, row } = task;
  const editing = action === "Edit",
    form = editing || action === "Add";
  const [selected, choose] = useState(row),
    [picker, pick] = useState(false),
    [busy, setBusy] = useState(false),
    [locked, lock] = useState(false),
    [error, warn] = useState("");
  const [amount, setAmount] = useState(row?.amount ?? ""),
    [rate, setRate] = useState(row?.vatRate ?? "0"),
    [recover, setRecover] = useState(row?.recoverableVATAmount ?? "0");
  const pending = useRef(false);
  let amounts, invalid;
  if (form && !category && amount !== "") {
    try {
      amounts = expenseTotals(amount, rate, recover);
    } catch (e) {
      invalid = e.message;
    }
  }
  async function submit(e) {
    e.preventDefault();
    if (locked || pending.current) return;
    const f = new FormData(e.currentTarget);
    const read = (k) => f.get(k)?.trim() || null;
    const id = category ? row?.expenseCategoryId : row?.expenseId;
    if (row && !id) return warn("Missing record ID.");
    const path = base + "/" + id;
    pending.current = true;
    setBusy(true);
    warn("");
    try {
      if (action === "Delete") await api.delete(path);
      else if (action === "Restore") await api.patch(path + "/restore");
      else {
        let body;
        if (category) {
          const categoryName = read("name");
          if (!categoryName || categoryName.length < 2)
            throw Error("Enter at least two characters.");
          body = { categoryName, isActive: f.has("active") };
        } else {
          if (!selected?.expenseCategoryId)
            throw Error("Choose an expense category.");
          const description = read("description");
          if (!description || description.length < 2)
            throw Error("Enter a description with at least two characters.");
          if (!amounts) throw Error(invalid || "Enter a valid amount.");
          body = {
            expenseCategoryId: selected.expenseCategoryId,
            expenseDate: read("date") + "T00:00:00",
            description,
            amount: amounts.amount,
            vatRate: amounts.vatRate,
            recoverableVATAmount: amounts.recoverableVATAmount,
            paymentMethod: read("method"),
            referenceNumber: read("ref"),
            notes: read("notes"),
          };
        }
        if (editing) await api.put(path, body);
        else await api.post(base, body);
      }
      done(action);
    } catch (e) {
      const unknown =
        e.isAxiosError &&
        (!e.response || e.response.status >= 500 || e.response.status === 408);
      lock(!!unknown);
      warn(
        unknown
          ? "Save outcome uncertain. Close and refresh the list before retrying."
          : e.response?.data?.error || problem(e),
      );
    } finally {
      pending.current = false;
      setBusy(false);
    }
  }
  return (
    <Dialog
      title={action + (category ? " expense category" : " expense")}
      busy={busy}
      close={close}
    >
      <form onSubmit={submit}>
        <fieldset disabled={busy || locked} className="space-y-4">
          {!form ? (
            <p>
              {action}{" "}
              {category
                ? row.categoryName
                : row.description +
                  " · " +
                  format("totalAmount", row.totalAmount)}
              ?
            </p>
          ) : category ? (
            <>
              <Field
                label="Category name"
                name="name"
                minLength={2}
                maxLength={150}
                required
                defaultValue={row?.categoryName}
              />
              <label className="block text-sm">
                <input
                  type="checkbox"
                  name="active"
                  defaultChecked={row?.isActive ?? true}
                />{" "}
                Active
              </label>
            </>
          ) : (
            <>
              <button type="button" className={btn} onClick={() => pick(true)}>
                {selected?.categoryName || "Choose expense category"}
              </button>
              <div className="grid gap-3 sm:grid-cols-2">
                <Field
                  label="Expense date (Oman)"
                  type="date"
                  name="date"
                  required
                  max={localTime().slice(0, 10)}
                  defaultValue={
                    row?.expenseDate?.slice(0, 10) || localTime().slice(0, 10)
                  }
                />
                <Field
                  label="Description"
                  name="description"
                  required
                  minLength={2}
                  maxLength={250}
                  defaultValue={row?.description}
                />
                <Field
                  label="Before VAT (OMR)"
                  required
                  inputMode="decimal"
                  value={amount}
                  onChange={(e) => setAmount(e.target.value)}
                />
                <Field
                  label="VAT rate (%)"
                  required
                  inputMode="decimal"
                  value={rate}
                  onChange={(e) => setRate(e.target.value)}
                />
                <Field
                  label="Recoverable VAT (OMR)"
                  required
                  inputMode="decimal"
                  value={recover}
                  onChange={(e) => setRecover(e.target.value)}
                />
                <Field label="Method">
                  <select
                    className={input}
                    name="method"
                    defaultValue={row?.paymentMethod}
                  >
                    {methods.map((m) => (
                      <option key={m}>{m}</option>
                    ))}
                  </select>
                </Field>
                <Field
                  label="Reference"
                  name="ref"
                  maxLength={150}
                  defaultValue={row?.referenceNumber}
                />
                <Field
                  label="Notes"
                  name="notes"
                  maxLength={1000}
                  defaultValue={row?.notes}
                />
              </div>
              <Alert text={invalid} />
              <div className="rounded-lg bg-slate-50 p-4 text-sm">
                VAT {format("vatAmount", amounts?.tax)} ·{" "}
                <strong>Total {format("totalAmount", amounts?.total)}</strong>
              </div>
            </>
          )}
          <Alert text={error} />
          <button
            className={
              action === "Delete"
                ? "rounded-lg px-4 py-2 bg-red-600 text-white"
                : blue
            }
            disabled={
              form && !category && (!amounts || !selected?.expenseCategoryId)
            }
          >
            {busy ? "Saving…" : form ? "Save" : action}
          </button>
        </fieldset>
      </form>
      {picker && (
        <Dialog title="Expense categories" close={() => pick(false)}>
          <List
            path={cats}
            filters={{ isActive: true, includeDeleted: false }}
            render={(rows) => (
              <Table
                rows={rows}
                cols={[
                  ["Category", (r) => r.categoryName],
                  [
                    "",
                    (r) => (
                      <button
                        className={link}
                        disabled={!r.isActive || r.isDeleted}
                        onClick={() => {
                          choose(r);
                          pick(false);
                        }}
                      >
                        Select
                      </button>
                    ),
                  ],
                ]}
              />
            )}
          />
        </Dialog>
      )}
    </Dialog>
  );
}
export default function Expenses({ category }) {
  const base = category ? cats : "/v1/expenses";
  const [deleted, tab] = useState(false),
    [task, open] = useState(null),
    [v, reload] = useState(0),
    [message, tell] = useState("");
  function done(a) {
    open(null);
    tab(a === "Delete");
    reload((n) => n + 1);
    tell(
      {
        Add: "Record created.",
        Edit: "Changes saved.",
        Delete: "Moved to Deleted.",
        Restore: "Record restored.",
      }[a],
    );
  }
  const columns = category
    ? [
        ["Category", (r) => r.categoryName],
        ["Expenses", (r) => r.totalExpenses],
        [
          "Status",
          (r) => (r.isDeleted ? "Deleted" : r.isActive ? "Active" : "Inactive"),
        ],
      ]
    : [
        ["Date", (r) => r.expenseDate?.slice(0, 10)],
        ["Category", (r) => r.categoryName],
        ["Description", (r) => r.description],
        ["Method", (r) => r.paymentMethod],
        ["VAT", (r) => format("vatAmount", r.vatAmount)],
        ["Total", (r) => format("totalAmount", r.totalAmount)],
        [
          "Recognized",
          (r) => format("recognizedExpenseAmount", r.recognizedExpenseAmount),
        ],
      ];
  return (
    <section className={box + " space-y-4"}>
      <div className="flex flex-wrap gap-2">
        {["Current", "Deleted"].map((s, i) => (
          <button
            key={s}
            className={!!i === deleted ? blue : btn}
            onClick={() => {
              tab(!!i);
              tell("");
            }}
          >
            {s}
          </button>
        ))}
        <button className={btn + " ml-auto"} onClick={() => reload(v + 1)}>
          Refresh
        </button>
        <button className={blue} onClick={() => open({ action: "Add" })}>
          {category ? "+ Add category" : "+ Add expense"}
        </button>
      </div>
      {message && (
        <p role="status" className="text-green-700">
          {message}
        </p>
      )}
      <List
        key={String(deleted) + v}
        path={base}
        filters={{ includeDeleted: deleted }}
        render={(rows) => (
          <Table
            rows={rows}
            cols={[
              ...columns,
              [
                "Actions",
                (row) => (
                  <div className="space-x-3">
                    {(row.isDeleted ? ["Restore"] : ["Edit", "Delete"]).map(
                      (action) => (
                        <button
                          key={action}
                          className={
                            action === "Delete" ? "text-red-700" : link
                          }
                          onClick={() => open({ action, row })}
                        >
                          {action}
                        </button>
                      ),
                    )}
                  </div>
                ),
              ],
            ]}
          />
        )}
      />
      {task && (
        <Editor
          category={category}
          base={base}
          task={task}
          close={() => open(null)}
          done={done}
        />
      )}
    </section>
  );
}
