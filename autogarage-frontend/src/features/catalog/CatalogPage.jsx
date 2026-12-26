import { useState, useEffect, useRef } from "react";
import { Link } from "react-router-dom";
import { Plus, RefreshCw, Search, X } from "lucide-react";
import api from "../../services/api";
import { formatCurrency } from "../../utils/formatCurrency";
import { payload } from "./catalogModel";

const field =
  "mt-1.5 block w-full rounded-lg border border-border bg-white px-3 py-2.5 text-sm font-normal focus:ring-2 focus:ring-blue-300";
const primary =
  "inline-flex items-center justify-center gap-2 rounded-lg bg-primary-600 px-4 py-2.5 text-sm font-medium text-white hover:bg-primary-700 disabled:opacity-50";
const secondary =
  "rounded-lg border border-border bg-white px-3 py-2 text-sm font-medium hover:bg-slate-50 disabled:opacity-40";
function explain(e) {
  const r = e.response;
  if (!r)
    return e.isAxiosError
      ? "Connection interrupted. Check the list before retrying a change."
      : e.message;
  if (r.status >= 500)
    return "Server error " + r.status + ". Refresh the list before retrying.";
  const validation = Object.values(r.data?.errors ?? {})
    .flat()
    .join(" ");
  return (
    validation ||
    r.data?.message ||
    r.data?.title ||
    "Request failed (HTTP " + r.status + ")."
  );
}
async function categoryOptions(signal) {
  const options = [];
  for (let page = 1; ; page++) {
    const { data } = await api.get("/categories", {
      params: { page, pageSize: 50 },
      signal,
    });
    if (
      !Array.isArray(data.items) ||
      !Number.isInteger(data.totalCount) ||
      data.page !== page
    )
      throw Error("Unexpected category response.");
    options.push(...data.items);
    if (options.length >= data.totalCount) return options;
    if (!data.items.length)
      throw Error("Category list incomplete. Refresh and try again.");
  }
}
function Text({ name, label, value, ...props }) {
  return (
    <label className="text-sm font-medium">
      {label}
      <input
        name={name}
        defaultValue={value ?? ""}
        className={field}
        required
        {...props}
      />
    </label>
  );
}
function Editor({ product, task, categories, close, done }) {
  const ref = useRef(null);
  const { action, row } = task;
  const [busy, lock] = useState(false),
    [error, report] = useState("");
  const [detail, load] = useState(action === "Edit" ? null : row);
  const id = product ? row.productId : row.categoryId;
  const base = product ? "/products" : "/categories";
  const path = base + "/" + id;
  const editing = action === "Edit" || action === "Add";
  useEffect(() => {
    const modal = ref.current;
    modal.showModal();
    const c = new AbortController();
    if (action === "Edit")
      api
        .get(path, { signal: c.signal })
        .then(({ data }) => {
          if (c.signal.aborted) return;
          if (
            (product ? data.productId : data.categoryId) !== id ||
            (product && !Array.isArray(data.barcodes))
          )
            throw Error("Incomplete edit details. Saving is blocked.");
          load(data);
        })
        .catch((e) => {
          if (!c.signal.aborted) report(explain(e));
        });
    return () => {
      c.abort();
      modal.close();
    };
  }, [path, action, id, product]);
  async function submit(e) {
    e.preventDefault();
    if (busy || !detail) return;
    const fields = Object.fromEntries(new FormData(e.currentTarget));
    lock(true);
    report("");
    try {
      if (action === "Delete") await api.delete(path);
      else if (action === "Restore") await api.post(path + "/restore");
      else {
        const body = payload(product, fields);
        if (action === "Edit") await api.put(path, body);
        else await api.post(base, body);
      }
      done();
    } catch (err) {
      report(explain(err));
      lock(false);
    }
  }
  const d = detail ?? {};
  const active = categories.filter(
    (c) => c.isActive || c.categoryId === d.categoryId,
  );
  return (
    <dialog
      ref={ref}
      aria-labelledby="editor-title"
      onCancel={(e) => {
        e.preventDefault();
        if (!busy) close();
      }}
      className="fixed inset-0 m-auto max-h-[90dvh] w-[94vw] max-w-xl overflow-y-auto rounded-2xl bg-white p-6 text-heading shadow-xl backdrop:bg-slate-950/50"
    >
      <div className="mb-5 flex items-center justify-between">
        <h2 className="text-xl font-semibold" id="editor-title">
          {action} {product ? "product" : "category"}
        </h2>
        <button aria-label="Close" disabled={busy} onClick={close}>
          <X size={20} />
        </button>
      </div>
      <form onSubmit={submit}>
        {!detail && !error && <p>Loading details…</p>}
        {detail &&
          (editing ? (
            <fieldset disabled={busy} className="space-y-4">
              {product ? (
                <>
                  <Text
                    label="Product name"
                    name="productName"
                    minLength={2}
                    maxLength={250}
                    value={d.productName}
                  />
                  <div className="grid gap-4 sm:grid-cols-2">
                    <Text
                      label="Product code"
                      name="productCode"
                      maxLength={100}
                      value={d.productCode}
                    />
                    <label className="text-sm font-medium">
                      Category
                      <select
                        name="categoryId"
                        className={field}
                        defaultValue={d.categoryId ?? ""}
                        required
                      >
                        <option value="">Choose category</option>
                        {active.map((c) => (
                          <option value={c.categoryId} key={c.categoryId}>
                            {c.categoryName}
                            {c.isActive ? "" : " (inactive)"}
                          </option>
                        ))}
                      </select>
                    </label>
                    <Text
                      label="Brand (optional)"
                      name="brand"
                      value={d.brand}
                      required={false}
                      maxLength={150}
                    />
                    <Text
                      label="Unit"
                      name="unit"
                      value={d.unit ?? "Piece"}
                      maxLength={50}
                    />
                    <Text
                      label="Selling price (OMR)"
                      name="sellingPrice"
                      type="number"
                      min="0"
                      step="0.001"
                      max="99.99"
                      value={d.sellingPrice}
                    />
                    <label className="flex items-center gap-2 text-sm">
                      <input
                        name="vatApplicable"
                        type="checkbox"
                        defaultChecked={d.vatApplicable}
                      />{" "}
                      VAT applicable
                    </label>
                    <Text
                      label="Minimum stock"
                      name="minimumStock"
                      type="number"
                      min="0"
                      step="1"
                      value={d.minimumStock ?? 0}
                    />
                    <Text
                      label="Restock level"
                      name="restockLevel"
                      type="number"
                      min="0"
                      step="1"
                      value={d.restockLevel ?? 0}
                    />
                  </div>
                  <label className="block text-sm font-medium">
                    Barcodes
                    <textarea
                      name="barcodes"
                      rows={3}
                      className={field}
                      defaultValue={d.barcodes?.join("\n")}
                    />
                    <span className="text-xs font-normal text-muted">
                      One per line. The first is primary. Removing a line
                      removes that barcode on save.
                    </span>
                  </label>
                </>
              ) : (
                <Text
                  label="Category name"
                  name="categoryName"
                  value={d.categoryName}
                  minLength={2}
                  maxLength={150}
                />
              )}
              <label className="flex items-center gap-2 text-sm">
                <input
                  type="checkbox"
                  name="isActive"
                  defaultChecked={d.isActive ?? true}
                />
                Active
              </label>
            </fieldset>
          ) : (
            <p>
              {action}{" "}
              <strong>{product ? row.productName : row.categoryName}</strong>?{" "}
              {action === "Delete"
                ? "This will move the record to Deleted."
                : "This will return the record to the current list."}
            </p>
          ))}
        {error && (
          <p role="alert" className="mt-4 text-sm text-red-700">
            {error}
          </p>
        )}
        <div className="mt-6 flex justify-end gap-3">
          <button
            type="button"
            className={secondary}
            disabled={busy}
            onClick={close}
          >
            Cancel
          </button>
          <button
            disabled={!detail || busy}
            className={
              action === "Delete"
                ? "rounded-lg bg-red-600 px-4 py-2 text-sm text-white"
                : primary
            }
          >
            {busy ? "Working…" : editing ? "Save" : action}
          </button>
        </div>
      </form>
    </dialog>
  );
}
export default function CatalogPage({ kind }) {
  const product = kind === "products",
    title = product ? "Products" : "Categories";
  const [query, set] = useState({
    deleted: false,
    page: 1,
    search: "",
    categoryId: "",
  });
  const [result, save] = useState(null),
    [options, fill] = useState(null),
    [task, open] = useState(null),
    [notice, tell] = useState("");
  const { deleted, page, search, categoryId } = query;
  const categories = options?.items ?? [];
  const update = (changes) => {
    set({ ...query, page: 1, ...changes });
    tell("");
  };
  useEffect(() => {
    if (!product) return;
    const c = new AbortController();
    categoryOptions(c.signal)
      .then((items) => {
        if (!c.signal.aborted) fill({ items });
      })
      .catch((e) => {
        if (!c.signal.aborted) fill({ error: explain(e) });
      });
    return () => c.abort();
  }, [product, query.refresh]);
  useEffect(() => {
    const c = new AbortController();
    api
      .get("/" + kind + (deleted ? "/deleted" : ""), {
        params: {
          page,
          pageSize: 12,
          search: search || undefined,
          categoryId: categoryId || undefined,
        },
        signal: c.signal,
      })
      .then(({ data }) => {
        if (c.signal.aborted) return;
        if (
          !Array.isArray(data.items) ||
          !Number.isInteger(data.totalCount) ||
          !data.pageSize
        )
          throw Error("Unexpected list format.");
        if (!data.items.length && page > 1) {
          set({ ...query, page: 1 });
          return;
        }
        save({ query, data });
      })
      .catch((e) => {
        if (!c.signal.aborted) save({ query, error: explain(e) });
      });
    return () => c.abort();
  }, [kind, query, deleted, page, search, categoryId]);
  const current = result?.query === query ? result : null;
  const data = current?.data;
  const pages = data
    ? Math.max(1, Math.ceil(data.totalCount / data.pageSize))
    : 1;
  const noCategory = product && !categories.some((c) => c.isActive);
  function done() {
    const action = task.action;
    open(null);
    update({
      search: "",
      categoryId: "",
      deleted: action === "Delete",
      refresh: Date.now(),
    });
    tell(
      {
        Delete: "Moved to Deleted.",
        Restore: "Record restored.",
        Add: "Record created.",
        Edit: "Changes saved.",
      }[action],
    );
  }
  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h2 className="text-2xl font-bold text-heading">{title}</h2>
          <p className="mt-1 text-sm text-muted">
            {data ? data.totalCount + " matching records" : "Catalog"}
          </p>
        </div>
        <div className="flex gap-2">
          <button
            className={secondary}
            aria-label="Refresh"
            onClick={() => update({ page, refresh: Date.now() })}
          >
            <RefreshCw size={17} />
          </button>
          {!deleted && (
            <button
              className={primary}
              disabled={noCategory}
              onClick={() => open({ action: "Add", row: {} })}
            >
              <Plus size={17} />
              Add {product ? "product" : "category"}
            </button>
          )}
        </div>
      </div>
      {notice && (
        <p role="status" className="text-sm text-green-700">
          {notice}
        </p>
      )}
      {product && options?.error && (
        <p role="alert">{options.error} · Cannot load categories.</p>
      )}
      {noCategory && options?.items && !deleted && (
        <Link className="block text-primary-700 underline" to="/categories">
          Create or activate a category first
        </Link>
      )}
      <section className="rounded-xl border border-border bg-white p-5 shadow-card">
        <div className="mb-4 flex gap-5 border-b border-border">
          {["Current", "Deleted"].map((name, i) => (
            <button
              key={name}
              aria-pressed={deleted === Boolean(i)}
              className={
                "border-b-2 px-1 pb-3 text-sm font-semibold " +
                (deleted === Boolean(i)
                  ? "border-blue-600 text-blue-700"
                  : "border-transparent text-muted")
              }
              onClick={() =>
                update({ deleted: Boolean(i), search: "", categoryId: "" })
              }
            >
              {name}
            </button>
          ))}
        </div>
        <form
          key={String(deleted) + search}
          className="mb-5 flex flex-wrap items-end gap-3"
          onSubmit={(e) => {
            e.preventDefault();
            update({ search: e.currentTarget.term.value.trim() });
          }}
        >
          <input
            aria-label="Search catalog"
            name="term"
            type="search"
            className="min-w-0 flex-1 rounded-lg border border-border px-3 py-2.5 text-sm"
            placeholder={"Search " + title.toLowerCase()}
            defaultValue={search}
          />
          {product && (
            <select
              aria-label="Category filter"
              className="max-w-full rounded-lg border border-border px-3 py-2.5 text-sm"
              value={categoryId}
              onChange={(e) => update({ categoryId: e.target.value })}
            >
              <option value="">All categories</option>
              {categories.map((c) => (
                <option key={c.categoryId} value={c.categoryId}>
                  {c.categoryName}
                </option>
              ))}
            </select>
          )}
          <button className={primary}>
            <Search size={16} />
            Search
          </button>
          <button
            className={secondary}
            type="button"
            onClick={(e) => {
              e.currentTarget.form.term.value = "";
              update({ search: "", categoryId: "" });
            }}
          >
            Clear
          </button>
        </form>
        {current?.error ? (
          <p role="alert">{current.error}</p>
        ) : !data ? (
          <p>Loading…</p>
        ) : !data.items.length ? (
          <p className="py-10 text-center text-muted">
            No matching {title.toLowerCase()}.
          </p>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full whitespace-nowrap text-left text-sm">
              <thead className="bg-slate-50 text-muted">
                <tr>
                  {[
                    ...(product
                      ? ["Product / code", "Category", "Stock", "Price"]
                      : ["Category"]),
                    "Status",
                    "Actions",
                  ].map((h) => (
                    <th className="p-3 font-medium last:text-right" key={h}>
                      {h}
                    </th>
                  ))}
                </tr>
              </thead>
              <tbody>
                {data.items.map((r) => (
                  <tr
                    key={product ? r.productId : r.categoryId}
                    className="border-b border-border"
                  >
                    <td className="p-3 font-medium">
                      {product ? r.productName : r.categoryName}
                      {product && (
                        <div className="mt-1 text-xs text-muted">
                          {r.productCode}
                        </div>
                      )}
                    </td>
                    {product && (
                      <>
                        <td className="p-3">{r.categoryName}</td>
                        <td className="p-3">
                          {r.availableStock ?? "—"} {r.unit}
                        </td>
                        <td className="p-3 tabular-nums">
                          {formatCurrency(r.sellingPrice)}
                        </td>
                      </>
                    )}
                    <td className="p-3">
                      <span
                        className={
                          deleted || !r.isActive
                            ? "text-slate-500"
                            : "text-green-700"
                        }
                      >
                        {deleted
                          ? "Deleted"
                          : r.isActive
                            ? "Active"
                            : "Inactive"}
                      </span>
                    </td>
                    <td className="p-3 text-right">
                      {(deleted ? ["Restore"] : ["Edit", "Delete"]).map(
                        (action) => (
                          <button
                            key={action}
                            disabled={
                              action === "Edit" && product && !options?.items
                            }
                            onClick={() => open({ action, row: r })}
                            className={
                              "ml-3 font-medium hover:underline disabled:opacity-40 " +
                              (action === "Delete"
                                ? "text-red-600"
                                : "text-primary-700")
                            }
                          >
                            {action}
                          </button>
                        ),
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
        {data && pages > 1 && (
          <div className="mt-5 flex items-center justify-between text-sm">
            <button
              className={secondary}
              disabled={page <= 1}
              onClick={() => update({ page: page - 1 })}
            >
              Previous
            </button>
            Page {page} of {pages}
            <button
              className={secondary}
              disabled={page >= pages}
              onClick={() => update({ page: page + 1 })}
            >
              Next
            </button>
          </div>
        )}
      </section>
      {task && (
        <Editor
          product={product}
          categories={categories}
          task={task}
          close={() => open(null)}
          done={done}
        />
      )}
    </div>
  );
}
