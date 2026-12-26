import { useState, useEffect, useRef } from "react";
import api from "../../services/api";
export const input =
  "block w-full min-w-0 rounded-lg border border-border bg-white px-3 py-2.5 text-sm font-normal focus:ring-2 focus:ring-blue-200";
export const box = "rounded-xl border border-border bg-white p-5 shadow-card";
export const blue =
  "inline-flex items-center justify-center rounded-lg bg-primary-600 px-4 py-2.5 text-sm font-medium text-white hover:bg-primary-700 disabled:opacity-50";
export const btn =
  "inline-flex items-center justify-center rounded-lg border border-border bg-white px-3 py-2 text-sm hover:bg-slate-50 disabled:opacity-40";
export const link = "font-medium text-primary-700 hover:underline";
export function Field({ label, children, ...props }) {
  return (
    <label className="block min-w-0 space-y-1.5 text-sm font-medium">
      {label}
      {children ?? <input className={input} {...props} />}
    </label>
  );
}
export function problem(e) {
  const r = e.response;
  if (!e.isAxiosError) return e.message;
  if (!r || r.status >= 500)
    return "Could not confirm the result. Check the history before submitting again.";
  return (
    Object.values(r.data?.errors ?? {})
      .flat()
      .join(" ") ||
    r.data?.message ||
    r.data?.title ||
    (typeof r.data === "string" ? r.data.slice(0, 180) : null) ||
    "Request failed (HTTP " + r.status + ")."
  );
}
export function Alert({ text }) {
  return text ? (
    <p role="alert" className="rounded-lg bg-red-50 p-3 text-sm text-red-800">
      {text}
    </p>
  ) : null;
}
export function Dialog({ title, close, busy, children }) {
  const ref = useRef(null);
  useEffect(() => {
    const d = ref.current;
    d.showModal();
    return () => d.close();
  }, []);
  return (
    <dialog
      ref={ref}
      aria-label={title}
      onCancel={(e) => {
        e.preventDefault();
        if (!busy) close();
      }}
      className="fixed inset-0 m-auto max-h-[90dvh] w-[94vw] max-w-2xl overflow-y-auto rounded-xl bg-white p-6 text-body backdrop:bg-slate-950/50"
    >
      <div className="mb-5 flex items-center justify-between">
        <h2 className="text-lg font-semibold">{title}</h2>
        <button className={btn} onClick={close} disabled={busy}>
          Close
        </button>
      </div>
      {children}
    </dialog>
  );
}
export function useRead(url) {
  const [state, set] = useState(null);
  useEffect(() => {
    if (!url) return;
    const c = new AbortController();
    api
      .get(url, { signal: c.signal })
      .then((r) => {
        if (!c.signal.aborted) set({ url, data: r.data });
      })
      .catch((e) => {
        if (!c.signal.aborted) set({ url, error: problem(e) });
      });
    return () => c.abort();
  }, [url]);
  return state?.url === url ? state : {};
}
export function List({ path, filters = {}, select, render, version = 0 }) {
  const [q, set] = useState({ page: 1, search: "" });
  const url =
    path +
    "?" +
    new URLSearchParams({ ...filters, ...q, pageSize: select ? 6 : 12 });
  const { data, error } = useRead(url + "#" + version);
  const pages = data
    ? Math.max(1, Math.ceil(data.totalCount / data.pageSize))
    : 1;
  return (
    <div className="space-y-3">
      <form
        className="flex flex-wrap gap-2"
        onSubmit={(e) => {
          e.preventDefault();
          set({ page: 1, search: e.currentTarget.term.value.trim() });
        }}
      >
        <input
          className={input + " flex-1"}
          name="term"
          aria-label={"Search " + path}
          type="search"
          placeholder={
            path === "/products" ? "Product, code or barcode" : "Search…"
          }
        />
        <button className={btn}>Search</button>
        <button
          type="button"
          className={btn}
          onClick={(e) => {
            e.currentTarget.form.reset();
            set({ page: 1, search: "" });
          }}
        >
          Clear
        </button>
      </form>
      {error ? (
        <Alert text={error} />
      ) : !data ? (
        <p>Loading…</p>
      ) : !Array.isArray(data.items) ? (
        <Alert text="Unexpected list format" />
      ) : !data.items.length ? (
        <p className="text-sm text-muted">No matching records.</p>
      ) : select ? (
        <div className="divide-y divide-slate-100">
          {data.items.map((r) => (
            <button
              type="button"
              key={r.productId || r.supplierId}
              disabled={!r.isActive}
              className="block w-full py-2 text-left text-sm text-primary-700 hover:bg-slate-50 disabled:text-muted"
              onClick={() => select(r)}
            >
              {r.companyName || r.productCode + " · " + r.productName}
              {!r.isActive && " (inactive)"}
            </button>
          ))}
        </div>
      ) : (
        render(data.items)
      )}
      {pages > 1 && (
        <div className="flex items-center justify-between text-xs">
          <button
            className={btn}
            disabled={q.page <= 1}
            onClick={() => set({ ...q, page: q.page - 1 })}
          >
            Previous
          </button>
          {q.page} / {pages}
          <button
            className={btn}
            disabled={q.page >= pages}
            onClick={() => set({ ...q, page: q.page + 1 })}
          >
            Next
          </button>
        </div>
      )}
    </div>
  );
}
export function Table({ rows, cols }) {
  return (
    <div className="overflow-x-auto">
      <table className="w-full whitespace-nowrap text-left text-sm tabular-nums">
        <thead className="bg-slate-50 text-muted">
          <tr>
            {cols.map(([k]) => (
              <th className="p-3 font-medium last:text-right" key={k}>
                {k}
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {rows.map((r, i) => (
            <tr className="border-b border-border last:border-0" key={i}>
              {cols.map(([k, read]) => (
                <td key={k} className="p-3 last:text-right">
                  {read(r) ?? "—"}
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
