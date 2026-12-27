import { Link } from "react-router-dom";
import { blue, btn } from "../buying/Shared";
import Settings from "./Settings";
import Backups from "./Backups";
const sections = {
  company: "Company",
  invoice: "Invoice",
  vat: "VAT",
  system: "System",
  "number-sequences": "Numbering",
  backups: "Backups",
  scheduling: "Schedule",
  retention: "Retention",
};
export function adminPath({ name, path }) {
  const key = (name + " " + path).toLowerCase();
  if (
    !/^\/(settings?|backups?|restore|company-settings|system-settings|invoice-settings|vat-settings)(\/|-|$)/.test(
      path,
    )
  )
    return null;
  if (key.includes("retention")) return "retention";
  if (key.includes("schedul") || /backup[ -]settings/.test(key)) return "scheduling";
  if (/backup|restore/.test(key)) return "backups";
  if (/sequence|numbering/.test(key)) return "number-sequences";
  if (key.includes("invoice")) return "invoice";
  if (key.includes("vat")) return "vat";
  if (key.includes("system")) return "system";
  return "company";
}
export default function Admin({ section }) {
  return (
    <div className="min-w-0 space-y-5">
      <h1 className="text-2xl font-bold">
        {sections[section]}
        {section === "backups" ? " and recovery" : " settings"}
      </h1>
      <nav className="flex flex-wrap gap-2">
        {Object.entries(sections).map(([k, n]) => (
          <Link
            key={k}
            className={section === k ? blue : btn}
            to={k === "backups" ? "/backups" : "/settings/" + k}
          >
            {n}
          </Link>
        ))}
      </nav>
      {section === "backups" ? (
        <Backups />
      ) : (
        <Settings key={section} section={section} />
      )}
    </div>
  );
}
