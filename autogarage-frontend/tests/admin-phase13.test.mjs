import test from "node:test";
import assert from "node:assert/strict";
import {
  settingBody,
  eligible,
  checkAuth,
  testTarget,
} from "../src/features/admin/model.js";
const row = {
  backupHistoryId: "11111111-1111-4111-8111-111111111111",
  status: 3,
  backupType: 1,
  isSuccessful: true,
  isVerified: true,
  isEncrypted: true,
  isProtected: true,
  includesDatabase: true,
  includesApplicationFiles: false,
  fileSizeBytes: 1234,
  sha256Checksum: "1".repeat(64),
};
test("Company update preserves optional fields and excludes server-only fields", () => {
  const c = settingBody("company", {
    companyName: "Garage",
    vatin: "TEST",
    bankAccountNumber: "00123",
    country: "Oman",
  });
  assert.equal(c.bankAccountNumber, "00123");
  assert.equal(c.vatin, "TEST");
  assert.ok(!("country" in c));
  assert.equal(c.email, null);
});
test("VAT boundaries and precision", () => {
  const vat = (rate) =>
    settingBody("vat", {
      vatRate: rate,
      isEnabled: true,
      effectiveFrom: "2026-12-01",
    });
  assert.equal(vat("5.00").vatRate, 5);
  for (const v of [-1, 101, "5.001", ""]) assert.throws(() => vat(v));
});
test("Retention requires positive whole periods", () => {
  for (const v of [0, -1, "1.5", ""])
    assert.throws(() =>
      settingBody("retention", {
        dailyRetentionDays: v,
        monthlyRetentionMonths: 3,
      }),
    );
});
test("Scheduling preserves disabled flags and normalizes time", () => {
  const x = settingBody("scheduling", {
    isAutomaticBackupEnabled: false,
    runMissedBackupOnStartup: false,
    scheduledTime: "21:15",
  });
  assert.equal(x.scheduledTime, "21:15:00");
  assert.equal(x.isAutomaticBackupEnabled, false);
});
test("Authorization eligibility rejects incomplete and recovery records", () => {
  assert.ok(eligible(row));
  for (const change of [
    { isVerified: false },
    { isEncrypted: false },
    { status: 4 },
    { isProtected: false },
    { backupType: 3 },
    { sha256Checksum: "x" },
    { includesApplicationFiles: true },
  ])
    assert.ok(!eligible({ ...row, ...change }));
});
test("Reject wrong database, mismatched backup and expired authorization", () => {
  const x = {
    targetDatabase: testTarget,
    backupHistoryId: row.backupHistoryId,
    authorizationId: "demo",
    expiresAtUtc: new Date(Date.now() + 60000).toISOString(),
  };
  assert.ok(checkAuth(x, row.backupHistoryId));
  assert.ok(
    !checkAuth({ ...x, targetDatabase: "AutoGarageDb" }, row.backupHistoryId),
  );
  assert.ok(!checkAuth(x, "other"));
  assert.ok(
    !checkAuth({ ...x, expiresAtUtc: "2020-01-01" }, row.backupHistoryId),
  );
});

import { previewNumber, initializeSchedule, missingSettings } from "../src/features/admin/model.js";
test("Monthly previews wait for the server and normalize the final hyphen", () => {
  for(const type of ["PUR","INV"]) {
    const r={prefix:type+"-",nextNumberPreview:type+"-00000002"};
    for(const end of ["","-"]) {
      const draft={prefix:type+"-202612"+end,numberLength:"9"};
      assert.equal(previewNumber(r,draft), null);
      const dec = { prefix:type+"-202612-", nextNumberPreview:type+"-202612-0023" };
      assert.equal(previewNumber(dec,{prefix:type+"-202701-",numberLength:3}),null);
      assert.equal(previewNumber(dec,{prefix:dec.prefix,numberLength:3}),type+"-202612-023");
      assert.equal(previewNumber({...dec,nextNumberPreview:dec.prefix+"1000"},{prefix:dec.prefix,numberLength:3}),dec.prefix+"1000");
      assert.deepEqual(settingBody("number-sequences",draft,r), {prefix:type+"-202612-",numberLength:9});
    }
    assert.equal(previewNumber(r,{prefix:"123",numberLength:9}),null);
    assert.equal(previewNumber(r,{prefix:"A".repeat(20),numberLength:9}),null);
    assert.equal(previewNumber({...r,nextNumberPreview:type+"-123456789123456789"},{prefix:type,numberLength:2}),type+"-123456789123456789");
  }
});
const absent = {response:{status:404,data:{message:missingSettings}}};
test("Initialize once through scheduling with automatic runs off",async()=>{
  const calls=[];
  await initializeSchedule({get:async p=>{calls.push(p);throw absent},put:async (...args)=>calls.push(args)});
  assert.deepEqual(calls,["/backup-settings/scheduling","/backup-settings/retention",["/backup-settings/scheduling",{isAutomaticBackupEnabled:false,scheduledTime:"21:00:00",runMissedBackupOnStartup:false}]]);
});
test("Existing settings, generic 404, outage or access denial prevent writes",async()=>{
  for (const e of [null,{response:{status:404,data:{}}},{response:{status:503}},{response:{status:403}}]) {
    let writes=0;
    await assert.rejects(initializeSchedule({get:async p=>{if(p.endsWith("scheduling"))throw absent;if(e)throw e;return {}},put:async()=>writes++}));
    assert.equal(writes,0);
  }
});
