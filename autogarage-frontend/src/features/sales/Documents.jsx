import { useState, useEffect } from "react";
import api from "../../services/api";
import { Alert, blue, btn, input, useRead } from "../buying/Shared";
import { formatCurrency as money } from "../../utils/formatCurrency";

function Preview({ path, size, revision, number }) {
  const [pdf, show] = useState(null),
    [error, warn] = useState(""),
    [attempt, retry] = useState(0),
    [hint, tell] = useState("");
  const kind = size.endsWith("mm") ? "receipt" : "invoice";
  useEffect(() => {
    const c = new AbortController();
    let url;
    async function load() {
      try {
        const params = { paperSize: size };
        if (revision) params.revisionNumber = Number(revision);
        const { data } = await api.get(path + "/" + kind + "/pdf", {
          params,
          responseType: "blob",
          signal: c.signal,
        });
        if (
          !(data instanceof Blob) ||
          (await data.slice(0, 5).text()) !== "%PDF-"
        )
          throw Error("The API returned an invalid PDF.");
        if (c.signal.aborted) return;
        const name =
          [
            kind,
            String(number).replace(/[^a-z0-9_-]/gi, "-"),
            size,
            revision ? "rev" + revision : "latest",
          ].join("-") + ".pdf";
        const file = new File([data], name, { type: "application/pdf" });
        url = URL.createObjectURL(file);
        show({ file, url });
      } catch (e) {
        if (c.signal.aborted) return;
        let message = e.isAxiosError
          ? "Unable to load PDF" +
            (e.response ? " (HTTP " + e.response.status + ")" : "") +
            "."
          : e.message;
        const body = e.response?.data;
        if (body instanceof Blob && body.size < 32000) {
          try {
            const details = JSON.parse(await body.text());
            message =
              details.message || details.error || details.title || message;
          } catch {
            /* Keep HTTP status for non-JSON errors. */
          }
        }
        if (!c.signal.aborted) warn(message);
      }
    }
    load();
    return () => {
      c.abort();
      if (url) URL.revokeObjectURL(url);
    };
  }, [path, size, revision, number, kind, attempt]);
  if (error)
    return (
      <div>
        <Alert text={error} />
        <button
          className={btn}
          onClick={() => {
            warn("");
            retry((n) => n + 1);
          }}
        >
          Retry PDF
        </button>
      </div>
    );
  if (!pdf) return <p role="status">Preparing PDF…</p>;
  const share =
    typeof navigator.share === "function" &&
    navigator.canShare?.({ files: [pdf.file] });
  async function send() {
    try {
      await navigator.share({ files: [pdf.file], title: number });
    } catch (e) {
      if (e.name !== "AbortError")
        tell("Download the PDF and attach it manually.");
    }
  }
  return (
    <div className="space-y-3">
      <div className="flex flex-wrap gap-2">
        <a
          href={pdf.url}
          target="_blank"
          rel="noopener noreferrer"
          className={blue}
        >
          Open for printing
        </a>
        <a href={pdf.url} download={pdf.file.name} className={btn}>
          Download PDF
        </a>
        {share && (
          <button type="button" className={btn} onClick={send}>
            Share PDF
          </button>
        )}
      </div>
      <p className="text-xs text-muted">
        Use the PDF viewer’s Print button or Ctrl+P. Match the printer paper to{" "}
        {size}.
      </p>
      {(!share || hint) && (
        <p className="text-xs text-muted">
          {hint || "To share, attach the downloaded PDF in WhatsApp or email."}
        </p>
      )}
      {navigator.pdfViewerEnabled && (
        <iframe
          title={kind + " preview"}
          className="h-[52vh] w-full rounded-lg border border-border"
          src={pdf.url}
        />
      )}
    </div>
  );
}
function Panel({ sale }) {
  const [size, resize] = useState("A4"),
    [revision, select] = useState("");
  const path = "/v1/sales/" + sale.saleId;
  const { data, error } = useRead(path + "/invoice/revisions");
  const revisions = Array.isArray(data)
    ? data.filter(
        (r) => Number.isInteger(r.revisionNumber) && r.revisionNumber > 0,
      )
    : [];
  const selected = revisions.find((r) => String(r.revisionNumber) === revision);
  return (
    <div className="space-y-3 pt-3">
      <div className="grid gap-3 sm:grid-cols-2">
        <label>
          Document
          <select
            className={input}
            value={size}
            onChange={(e) => resize(e.target.value)}
          >
            {["A4", "A5", "80mm", "58mm"].map((k) => (
              <option key={k} value={k}>
                {k.endsWith("mm") ? "Receipt" : "Invoice"} · {k}
              </option>
            ))}
          </select>
        </label>
        <label>
          Revision
          <select
            className={input}
            value={revision}
            onChange={(e) => select(e.target.value)}
          >
            <option value="">Latest</option>
            {revisions.map((r) => (
              <option key={r.revisionNumber} value={r.revisionNumber}>
                Revision {r.revisionNumber}
                {r.isLatestRevision ? " (latest)" : ""}
              </option>
            ))}
          </select>
        </label>
      </div>
      {selected && (
        <p className="rounded bg-amber-50 p-2 text-amber-900">
          Saved revision {revision} · Paid {money(selected.amountPaid)} · Due{" "}
          {money(selected.balanceDue)}. The payment form uses the current
          balance.
        </p>
      )}
      {(error || (data && !Array.isArray(data))) && (
        <p>Revision list unavailable. Showing the latest version only.</p>
      )}
      <Preview
        key={size + "-" + revision}
        path={path}
        size={size}
        revision={revision}
        number={sale.invoiceNumber}
      />
    </div>
  );
}
export default function Documents({ sale }) {
  const [open, toggle] = useState(false);
  return (
    <section className="rounded-lg border border-border bg-slate-50 p-3 text-sm">
      <button
        className={blue}
        aria-expanded={open}
        type="button"
        onClick={() => toggle(!open)}
      >
        {open ? "Close PDF preview" : "Print / share PDF"}
      </button>
      {open && <Panel sale={sale} />}
    </section>
  );
}
