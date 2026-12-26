import { useState } from "react";
import api from "../../services/api";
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
  useRead,
  problem,
} from "../buying/Shared";
import { localTime } from "../buying/amounts";

const customerFields = [
  ["customerName", "Customer name", 200],
  ["mobileNumber", "Mobile number", 30],
  ["email", "Email", 254],
  ["address", "Address", 500],
  ["vatin", "VATIN", 50],
  ["notes", "Notes", 1000],
];
const vehicleFields = [
  ["registrationNumber", "Registration number", 50],
  ["manufacturer", "Manufacturer", 100],
  ["vehicleName", "Vehicle name", 150],
];
function oman(iso) {
  if (!iso) return "—";
  const d = new Date(/Z$|[+-]\d\d:\d\d$/i.test(iso) ? iso : iso + "Z");
  return Number.isFinite(+d) ? localTime(d) : "";
}
function reading(n) {
  return Number.isSafeInteger(n) ? n.toLocaleString("en-GB") : "—";
}
function Editor({ vehicle, path, task, close, done }) {
  const { action, row, visit } = task;
  const editing = action === "Edit",
    form = editing || action === "Add";
  const fields = visit ? [] : vehicle ? vehicleFields : customerFields;
  const showVisit = visit || (vehicle && action === "Add");
  const title =
    action + " " + (visit ? "visit" : vehicle ? "vehicle" : "customer");
  const id = visit
    ? row?.vehicleVisitId
    : vehicle
      ? row?.vehicleId
      : row?.customerId;
  const [busy, setBusy] = useState(false),
    [error, warn] = useState(""),
    [locked, lock] = useState(false);
  async function submit(e) {
    e.preventDefault();
    if (busy || locked) return;
    const f = new FormData(e.currentTarget);
    const text = (k) => f.get(k)?.trim() || null;
    warn("");
    try {
      const url = path + "/" + id;
      if (action === "Restore" || action === "Delete") {
        setBusy(true);
        if (action === "Restore") await api.patch(url + "/restore");
        else await api.delete(url);
      } else {
        const body = {};
        for (const [k, label] of fields) {
          body[k] = text(k);
          if ((vehicle || k === "customerName") && !body[k])
            throw Error(label + " is required.");
        }
        if (vehicle && !visit) body.model = Number(text("model"));
        if (editing && !visit) body.isActive = f.has("active");
        if (showVisit) {
          const n = text("odometer");
          if (!/^\d+$/.test(n) || !Number.isSafeInteger(Number(n)))
            throw Error("Enter a non-negative whole odometer reading.");
          body.odometer = Number(n);
          const when = text("visitDate");
          const date = new Date(when + ":00+04:00");
          if (!Number.isFinite(+date) || date > Date.now())
            throw Error("Choose a valid Oman time up to now.");
          body.visitDate =
            editing && oman(row.visitDate) === when
              ? /Z$|[+-]\d\d:\d\d$/i.test(row.visitDate)
                ? row.visitDate
                : row.visitDate + "Z"
              : date.toISOString();
          body.notes = text("notes");
        }
        setBusy(true);
        if (editing) await api.put(url, body);
        else await api.post(path, body);
      }
      done(action);
    } catch (e) {
      const unknown =
        e.isAxiosError &&
        (!e.response || e.response.status >= 500 || e.response.status === 408);
      lock(!!unknown);
      warn(
        unknown
          ? "Result uncertain. Close and refresh the list before trying again."
          : problem(e),
      );
    } finally {
      setBusy(false);
    }
  }
  return (
    <Dialog title={title} busy={busy} close={close}>
      <form onSubmit={submit}>
        <fieldset disabled={busy || locked} className="space-y-4">
          {form ? (
            <div className="grid gap-4 sm:grid-cols-2">
              {fields.map(([k, label, len]) => (
                <Field
                  key={k}
                  label={label}
                  name={k}
                  defaultValue={row?.[k] ?? ""}
                  required={vehicle || k === "customerName"}
                  maxLength={len}
                  type={
                    k === "email"
                      ? "email"
                      : k === "mobileNumber"
                        ? "tel"
                        : "text"
                  }
                />
              ))}
              {vehicle && !visit && (
                <Field
                  label="Model year"
                  name="model"
                  type="number"
                  min="1900"
                  max={localTime().slice(0, 4)}
                  required
                  defaultValue={row?.model}
                />
              )}
              {editing && !visit && (
                <label className="flex gap-2 items-center text-sm">
                  <input
                    type="checkbox"
                    name="active"
                    defaultChecked={row.isActive}
                  />{" "}
                  Active
                </label>
              )}
              {showVisit && (
                <>
                  {!visit && (
                    <h3 className="font-semibold sm:col-span-2">First visit</h3>
                  )}
                  <Field
                    label="Odometer"
                    name="odometer"
                    inputMode="numeric"
                    required
                    defaultValue={row?.odometer}
                  />
                  <Field
                    label="Visit time (Oman)"
                    name="visitDate"
                    type="datetime-local"
                    required
                    defaultValue={row ? oman(row.visitDate) : localTime()}
                  />
                  <Field
                    label="Visit notes"
                    name="notes"
                    maxLength={1000}
                    defaultValue={row?.notes ?? ""}
                  />
                </>
              )}
            </div>
          ) : (
            <p>
              {action} {row.customerName || row.registrationNumber}?
            </p>
          )}
          <Alert text={error} />
          <div className="flex justify-end">
            <button
              className={
                action === "Delete"
                  ? "rounded-lg bg-red-600 text-white px-4 py-2"
                  : blue
              }
            >
              {busy ? "Saving…" : form ? "Save" : action}
            </button>
          </div>
        </fieldset>
      </form>
    </Dialog>
  );
}
function Visits({ vehicle, close, refresh }) {
  const path = "/v1/vehicles/" + vehicle.vehicleId + "/visits";
  const [task, open] = useState(null),
    [page, setPage] = useState(1),
    [version, reload] = useState(0);
  const { data, error } = useRead(
    path + "?page=" + page + "&pageSize=10#" + version,
  );
  function update() {
    reload((n) => n + 1);
    refresh();
  }
  return (
    <Dialog title={"Visits · " + vehicle.registrationNumber} close={close}>
      <div className="space-y-4">
        <div className="flex flex-wrap items-center gap-2">
          <p className="mr-auto">
            {vehicle.manufacturer} {vehicle.vehicleName} · {vehicle.model}
          </p>
          <button className={btn} onClick={update}>
            Refresh
          </button>
          {vehicle.isActive && (
            <button
              className={blue}
              onClick={() => open({ action: "Add", visit: true })}
            >
              + Add visit
            </button>
          )}
        </div>
        {error ? (
          <Alert text={error} />
        ) : !data ? (
          "Loading…"
        ) : !Array.isArray(data.items) ? (
          <Alert text="Unexpected visit format." />
        ) : (
          <>
            {data.items.length ? (
              <Table
                rows={data.items}
                cols={[
                  ["Oman time", (r) => oman(r.visitDate).replace("T", " ")],
                  ["Odometer", (r) => reading(r.odometer)],
                  ["Distance", (r) => reading(r.distanceSincePreviousVisit)],
                  [
                    "Notes",
                    (r) => (
                      <span className="block max-w-48 whitespace-normal break-words">
                        {r.notes || "—"}
                      </span>
                    ),
                  ],
                  [
                    "Action",
                    (row) =>
                      vehicle.isActive ? (
                        <button
                          className={link}
                          onClick={() =>
                            open({ action: "Edit", row, visit: true })
                          }
                        >
                          Edit visit
                        </button>
                      ) : (
                        "—"
                      ),
                  ],
                ]}
              />
            ) : (
              <p>No visits found.</p>
            )}
            <div className="flex items-center justify-between text-sm">
              <button
                className={btn}
                disabled={page === 1}
                onClick={() => setPage(page - 1)}
              >
                Previous
              </button>
              {data.totalCount} visits
              <button
                className={btn}
                disabled={page * 10 >= data.totalCount}
                onClick={() => setPage(page + 1)}
              >
                Next
              </button>
            </div>
          </>
        )}
      </div>
      {task && (
        <Editor
          task={task}
          path={path}
          vehicle
          close={() => open(null)}
          done={(a) => {
            open(null);
            if (a === "Add") setPage(1);
            update();
          }}
        />
      )}
    </Dialog>
  );
}
export default function Records({ vehicle = false }) {
  const path = vehicle ? "/v1/vehicles" : "/v1/customers";
  const [view, filter] = useState("Current"),
    [task, open] = useState(null),
    [message, tell] = useState(""),
    [version, reload] = useState(0);
  const refresh = () => reload((v) => v + 1);
  const filters =
    view === "Include deleted"
      ? { includeDeleted: true }
      : view === "Current"
        ? {}
        : { isActive: view === "Active" };
  const cols = vehicle
    ? [
        ["Registration", (r) => <strong>{r.registrationNumber}</strong>],
        ["Vehicle", (r) => r.manufacturer + " " + r.vehicleName],
        ["Model year", (r) => r.model],
        ["Odometer", (r) => reading(r.odometer)],
        ["Last visit (Oman)", (r) => oman(r.lastVisitedAt).replace("T", " ")],
      ]
    : [
        ["Customer", (r) => <strong>{r.customerName}</strong>],
        ["Mobile", (r) => r.mobileNumber],
        ["Email", (r) => r.email],
        ["VATIN", (r) => r.vatin],
      ];
  function done(a) {
    open(null);
    tell(
      {
        Add: "Record created.",
        Edit: "Changes saved.",
        Restore: "Record restored.",
        Delete: "Record deleted. Select Include deleted to restore it.",
      }[a],
    );
    filter("Current");
    refresh();
  }
  return (
    <div className="space-y-5">
      <div className="flex flex-wrap gap-3 items-center">
        <h1 className="mr-auto text-2xl font-bold">
          {vehicle ? "Vehicles" : "Customers"}
        </h1>
        <button className={btn} onClick={refresh}>
          Refresh
        </button>
        <button className={blue} onClick={() => open({ action: "Add" })}>
          + Add {vehicle ? "vehicle" : "customer"}
        </button>
      </div>
      {message && (
        <p role="status" className="text-green-700">
          {message}
        </p>
      )}
      <section className={box + " space-y-4"}>
        <div className="max-w-xs">
          <select
            className={input}
            aria-label="Record status"
            value={view}
            onChange={(e) => {
              filter(e.target.value);
              tell("");
            }}
          >
            {["Current", "Active", "Inactive", "Include deleted"].map((s) => (
              <option key={s}>{s}</option>
            ))}
          </select>
        </div>
        <List
          key={view}
          path={path}
          filters={filters}
          version={version}
          render={(rows) => (
            <Table
              rows={rows}
              cols={[
                ...cols,
                [
                  "Status",
                  (r) => (
                    <span
                      className={
                        r.isDeleted
                          ? "text-red-700"
                          : r.isActive
                            ? "text-green-700"
                            : "text-muted"
                      }
                    >
                      {r.isDeleted
                        ? "Deleted"
                        : r.isActive
                          ? "Active"
                          : "Inactive"}
                    </span>
                  ),
                ],
                [
                  "Actions",
                  (row) => (
                    <div className="space-x-3">
                      {(row.isDeleted
                        ? ["Restore"]
                        : vehicle
                          ? ["Visits", "Edit", "Delete"]
                          : ["Edit", "Delete"]
                      ).map((action) => (
                        <button
                          key={action}
                          className={
                            action === "Delete" ? "text-red-700" : link
                          }
                          onClick={() => open({ action, row })}
                        >
                          {action}
                        </button>
                      ))}
                    </div>
                  ),
                ],
              ]}
            />
          )}
        />
      </section>
      {task &&
        (task.action === "Visits" ? (
          <Visits
            vehicle={task.row}
            close={() => open(null)}
            refresh={refresh}
          />
        ) : (
          <Editor
            vehicle={vehicle}
            path={path}
            task={task}
            close={() => open(null)}
            done={done}
          />
        ))}
    </div>
  );
}
