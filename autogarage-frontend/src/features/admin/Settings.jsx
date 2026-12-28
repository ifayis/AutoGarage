import { useState, useEffect, useRef } from "react";
import api from "../../services/api";
import { localTime } from "../buying/amounts";
import { label } from "../finance/model";
import {
  Alert,
  Field,
  blue,
  btn,
  box,
  input,
  Table,
  useRead,
  problem,
} from "../buying/Shared";
import { schema, settingBody, choices, previewNumber, initializeSchedule, missingSettings } from "./model";
const root = "/v1/settings/";
function useAction() {
  const [busy, set] = useState(false),
    [error, warn] = useState(""),
    [locked, lock] = useState(false);
  const pending = useRef(false);
  async function run(fn) {
    if (pending.current || locked) return;
    pending.current = true;
    set(true);
    warn("");
    try {
      await fn();
    } catch (e) {
      const uncertain =
        e.isAxiosError &&
        (!e.response || e.response.status >= 500 || e.response.status === 408);
      lock(!!uncertain);
      warn(
        uncertain
          ? "Result uncertain. Reload and verify before trying again."
          : e.response?.data?.error || problem(e),
      );
    } finally {
      pending.current = false;
      set(false);
    }
  }
  return { busy, error, run, locked };
}
function Logo({ exists, done }) {
  const [url, show] = useState(""),
    [failed, fail] = useState(false);
  const { run, busy, error, locked } = useAction();
  const path = root + "company/logo";
  useEffect(() => {
    if (!exists) return;
    const ctrl = new AbortController();
    let src;
    api
      .get(path, { responseType: "blob", signal: ctrl.signal })
      .then(({ data }) => {
        if (ctrl.signal.aborted) return;
        if (!["image/png", "image/jpeg"].includes(data.type)) throw Error();
        src = URL.createObjectURL(data);
        show(src);
      })
      .catch(() => {
        if (!ctrl.signal.aborted) fail(true);
      });
    return () => {
      ctrl.abort();
      if (src) URL.revokeObjectURL(src);
    };
  }, [exists, path]);
  return (
    <section className={box + " space-y-3"}>
      <h2 className="font-semibold">Company logo</h2>
      {url && (
        <img src={url} alt="Company logo" className="max-h-24 max-w-full" />
      )}
      {failed && <p>Preview unavailable.</p>}
      <p className="text-sm text-muted">
        PNG or JPEG, up to 2 MB and 2048 × 2048 pixels. Save company edits
        first.
      </p>
      <form
        onSubmit={(e) => {
          e.preventDefault();
          const f = new FormData(e.currentTarget);
          run(async () => {
            const file = f.get("file");
            if (
              !file?.size ||
              file.size > 2097152 ||
              !["image/jpeg", "image/png"].includes(file.type)
            )
              throw Error("Choose a PNG or JPEG up to 2 MB.");
            const img = await createImageBitmap(file);
            const large = img.width > 2048 || img.height > 2048;
            img.close();
            if (large) throw Error("Logo exceeds 2048 pixels.");
            if (exists && !window.confirm("Replace the current logo?")) return;
            await api.post(path, f);
            done("Logo saved.");
          });
        }}
      >
        <fieldset className="flex flex-wrap gap-3" disabled={busy || locked}>
          <input
            type="file"
            name="file"
            aria-label="Company logo"
            accept="image/png,image/jpeg"
            required
            className="max-w-full text-sm"
          />
          <button className={blue}>Upload logo</button>
          {exists && (
            <button
              type="button"
              className={btn + " text-red-700"}
              onClick={() => {
                if (window.confirm("Remove the current company logo?"))
                  run(async () => {
                    await api.delete(path);
                    done("Logo removed.");
                  });
              }}
            >
              Remove logo
            </button>
          )}
        </fieldset>
      </form>
      <Alert text={error} />
    </section>
  );
}
const descriptions = {
  company:
    "Use your company’s registered details. Taxable sales require a company VATIN.",
  invoice:
    "Changes apply to future documents. Saved invoice revisions retain their original details.",
  system:
    "These are server preferences. Existing screens may still use their own display defaults.",
  scheduling:
    "The API host must have its scheduler enabled for automatic runs. Saving a schedule does not start the service.",
  retention:
    "Review the current retention preview before shortening a period. Saving changes the policy for future cleanup.",
  vat: "Add a dated VAT configuration. Review the rate and effective date before saving.",
  "number-sequences":
    "INV-YYYYMM- and PUR-YYYYMM- follow the Windows date automatically. Each new month starts at 1. Other prefixes stay fixed. Save one form at a time.",
};
function Editor({ section, record, path, done }) {
  const { run, busy, error, locked } = useAction();
  const fields = Object.entries(schema[section]);
  const vat = section === "vat",
    sequence = section === "number-sequences";
  const [values, change] = useState(() =>
    Object.fromEntries(fields.map(([k]) => [k, record?.[k] ?? ""])),
  );
  const missing = fields.filter(
    ([k, s]) =>
      !vat &&
      ((s.type === "boolean" && typeof record[k] !== "boolean") ||
        (!s.nullable && record[k] == null)),
  );
  if (missing.length)
    return (
      <Alert
        text={
          "Incomplete settings response. Missing " +
          missing.map(([k]) => k).join(", ")
        }
      />
    );
  function submit(e) {
    e.preventDefault();
    run(async () => {
      const body = settingBody(section, values, record);
      if (
        !window.confirm(
          vat
            ? "Save " +
                body.vatRate +
                "% VAT, " +
                (body.isEnabled ? "enabled" : "disabled") +
                ", effective " +
                body.effectiveFrom +
                "?"
            : sequence && /^(INV|PUR)-[0-9]{6}-$/.test(body.prefix) ? "Use the current PC month automatically with at least " + body.numberLength + " digits? Both forms will reload." : sequence ? "Save " + body.prefix + " with at least " + body.numberLength + " digits? Both forms will reload."
            : "Save " + label(section) + " settings?",
        )
      )
        return;
      if (vat) await api.post(root + "vat", body);
      else {
        const current = (await api.get(path)).data;
        const latest = sequence
          ? current.find((x) => x.numberSequenceId === record.numberSequenceId)
          : current;
        if (!latest || fields.some(([k]) => latest[k] !== record[k]))
          throw Error("Settings changed elsewhere. Reload and review.");
        await api.put(
          sequence ? path + "/" + record.numberSequenceId : path,
          body,
        );
      }
      done("Settings saved.");
    });
  }
  return (
    <form className={box + " space-y-4"} onSubmit={submit}>
      {sequence && (
        <h2 className="font-semibold">
          {record.displayName || record.sequenceName} · Next{" "}
          {record.nextNumberPreview || "unavailable"}
          <span className="mt-2 block text-sm font-normal text-blue-700" aria-live="polite">
            {previewNumber(record, values) ? "Preview after saving · " + previewNumber(record, values) : "Save a valid prefix to see the next available number."}
          </span>
        </h2>
      )}
      {sequence && ["SalesInvoice", "Purchase"].includes(record.sequenceName) && (
        <div className="space-y-2 text-sm">
          <p className="font-medium">{/^(INV|PUR)-[0-9]{4}(0[1-9]|1[0-2])-?$/i.test(values.prefix.trim())
            ? "Automatic monthly numbering" : "Fixed prefix"}</p>
          
        </div>
      )}
      {section === "scheduling" && (
        <p className="text-sm">Time zone · {record.timeZone}</p>
      )}
      <fieldset
        className="grid min-w-0 gap-4 sm:grid-cols-2"
        disabled={busy || locked}
      >
        {fields.map(([k, s]) => {
          const title = label(k),
            v = values[k],
            set = (x) => change((old) => ({ ...old, [k]: x }));
          if (s.type === "boolean")
            return (
              <label key={k} className="flex items-center gap-2 text-sm">
                <input
                  type="checkbox"
                  checked={v === true}
                  onChange={(e) => set(e.target.checked)}
                />
                {title}
              </label>
            );
          const props = {
            className: input,
            value: v,
            onChange: (e) => {
              const value = e.target.value;
              if (sequence && k === "prefix" && /^(INV|PUR)-[0-9]{4}(0[1-9]|1[0-2])-?$/i.test(value.trim()))
                change(old => ({...old, prefix:value, numberLength:3}));
              else set(value);
            },
            required: !s.nullable,
            maxLength: s.maxLength,
          };
          return (
            <Field key={k} label={title}>
              {choices[k] ? (
                <select {...props}>
                  {!choices[k].map(String).includes(String(v)) && (
                    <option value={v} disabled>
                      {v || "Choose"}
                    </option>
                  )}
                  {choices[k].map((x) => (
                    <option key={x}>{x}</option>
                  ))}
                </select>
              ) : s.maxLength > 300 ? (
                <textarea {...props} rows={3} />
              ) : (
                <input
                  {...props}
                  type={
                    s.format === "date"
                      ? "date"
                      : s.format === "time"
                        ? "time"
                        : s.format === "email"
                          ? "email"
                          : s.type === "integer" || s.type === "number"
                            ? "number"
                            : "text"
                  }
                  min={s.minimum}
                  max={s.maximum}
                  step={
                    s.format === "time"
                      ? 1
                      : s.type === "number"
                        ? 0.01
                        : undefined
                  }
                />
              )}
            </Field>
          );
        })}
      </fieldset>
      <Alert text={error} />
      <button className={blue} disabled={busy || locked}>
        {busy ? "Saving…" : vat ? "Add VAT configuration" : "Save changes"}
      </button>
    </form>
  );
}
function Preview() {
  const { data, error } = useRead("/backup-retention/preview");
  return (
    <section className={box + " space-y-3"}>
      <h2 className="font-semibold">Current policy preview</h2>
      {error === missingSettings && ["scheduling", "retention"].includes(section) ? (
        <FirstSetup key={section + v} done={done} />
      ) : error ? (
        <Alert text={error} />
      ) : !data ? (
        "Loading…"
      ) : Array.isArray(data) ? (
        data.length ? (
          <Table
            rows={data}
            cols={[
              ["Package", (r) => r.backupFileName],
              ["Protected", (r) => (r.isProtected ? "Yes" : "No")],
              ["Decision", (r) => r.decision],
              ["Reason", (r) => r.reason],
            ]}
          />
        ) : (
          "No entries."
        )
      ) : (
        "Unexpected preview format."
      )}
    </section>
  );
}
function FirstSetup({ done }) {
  const { busy, run, error, locked } = useAction();
  return <section className={box + " space-y-4"}>
    <h2 className="font-semibold">Set up backups</h2>
    <p>Automatic backups and missed runs will be off. The initial time is 21:00. Review retention after saving.</p>
    <Alert text={error} />
    <button className={blue} disabled={busy || locked} onClick={() => {
      if (window.confirm(import.meta.env.DEV ? "Initialize settings on the connected test database? Confirm AutoGarage_RestoreTests in the API terminal first." : "Initialize backup settings for the connected database? Automatic backups will remain off."))
        run(async () => {
          await initializeSchedule(api);
          done("Setup submitted. Check Schedule and Retention.");
        });
    }}>{busy ? "Saving…" : "Initialize backup settings"}</button>
  </section>;
}

export default function Settings({ section }) {
  const [v, reload] = useState(0),
    [notice, tell] = useState("");
  const path = ["retention", "scheduling"].includes(section)
    ? "/backup-settings/" + section
    : root + (section === "vat" ? "vat/history" : section);
  const { data, error } = useRead(path + "#" + v);
  function done(msg) {
    tell(msg);
    reload((n) => n + 1);
  }
  const vat = section === "vat";
  return (
    <div className="space-y-4">
      <div className="flex items-center justify-between gap-4">
        <p className="text-sm text-muted">{descriptions[section]}</p>
        <button className={btn} onClick={() => done("")}>
          Reload
        </button>
      </div>
      {notice && (
        <p role="status" className="text-green-700">
          {notice}
        </p>
      )}
      {error === missingSettings && ["scheduling", "retention"].includes(section) ? (
        <FirstSetup key={section + v} done={done} />
      ) : error ? (
        <Alert text={error} />
      ) : data === undefined ? (
        "Loading…"
      ) : !data ? (
        <Alert text="No settings returned." />
      ) : section === "number-sequences" ? (
        Array.isArray(data) ? (
          data.map((r) => (
            <Editor
              key={r.numberSequenceId + v}
              record={r}
              section={section}
              path={path}
              done={done}
            />
          ))
        ) : (
          "Numbering unavailable."
        )
      ) : (
        <>
          {vat && Array.isArray(data) && (
            <section className={box}>
              <Table
                rows={data}
                cols={[
                  ["Effective from", (r) => r.effectiveFrom?.slice(0, 10)],
                  ["Rate", (r) => r.vatRate + "%"],
                  ["Enabled", (r) => (r.isEnabled ? "Yes" : "No")],
                  ["Status", (r) => r.status],
                ]}
              />
            </section>
          )}
          {section === "retention" && <Preview key={v} />}
          <Editor
            key={v}
            record={
              vat
                ? {
                    effectiveFrom: localTime().slice(0, 10),
                    isEnabled:
                      data.find?.((r) => r.isCurrent)?.isEnabled ?? false,
                    vatRate: data.find?.((r) => r.isCurrent)?.vatRate ?? "",
                  }
                : data
            }
            section={section}
            path={path}
            done={done}
          />
          {section === "company" && (
            <Logo key={"logo" + v} exists={data.hasLogo} done={done} />
          )}
        </>
      )}
    </div>
  );
}
