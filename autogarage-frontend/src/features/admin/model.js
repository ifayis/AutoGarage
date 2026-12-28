export const schema = {
  company: {
    companyName: {
      maxLength: 250,
      minLength: 1,
      type: "string",
      required: true,
    },
    arabicCompanyName: {
      maxLength: 250,
      type: "string",
      nullable: true,
      required: false,
    },
    phone1: { maxLength: 30, type: "string", nullable: true, required: false },
    phone2: { maxLength: 30, type: "string", nullable: true, required: false },
    email: {
      maxLength: 250,
      type: "string",
      format: "email",
      nullable: true,
      required: false,
    },
    crNumber: {
      maxLength: 50,
      type: "string",
      nullable: true,
      required: false,
    },
    vatin: { maxLength: 50, type: "string", nullable: true, required: false },
    poBox: { maxLength: 30, type: "string", nullable: true, required: false },
    postalCode: {
      maxLength: 20,
      type: "string",
      nullable: true,
      required: false,
    },
    addressLine1: {
      maxLength: 250,
      type: "string",
      nullable: true,
      required: false,
    },
    addressLine2: {
      maxLength: 250,
      type: "string",
      nullable: true,
      required: false,
    },
    city: { maxLength: 100, type: "string", nullable: true, required: false },
    bankName: {
      maxLength: 150,
      type: "string",
      nullable: true,
      required: false,
    },
    bankAccountNumber: {
      maxLength: 50,
      type: "string",
      nullable: true,
      required: false,
    },
    bankAccountHolderName: {
      maxLength: 250,
      type: "string",
      nullable: true,
      required: false,
    },
  },
  invoice: {
    invoiceTitle: {
      maxLength: 100,
      minLength: 1,
      type: "string",
      required: true,
    },
    paperSize: { maxLength: 10, minLength: 1, type: "string", required: true },
    showCompanyLogo: { type: "boolean", required: false },
    showVAT: { type: "boolean", required: false },
    showCustomerDetails: { type: "boolean", required: false },
    showPaymentDetails: { type: "boolean", required: false },
    showStoreLocation: { type: "boolean", required: false },
    showCRNumber: { type: "boolean", required: false },
    showVATIN: { type: "boolean", required: false },
    showProductCode: { type: "boolean", required: false },
    showBarcode: { type: "boolean", required: false },
    showCashierName: { type: "boolean", required: false },
    showBankDetails: { type: "boolean", required: false },
    showAmountInWords: { type: "boolean", required: false },
    showCustomerBalance: { type: "boolean", required: false },
    printCopies: {
      maximum: 5,
      minimum: 1,
      type: "integer",
      format: "int32",
      required: false,
    },
    autoOpenPrintDialog: { type: "boolean", required: false },
    termsAndConditions: {
      maxLength: 2000,
      type: "string",
      nullable: true,
      required: false,
    },
    footerText: {
      maxLength: 500,
      type: "string",
      nullable: true,
      required: false,
    },
  },
  system: {
    dateFormat: { maxLength: 20, minLength: 1, type: "string", required: true },
    timeFormat: { maxLength: 20, minLength: 1, type: "string", required: true },
    defaultPageSize: {
      maximum: 100,
      minimum: 10,
      type: "integer",
      format: "int32",
      required: true,
    },
    defaultPaymentMethod: {
      maxLength: 50,
      minLength: 1,
      type: "string",
      required: true,
    },
    enableLowStockAlerts: { type: "boolean", required: true },
    enableOutOfStockAlerts: { type: "boolean", required: true },
  },
  "number-sequences": {
    prefix: { maxLength: 20, minLength: 1, type: "string", required: true },
    numberLength: {
      maximum: 18,
      minimum: 1,
      type: "integer",
      format: "int32",
      required: false,
    },
  },
  scheduling: {
    isAutomaticBackupEnabled: {
      type: "boolean",
      nullable: true,
      required: false,
    },
    scheduledTime: {
      type: "string",
      format: "time",
      nullable: true,
      required: false,
    },
    runMissedBackupOnStartup: {
      type: "boolean",
      nullable: true,
      required: false,
    },
  },
  retention: {
    dailyRetentionDays: {
      maximum: 2147483647,
      minimum: 1,
      type: "integer",
      format: "int32",
      required: false,
    },
    monthlyRetentionMonths: {
      maximum: 2147483647,
      minimum: 1,
      type: "integer",
      format: "int32",
      required: false,
    },
  },
  vat: {
    vatRate: {
      maximum: 100,
      minimum: 0,
      type: "number",
      format: "double",
      required: true,
    },
    isEnabled: { type: "boolean", required: true },
    effectiveFrom: { type: "string", format: "date", required: true },
  },
};
export const testTarget = "AutoGarage_RestoreTests";
export const statuses = [
  "Unknown",
  "Pending",
  "In progress",
  "Completed",
  "Failed",
  "Cancelled",
  "Interrupted",
];
export const types = [
  "Unknown",
  "Manual",
  "Automatic",
  "Pre-restore",
  "Pre-update",
  "Imported",
];
export const choices = {
  dateFormat: ["dd/MM/yyyy", "MM/dd/yyyy", "yyyy-MM-dd"],
  timeFormat: ["12-hour", "24-hour"],
  defaultPageSize: [10, 20, 25, 50, 100],
  defaultPaymentMethod: ["Cash", "Card", "Bank Transfer", "Other"],
  paperSize: ["A4", "A5", "80mm", "58mm"],
};
export function settingBody(section, values, original) {
  const body = {};
  for (const [key, spec] of Object.entries(schema[section])) {
    const raw = values[key];
    if (spec.type === "boolean") {
      if (typeof raw !== "boolean") throw Error("Missing option " + key);
      body[key] = raw;
      continue;
    }
    const val = String(raw ?? "").trim();
    if (!val) {
      if (!spec.nullable || spec.required)
        throw Error("Missing value for " + key);
      body[key] = null;
      continue;
    }
    if (section === "number-sequences" && key === "prefix") {
      const prefix = (val.endsWith("-") ? val : val + "-").toUpperCase();
      if (prefix.length > 20 || !/^[A-Z][A-Z0-9-]*-$/.test(prefix))
        throw Error("Start with a letter. Use letters, digits and hyphens only, up to 20 characters including the final hyphen.");
      if (/^(INV|PUR)-[0-9]{6}-$/.test(prefix) &&
          (!/^[A-Z]{3}-[0-9]{4}(0[1-9]|1[0-2])-$/.test(prefix) ||
          (original?.sequenceName === "Purchase" && !prefix.startsWith("PUR-")) ||
          (original?.sequenceName === "SalesInvoice" && !prefix.startsWith("INV-"))))
        throw Error("Select a valid numbering month for this document type.");
      body.prefix = prefix;
      continue;
    }
    if (val.length > (spec.maxLength ?? Infinity))
      throw Error("Too long: " + key);
    if (choices[key] && !choices[key].map(String).includes(val))
      throw Error("Unsupported setting: " + key);
    if (spec.type === "integer" || spec.type === "number") {
      if (
        !(spec.type === "integer" ? /^\d+$/ : /^\d+(\.\d{1,2})?$/).test(val) ||
        Number(val) < spec.minimum ||
        Number(val) > spec.maximum ||
        (key === "vatRate" && Number(val) > 100)
      )
        throw Error("Invalid value for " + key);
      body[key] = Number(val);
    } else if (key === "scheduledTime") {
      if (!/^([01]\d|2[0-3]):[0-5]\d(:[0-5]\d)?$/.test(val))
        throw Error("Check the scheduled time.");
      body[key] = val.length === 5 ? val + ":00" : val;
    } else body[key] = original?.[key] === raw ? raw : val;
  }
  return body;
}
export function eligible(b) {
  return (
    b?.status === 3 &&
    b.backupType === 1 &&
    b.isProtected === true &&
    b.isEncrypted === true &&
    b.isSuccessful === true &&
    b.isVerified === true &&
    b.includesDatabase === true &&
    b.includesApplicationFiles === false &&
    b.fileSizeBytes > 0 &&
    /^[a-f0-9]{64}$/i.test(b.sha256Checksum) &&
    /^[a-f0-9-]{36}$/i.test(b.backupHistoryId)
  );
}
export function checkAuth(data, id) {
  return (
    data?.targetDatabase === testTarget &&
    data.backupHistoryId === id &&
    typeof data.authorizationId === "string" &&
    data.authorizationId.length > 0 &&
    Date.parse(data.expiresAtUtc) > Date.now()
  );
}

export function previewNumber(record, values) {
  const saved = record.nextNumberPreview;
  if (!record.prefix || !saved?.startsWith(record.prefix)) return null;
  const digits = saved.slice(record.prefix.length);
  if (!/^\d+$/.test(digits)) return null;
  try {
    const { prefix, numberLength } = settingBody("number-sequences", values, record);
    if (prefix !== record.prefix && /^(INV|PUR)-[0-9]{4}(0[1-9]|1[0-2])-$/.test(prefix)) return null;
    return prefix + digits.replace(/^0+(?=\d)/, "").padStart(numberLength, "0");
  } catch { return null; }
}

export const missingSettings = "Backup settings have not been initialized.";
export async function initializeSchedule(client) {
  const path = "/backup-settings/scheduling";
  for (const url of [path, "/backup-settings/retention"]) {
    try { await client.get(url); }
    catch (e) {
      if (e.response?.status === 404 && e.response.data?.message === missingSettings) continue;
      throw e;
    }
    throw Error("Settings already exist. Reload to review them.");
  }
  await client.put(path, {
    isAutomaticBackupEnabled: false,
    scheduledTime: "21:00:00",
    runMissedBackupOnStartup: false,
  });
}
