import { useState } from "react";
import { Link } from "react-router-dom";
import api from "../../services/api";
import {
  blue,
  btn,
  box,
  link,
  List,
  Table,
  Field,
  Dialog,
  Alert,
  useRead,
  problem,
} from "../buying/Shared";

const rooms = "/v1/store-rooms",
  places = "/v1/store-room-locations";
const roomFields = [
  ["roomName", "Room name", 150],
  ["description", "Description", 1000],
];
const locationFields = [
  ["locationCode", "Location code", 100],
  ["rackNumber", "Rack", 50],
  ["shelfNumber", "Shelf", 50],
  ["binNumber", "Bin", 50],
  ["locationNotes", "Notes", 1000],
];
function useSave() {
  const [busy, set] = useState(false),
    [error, warn] = useState(""),
    [unknown, lock] = useState(false);
  async function run(job) {
    if (busy || unknown) return;
    set(true);
    warn("");
    try {
      await job();
    } catch (e) {
      if (
        e.isAxiosError &&
        (!e.response || e.response.status >= 500 || e.response.status === 408)
      ) {
        lock(true);
        warn("Result uncertain. Close and refresh before trying again.");
      } else warn(problem(e));
    } finally {
      set(false);
    }
  }
  return { busy, disabled: busy || unknown, error, run };
}
function Picker({ room, choose, close }) {
  return (
    <Dialog
      title={room ? "Choose store room" : "Choose location"}
      close={close}
    >
      <List
        path={room ? rooms : places}
        filters={{ isActive: true, includeDeleted: false }}
        render={(rows) => (
          <Table
            rows={rows}
            cols={[
              ["Room", (r) => r.roomName],
              ...(room
                ? []
                : [
                    ["Location", (r) => r.locationCode],
                    [
                      "Rack / shelf / bin",
                      (r) =>
                        [r.rackNumber, r.shelfNumber, r.binNumber]
                          .map((x) => x || "—")
                          .join(" / "),
                    ],
                  ]),
              [
                "Action",
                (r) => (
                  <button
                    className={link}
                    disabled={!r.isActive || r.isDeleted}
                    onClick={() => choose(r)}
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
  );
}
function Editor({ place, task, close, done }) {
  const { action, row } = task;
  const [picker, pick] = useState(false),
    [room, select] = useState(row);
  const { busy, disabled, error, run } = useSave();
  const fields = place ? locationFields : roomFields;
  const title = action + (place ? " location" : " store room");
  const base = place ? places : rooms;
  const path =
    base + "/" + (place ? row?.storeRoomLocationId : row?.storeRoomId);
  const editing = action === "Edit" || action === "Add";
  function save(e) {
    e.preventDefault();
    const f = new FormData(e.currentTarget);
    run(async () => {
      if (editing) {
        const body = Object.fromEntries(
          fields.map(([k]) => [k, f.get(k).trim() || null]),
        );
        if (place) {
          if (!room?.storeRoomId || !body.locationCode)
            throw Error("Choose a room and enter a location code.");
          body.storeRoomId = room.storeRoomId;
        } else if (!body.roomName || body.roomName.length < 2)
          throw Error("Enter at least two characters for the room name.");
        body.isActive = f.has("active");
        if (row) await api.put(path, body);
        else await api.post(base, body);
      } else if (action === "Delete") await api.delete(path);
      else await api.patch(path + "/restore");
      done();
    });
  }
  return (
    <Dialog title={title} busy={busy} close={close}>
      <form onSubmit={save}>
        <fieldset className="space-y-4" disabled={disabled}>
          {editing ? (
            <>
              {place && (
                <div>
                  <p className="mb-1 text-sm">Store room</p>
                  <button
                    type="button"
                    className={btn}
                    onClick={() => pick(true)}
                  >
                    {room?.roomName || "Choose store room"}
                  </button>
                </div>
              )}
              {fields.map(([k, label, n], i) => (
                <Field
                  key={k}
                  name={k}
                  label={label}
                  required={!i}
                  maxLength={n}
                  defaultValue={row?.[k] ?? ""}
                />
              ))}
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
            <p>
              {action} {row.roomName} {place && row.locationCode}?
            </p>
          )}
          <Alert text={error} />
          <button className={blue}>
            {busy ? "Saving…" : editing ? "Save" : action}
          </button>
        </fieldset>
      </form>
      {picker && (
        <Picker
          room
          close={() => pick(false)}
          choose={(r) => {
            select(r);
            pick(false);
          }}
        />
      )}
    </Dialog>
  );
}
export default function Storage({ place }) {
  const [deleted, tab] = useState(false),
    [task, open] = useState(null),
    [version, refresh] = useState(0),
    [message, tell] = useState("");
  const title = place ? "Locations" : "Store rooms";
  const cols = place
    ? [
        ["Room", (r) => r.roomName],
        ["Location", (r) => r.locationCode],
        ["Rack", (r) => r.rackNumber],
        ["Shelf", (r) => r.shelfNumber],
        ["Bin", (r) => r.binNumber],
        ["Products", (r) => r.assignedProductCount],
      ]
    : [
        ["Room", (r) => r.roomName],
        ["Description", (r) => r.description],
        ["Locations", (r) => r.totalLocations],
        ["Active locations", (r) => r.activeLocations],
      ];
  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-center gap-3">
        <h1 className="mr-auto text-2xl font-bold">{title}</h1>
        <button className={btn} onClick={() => refresh((v) => v + 1)}>
          Refresh
        </button>
        <button className={blue} onClick={() => open({ action: "Add" })}>
          + Add {place ? "location" : "store room"}
        </button>
      </div>
      <nav className="flex flex-wrap gap-2">
        <Link className={btn} to="/inventory">
          All stock
        </Link>
        <Link className={place ? btn : blue} to="/store-rooms">
          Store rooms
        </Link>
        <Link className={place ? blue : btn} to="/store-room-locations">
          Locations
        </Link>
      </nav>
      {message && (
        <p className="text-green-700" role="status">
          {message}
        </p>
      )}
      <section className={box + " space-y-4"}>
        <div className="flex gap-2">
          {["Current", "Deleted"].map((label, i) => (
            <button
              key={label}
              className={deleted === !!i ? blue : btn}
              onClick={() => {
                tab(!!i);
                tell("");
              }}
            >
              {label}
            </button>
          ))}
        </div>
        <List
          key={String(deleted) + version}
          path={place ? places : rooms}
          filters={{ includeDeleted: deleted }}
          render={(rows) => (
            <Table
              rows={rows}
              cols={[
                ...cols,
                [
                  "Status",
                  (r) =>
                    r.isDeleted
                      ? "Deleted"
                      : r.isActive
                        ? "Active"
                        : "Inactive",
                ],
                [
                  "Actions",
                  (row) => (
                    <div className="space-x-3">
                      {(row.isDeleted ? ["Restore"] : ["Edit", "Delete"]).map(
                        (action) => (
                          <button
                            className={
                              action === "Delete" ? "text-red-700" : link
                            }
                            key={action}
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
      </section>
      {task && (
        <Editor
          place={place}
          task={task}
          close={() => open(null)}
          done={() => {
            tell(
              {
                Add: "Created",
                Edit: "Updated",
                Delete: "Moved to Deleted",
                Restore: "Restored",
              }[task.action] + ".",
            );
            tab(task.action === "Delete");
            open(null);
            refresh((v) => v + 1);
          }}
        />
      )}
    </div>
  );
}

export function Assignments({ product, changed }) {
  const [v, reload] = useState(0),
    [picker, pick] = useState(false),
    [choice, choose] = useState(null);
  const { busy, disabled, error, run } = useSave();
  const path = "/v1/products/" + product.productId + "/locations";
  const { data, error: readError } = useRead(path + "#" + v);
  function mutate(job) {
    run(async () => {
      await job();
      choose(null);
      reload((n) => n + 1);
      changed();
    });
  }
  return (
    <section className="my-5 space-y-3 text-sm">
      <h3 className="font-semibold">Storage locations</h3>
      <Alert text={error || readError} />
      {Array.isArray(data) ? (
        <fieldset disabled={disabled} className="space-y-3">
          {!data.length && <p>No location assigned.</p>}
          {data.map((l) => (
            <div
              className="flex flex-wrap items-center gap-3 border-b border-border pb-2"
              key={l.productLocationId}
            >
              <span className="mr-auto">
                {[
                  l.roomName,
                  l.locationCode,
                  l.rackNumber && "Rack " + l.rackNumber,
                  l.shelfNumber && "Shelf " + l.shelfNumber,
                  l.binNumber && "Bin " + l.binNumber,
                ]
                  .filter(Boolean)
                  .join(" · ")}
              </span>
              {l.isPrimary ? (
                <strong className="text-green-700">Primary</strong>
              ) : (
                <button
                  className={link}
                  onClick={() =>
                    mutate(() =>
                      api.patch(path + "/" + l.productLocationId + "/primary"),
                    )
                  }
                >
                  Make primary
                </button>
              )}
              <button
                className="text-red-700"
                onClick={() => {
                  if (
                    window.confirm(
                      "Remove the assignment to " +
                        l.locationCode +
                        " from this product?",
                    )
                  )
                    mutate(() => api.delete(path + "/" + l.productLocationId));
                }}
              >
                Unassign
              </button>
            </div>
          ))}
          <button className={btn} onClick={() => pick(true)}>
            {choice
              ? choice.roomName + " · " + choice.locationCode
              : "Choose location"}
          </button>
          {choice &&
            (data.some(
              (l) => l.storeRoomLocationId === choice.storeRoomLocationId,
            ) ? (
              <p>Already assigned.</p>
            ) : (
              <form
                key={choice.storeRoomLocationId}
                className="flex items-center gap-3"
                onSubmit={(e) => {
                  e.preventDefault();
                  const isPrimary = new FormData(e.currentTarget).has(
                    "primary",
                  );
                  mutate(() =>
                    api.post(path, {
                      storeRoomLocationId: choice.storeRoomLocationId,
                      isPrimary,
                    }),
                  );
                }}
              >
                <label>
                  <input
                    type="checkbox"
                    name="primary"
                    defaultChecked={!data.length}
                  />{" "}
                  Primary location
                </label>
                <button className={blue}>Assign location</button>
              </form>
            ))}
          {busy && "Saving…"}
        </fieldset>
      ) : (
        !readError && (
          <p>{data ? "Unexpected location response." : "Loading…"}</p>
        )
      )}
      {picker && (
        <Picker
          choose={(r) => {
            choose(r);
            pick(false);
          }}
          close={() => pick(false)}
        />
      )}
    </section>
  );
}
