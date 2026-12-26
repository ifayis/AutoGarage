import { useState } from "react";
import api from "../../services/api";
import {
  Dialog,
  Field,
  List,
  Table,
  Alert,
  blue,
  btn,
  box,
  link,
  problem,
  useRead,
} from "./Shared";
const fields = [
  ["companyName", "Company name", 200],
  ["contactPerson", "Contact person", 150],
  ["mobile", "Mobile", 30],
  ["email", "Email", 254],
  ["vatin", "VATIN", 50],
  ["crNumber", "CR number", 50],
  ["address", "Address", 500],
  ["notes", "Notes", 1000],
];
function SupplierDialog({ task, close, done }) {
  const { action, row } = task;
  const [busy, set] = useState(false),
    [error, warn] = useState("");
  const path = "/suppliers/" + row?.supplierId;
  const read = useRead(action === "Edit" ? path : null);
  const d = action === "Edit" ? read.data : {};
  const edit = action === "Edit" || action === "Add";
  async function submit(e) {
    e.preventDefault();
    if (busy) return;
    const f = new FormData(e.currentTarget);
    set(true);
    warn("");
    try {
      if (edit) {
        const body = Object.fromEntries(
          fields.map(([k]) => [k, f.get(k).trim() || null]),
        );
        if (!body.companyName || body.companyName.length < 2)
          throw Error("Company name needs at least two characters.");
        body.isActive = f.has("isActive");
        if (row) await api.put(path, body);
        else await api.post("/suppliers", body);
      } else if (action === "Delete") await api.delete(path);
      else await api.post(path + "/restore");
      done(action);
    } catch (e) {
      warn(problem(e));
      set(false);
    }
  }
  return (
    <Dialog title={action + " supplier"} close={close} busy={busy}>
      <Alert text={read.error} />
      {d && (
        <form onSubmit={submit} className="space-y-4">
          {edit ? (
            <fieldset disabled={busy} className="grid gap-4 sm:grid-cols-2">
              {fields.map(([k, label, n]) => (
                <Field
                  key={k}
                  label={label}
                  name={k}
                  defaultValue={d[k] ?? ""}
                  type={k === "email" ? "email" : "text"}
                  required={k === "companyName"}
                  maxLength={n}
                />
              ))}
              <label>
                <input
                  type="checkbox"
                  name="isActive"
                  defaultChecked={d.isActive ?? true}
                />{" "}
                Active
              </label>
            </fieldset>
          ) : (
            <p>
              {action} {row.companyName}?
            </p>
          )}
          <Alert text={error} />
          <button className={blue} disabled={busy}>
            {busy ? "Saving…" : edit ? "Save supplier" : action}
          </button>
        </form>
      )}
    </Dialog>
  );
}
export default function Suppliers() {
  const [deleted, tab] = useState(false),
    [task, open] = useState(null),
    [v, refresh] = useState(0),
    [message, tell] = useState("");
  function done(a) {
    open(null);
    tab(a === "Delete");
    tell(
      {
        Add: "Supplier created",
        Edit: "Supplier updated",
        Delete: "Moved to Deleted",
        Restore: "Supplier restored",
      }[a],
    );
    refresh((n) => n + 1);
  }
  return (
    <div className="space-y-4">
      <div className="flex items-center justify-between">
        <h2 className="text-2xl font-bold">Suppliers</h2>
        <button className={blue} onClick={() => open({ action: "Add" })}>
          + Add supplier
        </button>
      </div>
      {message && (
        <p role="status" className="text-green-700">
          {message}
        </p>
      )}
      <section className={box}>
        <div className="mb-4 flex gap-2">
          {["Current", "Deleted"].map((x, i) => (
            <button
              key={x}
              className={deleted === !!i ? blue : btn}
              onClick={() => {
                tab(!!i);
                tell("");
              }}
            >
              {x}
            </button>
          ))}
        </div>
        <List
          key={String(deleted) + v}
          path={deleted ? "/suppliers/deleted" : "/suppliers"}
          render={(rows) => (
            <Table
              rows={rows}
              cols={[
                ["Company", (r) => r.companyName],
                ["Contact", (r) => r.contactPerson],
                ["Mobile", (r) => r.mobile],
                ["Email", (r) => r.email],
                [
                  "Status",
                  (r) =>
                    deleted ? "Deleted" : r.isActive ? "Active" : "Inactive",
                ],
                [
                  "Actions",
                  (r) => (
                    <div className="space-x-3">
                      {(deleted ? ["Restore"] : ["Edit", "Delete"]).map(
                        (action) => (
                          <button
                            key={action}
                            className={
                              action === "Delete" ? "text-red-600" : link
                            }
                            onClick={() => open({ row: r, action })}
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
      </section>
      {task && (
        <SupplierDialog task={task} close={() => open(null)} done={done} />
      )}
    </div>
  );
}
