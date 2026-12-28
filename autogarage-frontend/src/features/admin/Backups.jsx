import { useState, useEffect, useRef } from "react";
import api from "../../services/api";
import {
  Alert,
  Dialog,
  Field,
  blue,
  btn,
  box,
  link,
  Table,
  useRead,
  problem,
} from "../buying/Shared";
import { types, statuses, eligible, checkAuth, testTarget } from "./model";
const long = { timeout: 120000 };
function Authorization({ row }) {
  const [out, show] = useState(null),
    [busy, set] = useState(false),
    [error, warn] = useState("");
  const pending = useRef(false);
  useEffect(() => {
    if (!out) return;
    const timer = setTimeout(
      () => {
        show(null);
        warn("Authorization expired.");
      },
      Math.max(0, Date.parse(out.expiresAtUtc) - Date.now()),
    );
    return () => clearTimeout(timer);
  }, [out]);
  async function authorize(e) {
    e.preventDefault();
    if (pending.current) return;
    const form = e.currentTarget,
      field = form.elements;
    if (
      field.database.value !== testTarget ||
      !field.confirmed.checked ||
      !eligible(row)
    )
      return warn("Check the test database name and confirmation.");
    if (!window.isSecureContext) return warn("Use a secure local session.");
    pending.current = true;
    set(true);
    warn("");
    try {
      const request = {
        backupHistoryId: row.backupHistoryId,
        confirmRestore: true,
        confirmDatabaseName: testTarget,
        password: field.password.value,
      };
      field.password.value = "";
      const { data } = await api.post("/backups/restore/authorize", request);
      if (!checkAuth(data, row.backupHistoryId))
        return warn(
          "Unexpected authorization response. Stop and inspect the API.",
        );
      show(data);
    } catch (e) {
      warn(
        "Authorization failed. " +
          (e.response
            ? "HTTP " + e.response.status + "."
            : "Check the API before trying again."),
      );
    } finally {
      pending.current = false;
      set(false);
    }
  }
  return (
    <details className="border-t border-border pt-4">
      <summary className="cursor-pointer font-semibold">
        Offline restore authorization · Test only
      </summary>
      <p className="my-3">
        This issues a temporary authorization for the offline tool. It does not
        replace any database. Use only with the isolated API. Never share the
        authorization ID.
      </p>
      {out ? (
        <div className="space-y-2">
          <p>Target · {out.targetDatabase}</p>
          <p>Expires · {out.expiresAtUtc}</p>
          <code className="break-all">{out.authorizationId}</code>
        </div>
      ) : (
        <form className="space-y-3" onSubmit={authorize}>
          <Field
            label={"Type " + testTarget}
            name="database"
            autoComplete="off"
            required
          />
          <Field
            label="Administrator password"
            type="password"
            name="password"
            required
            maxLength={256}
            autoComplete="current-password"
          />
          <label className="block">
            <input name="confirmed" type="checkbox" required /> I intend to
            authorize this backup for an isolated test restore.
          </label>
          <button className={btn} disabled={busy}>
            Request test authorization
          </button>
        </form>
      )}
      <Alert text={error} />
    </details>
  );
}
function Details({ id, close, refresh }) {
  const path = "/backups/" + id;
  const [v, reload] = useState(0),
    [busy, set] = useState(false),
    [error, warn] = useState(""),
    [message, tell] = useState(""),
    [verified, mark] = useState(null);
  const pending = useRef(false);
  const { data: r, error: failure } = useRead(path + "#" + v);
  async function act(verify) {
    if (pending.current || !r || r.backupHistoryId !== id) return;
    if (
      !verify &&
      !window.confirm("Protect this backup from retention cleanup?")
    )
      return;
    pending.current = true;
    set(true);
    mark(null);
    warn("");
    tell("");
    try {
      if (verify) {
        const { data } = await api.post(path + "/verify", null, long);
        if (
          data?.backupHistoryId !== id ||
          data.isVerified !== true ||
          data.failureCode
        )
          throw Error(
            "Verification failed. " +
              (data?.failureCode || "Review the package."),
          );
        mark(r.sha256Checksum);
        tell("Backup verified.");
      } else {
        await api.patch(path + "/protection", { isProtected: true });
        tell("Protection request saved.");
      }
    } catch (e) {
      warn(e.response?.data?.error || problem(e));
    } finally {
      reload((n) => n + 1);
      refresh();
      pending.current = false;
      set(false);
    }
  }
  return (
    <Dialog title="Backup details" busy={busy} close={close}>
      <Alert text={failure || error} />
      {message && <p className="text-green-700">{message}</p>}
      {!r ? (
        !failure && "Loading…"
      ) : r.backupHistoryId !== id ? (
        "Unexpected backup ID."
      ) : (
        <div className="space-y-4 text-sm">
          <dl className="grid gap-3 rounded-lg bg-slate-50 p-4 sm:grid-cols-2">
            {[
              ["Backup ID", id],
              ["Database", r.databaseName || "Unavailable"],
              ["File", r.backupFileName],
              ["Type", types[r.backupType]],
              ["Status", statuses[r.status]],
              ["Size (bytes)", r.fileSizeBytes],
              ["Verified at", r.verifiedAt],
              ["Protected", r.isProtected],
              ["Encrypted", r.isEncrypted],
              ["SHA-256", r.sha256Checksum],
              ["Failure code", r.failureCode],
            ].map(([k, val]) => (
              <div key={k}>
                <dt className="text-muted">{k}</dt>
                <dd className="break-all">
                  {typeof val === "boolean"
                    ? val
                      ? "Yes"
                      : "No"
                    : (val ?? "—")}
                </dd>
              </div>
            ))}
          </dl>
          {r.status === 3 && r.isSuccessful && (
            <div className="flex gap-2">
              <button
                className={blue}
                disabled={busy}
                onClick={() => act(true)}
              >
                {busy ? "Working…" : "Verify backup"}
              </button>
              {!r.isProtected && (
                <button
                  className={btn}
                  disabled={busy}
                  onClick={() => act(false)}
                >
                  Protect backup
                </button>
              )}
            </div>
          )}
          {import.meta.env.DEV && (eligible(r) && verified === r.sha256Checksum && !busy ? (
            <Authorization row={r} />
          ) : (
            <p className="text-muted">
              Test authorization requires a protected manual database-only
              package verified here. Database replacement remains offline.
            </p>
          ))}
        </div>
      )}
    </Dialog>
  );
}
export default function Backups() {
  const [page, move] = useState(1),
    [v, reload] = useState(0),
    [id, view] = useState(null),
    [busy, set] = useState(false),
    [error, warn] = useState(""),
    [message, tell] = useState(""),
    [locked, lock] = useState(false);
  const pending = useRef(false);
  const { data, error: failure } = useRead(
    "/backups?page=" + page + "&pageSize=10#" + v,
  );
  const refresh = () => reload((n) => n + 1);
  async function create() {
    if (
      pending.current ||
      locked ||
      !window.confirm(
        "Create a protected backup of the database connected to this API? Confirm the API target first.",
      )
    )
      return;
    pending.current = true;
    set(true);
    warn("");
    tell("");
    try {
      const { data: r } = await api.post(
        "/backup-operations/create",
        { isProtected: true },
        long,
      );
      if (!r?.backupHistoryId) {
        lock(true);
        throw Error("No backup ID returned. Check history before retrying.");
      }
      if (r.status !== 3 || r.failureCode) {
        lock(true);
        throw Error(
          "Backup " +
            r.backupHistoryId +
            " · " +
            (statuses[r.status] || "Unknown") +
            " " +
            (r.failureCode || "") +
            ". Check history.",
        );
      }
      tell(
        "Protected backup requested. Confirm protection and verify the package in Details.",
      );
      move(1);
      view(r.backupHistoryId);
    } catch (e) {
      if (
        e.isAxiosError &&
        (!e.response || e.response.status >= 500 || e.response.status === 408)
      )
        lock(true);
      warn(e.response?.status === 503 && e.response.data?.message === "Backup creation is not enabled."
        ? "Manual backups are disabled on the API host. Check Backups:EnableApiCreation, then restart the API and reload this page."
        : e.response?.data?.error || problem(e));
    } finally {
      refresh();
      pending.current = false;
      set(false);
    }
  }
  return (
    <section className={box + " space-y-4"}>
      <div className="flex flex-wrap gap-2 items-center">
        <h2 className="mr-auto font-semibold">Backup history</h2>
        <button className={btn} onClick={refresh} disabled={busy}>
          Refresh
        </button>
        <button
          className={blue}
          disabled={busy || locked || !Array.isArray(data?.items)}
          onClick={create}
        >
          {busy ? "Creating backup…" : "Create protected backup"}
        </button>
      </div>
      <p className="text-sm text-muted">
        Check the connected database before creating a backup.
        If a request times out, inspect history and server logs before retrying.
      </p>
      <Alert text={error || failure} />
      {message && <p role="status">{message}</p>}
      {data && Array.isArray(data.items) ? (
        <>
          {data.items.length ? (
            <Table
              rows={data.items}
              cols={[
                [
                  "Started",
                  (r) => r.backupStartedAt?.slice(0, 19).replace("T", " "),
                ],
                ["Type", (r) => types[r.backupType]],
                ["Status", (r) => statuses[r.status]],
                ["Verified", (r) => (r.isVerified ? "Yes" : "No")],
                ["Protected", (r) => (r.isProtected ? "Yes" : "No")],
                [
                  "Action",
                  (r) => (
                    <button
                      disabled={busy}
                      className={link}
                      onClick={() => view(r.backupHistoryId)}
                    >
                      Details
                    </button>
                  ),
                ],
              ]}
            />
          ) : (
            <p>No backups on this page.</p>
          )}
          <div className="flex justify-between items-center text-sm">
            <button
              disabled={busy || page === 1}
              className={btn}
              onClick={() => move(page - 1)}
            >
              Previous
            </button>
            {data.totalCount} records · Page {page}
            <button
              className={btn}
              disabled={busy || page * data.pageSize >= data.totalCount}
              onClick={() => move(page + 1)}
            >
              Next
            </button>
          </div>
        </>
      ) : (
        !failure && (data ? "Unexpected backup response." : "Loading…")
      )}
      {id && <Details id={id} close={() => view(null)} refresh={refresh} />}
    </section>
  );
}
