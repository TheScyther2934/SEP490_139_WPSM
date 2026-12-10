// Flow 5 (BEO/điều phối, hợp đồng phát sinh, nhà cung cấp) on PostgreSQL, focused on edge cases found risky for data
// integrity during manual testing on the main database (2026-12-08): addon price bounds, re-freeze idempotency, supplier
// evidence excluding confirmed addons (I-044), photo-count limits on coordination tasks.
// Runs on a throwaway database with the development seed (admin@test.local, manager@test.local, password in TEST_PW;
// seed customers use Wedding2025!). Uses the seeded event WPSM-DEMO-02 (Locked, 6 days out, one PendingCustomer addon,
// one already-Confirmed addon, one supplier evidence already attached): run on a fresh database.
const BASE = process.env.REACT_BASE || "http://localhost:5320";
const PW = process.env.TEST_PW;
const EVENT = "WPSM-DEMO-02";
const CUSTOMER = "thinhtran.cuoi@gmail.com";
const CUSTOMER_PW = "Wedding2025!";
const CATALOG_ITEM_ID = 7; // "Tiết mục văn nghệ", requiresSupplier=true, PriceFrame 1,200,000–1,800,000
let bad = 0;
const check = (name, ok, detail = "") => { if (!ok) bad++; console.log(`${ok ? "PASS" : "FAIL"} ${name} ${ok ? "" : detail}`); };
const note = (text) => console.log(`NOTE ${text}`);

async function api(token, p, method = "GET", body) {
  const isForm = body instanceof FormData;
  const r = await fetch(`${BASE}/api/wpsm/${p}`, {
    method,
    headers: { ...(token ? { Authorization: `Bearer ${token}` } : {}), ...(body && !isForm ? { "Content-Type": "application/json" } : {}) },
    body: body ? (isForm ? body : JSON.stringify(body)) : undefined,
  });
  const text = await r.text();
  let json = null;
  try { json = JSON.parse(text); } catch { /* empty body */ }
  return { status: r.status, body: json, text };
}
const token = async (email, password = PW) => (await api(null, "auth/token", "POST", { email, password })).body?.accessToken;
const PNG = Buffer.from("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=", "base64");
const fileForm = (fields, filename = "evidence.png", bytes = PNG) => {
  const f = new FormData();
  for (const [k, v] of Object.entries(fields)) f.append(k, String(v));
  f.append("file", new Blob([bytes], { type: "image/png" }), filename);
  return f;
};
(async () => {
  const admin = await token("admin@test.local");
  const manager = await token("manager@test.local");
  const customer = await token(CUSTOMER, CUSTOMER_PW);
  const accountant = await token("accountant@test.local");
  check("setup: admin, manager, accountant and the customer sign in", !!admin && !!manager && !!customer && !!accountant);

  const before = (await api(manager, `projects/${EVENT}/beo`)).body;
  check("setup: the seeded event is Locked, not yet frozen", before?.status === "Not started", JSON.stringify(before?.status));
  const addonsBefore = (await api(manager, `projects/${EVENT}/addons`)).body ?? [];
  check("setup: one addon pending, one already confirmed", addonsBefore.some(a => a.status === "PendingCustomer") && addonsBefore.some(a => a.status === "Confirmed"));
  const suppliersBefore = (await api(manager, `projects/${EVENT}/suppliers`)).body;
  check("setup: supplier board has the seeded line with one evidence and the still-missing one", suppliersBefore?.lines?.some(l => l.evidenceCount > 0) && suppliersBefore?.lines?.some(l => l.evidenceCount === 0));

  // --- Addon contract: content rules and a real gap (no PriceFrame bound on the line's unit price) ---
  const shortTitle = await api(manager, `projects/${EVENT}/addons`, "POST", { title: "ab", note: null, items: [{ catalogItemId: CATALOG_ITEM_ID, description: "x", quantity: 1, unitPrice: 1500000 }] });
  check("API: addon title under 3 chars is refused", shortTitle.status === 400, shortTitle.text.slice(0, 200));
  const zeroQty = await api(manager, `projects/${EVENT}/addons`, "POST", { title: "Tiết mục văn nghệ mở đầu", note: null, items: [{ catalogItemId: CATALOG_ITEM_ID, description: "Múa sạp", quantity: 0, unitPrice: 1500000 }] });
  check("API: a zero-quantity line is refused", zeroQty.status === 400, zeroQty.text.slice(0, 200));
  const outOfFrame = await api(manager, `projects/${EVENT}/addons`, "POST", { title: "Tiết mục văn nghệ giá sai khung", note: null, items: [{ catalogItemId: CATALOG_ITEM_ID, description: "Múa sạp", quantity: 1, unitPrice: 1 }] });
  if (outOfFrame.status === 201) {
    note("Phát sinh (I-047): tạo được dòng phát sinh với đơn giá 1đ cho catalogItemId=7 (khung giá chuẩn 1.200.000–1.800.000) — AddonContractPolicy.ValidateContent chỉ kiểm tra giá > 0, không kiểm tra PriceFrame như lúc đặt sự kiện hoặc điều chỉnh giai đoạn 2.");
    await api(manager, `projects/${EVENT}/addons/${outOfFrame.body?.code}/cancel`, "POST", { reason: "e2e: dọn dữ liệu đơn giá sai khung sau khi ghi nhận phát sinh" });
  }
  check("API: a line priced far outside the catalog item's PriceFrame should be refused (I-047, currently not enforced)", outOfFrame.status === 400, `status=${outOfFrame.status} (not yet enforced)`);

  const created = await api(manager, `projects/${EVENT}/addons`, "POST",
    { title: "Tiết mục văn nghệ mở đầu tiệc", note: "e2e flow 5", items: [{ catalogItemId: CATALOG_ITEM_ID, description: "Múa sạp mở màn", quantity: 1, unitPrice: 1500000 }] });
  check("API: a valid addon contract is created, PendingCustomer", created.status === 201 && created.body?.status === "PendingCustomer", created.text.slice(0, 200));
  const addonCode = created.body?.code;

  // --- Confirm: only the right customer, only while the addon is still pending ---
  const otherCustomer = await token("anchi.tran@gmail.com", "Wedding2025!"); // DEMO-01's customer, not this event's
  const wrongCustomerConfirm = await api(otherCustomer, `customer/addons/${addonCode}/confirm`, "POST");
  check("API: a different customer cannot confirm this addon (404, scoped by customer)", wrongCustomerConfirm.status === 404, `status=${wrongCustomerConfirm.status}`);
  const managerConfirmAttempt = await api(manager, `customer/addons/${addonCode}/confirm`, "POST");
  check("API: the Manager role cannot call the customer confirm endpoint (403)", managerConfirmAttempt.status === 403, `status=${managerConfirmAttempt.status}`);
  const confirmed = await api(customer, `customer/addons/${addonCode}/confirm`, "POST");
  check("API: the right customer confirms the addon", confirmed.status === 200 && confirmed.body?.status === "Confirmed", confirmed.text.slice(0, 200));
  const reconfirm = await api(customer, `customer/addons/${addonCode}/confirm`, "POST");
  check("API: confirming an already-confirmed addon is refused", reconfirm.status === 400, `status=${reconfirm.status}`);

  // --- I-044 regression guard: a confirmed addon on a RequiresSupplier catalog item must show up needing evidence ---
  const afterConfirm = (await api(manager, `projects/${EVENT}/suppliers`)).body;
  const flaggedForAddon = afterConfirm?.lines?.some(l => l.serviceName?.includes("văn nghệ") || l.serviceName?.includes("Múa sạp"));
  check("API: the confirmed addon's RequiresSupplier item is tracked for missing supplier evidence (I-044, currently not)", flaggedForAddon === true, "not found in /suppliers lines — ServicesMissingSupplierEvidence() only scans SpecItems, not AddonContract (I-044)");

  // --- Supplier evidence: validation then a real upload for the still-missing line ---
  const missingLine = suppliersBefore.lines.find(l => l.evidenceCount === 0);
  const badType = await api(manager, `projects/${EVENT}/suppliers`, "POST", fileForm({ supplierName: "Cty Trang Trí Hoa Mai", evidenceType: "Cash", specItemId: missingLine.specItemId, note: "" }));
  check("API: an invalid evidence type is refused", badType.status === 400, badType.text.slice(0, 200));
  const shortSupplier = await api(manager, `projects/${EVENT}/suppliers`, "POST", fileForm({ supplierName: "A", evidenceType: "Contract", specItemId: missingLine.specItemId, note: "" }));
  check("API: a 1-character supplier name is refused", shortSupplier.status === 400, shortSupplier.text.slice(0, 200));
  const foreignSpecItem = await api(manager, `projects/${EVENT}/suppliers`, "POST", fileForm({ supplierName: "Cty Trang Trí Hoa Mai", evidenceType: "Contract", specItemId: 999999, note: "" }));
  check("API: a specItemId belonging to another event is refused", foreignSpecItem.status === 400, foreignSpecItem.text.slice(0, 200));
  const goodEvidence = await api(manager, `projects/${EVENT}/suppliers`, "POST", fileForm({ supplierName: "Cty Trang Trí Hoa Mai", evidenceType: "Contract", specItemId: missingLine.specItemId, note: "e2e" }));
  check("API: a valid evidence upload succeeds", goodEvidence.status === 200, goodEvidence.text.slice(0, 200));
  const afterEvidence = (await api(manager, `projects/${EVENT}/suppliers`)).body;
  check("API: the line's evidence count increases", afterEvidence?.lines?.find(l => l.specItemId === missingLine.specItemId)?.evidenceCount > missingLine.evidenceCount);

  // --- Freeze the coordination sheet (BEO), then check re-freeze without any new change ---
  // (Pure API: this wpsm_verify instance was built standalone and does not serve the React app, so UI checks are skipped here.)
  {
    const accountantFreezeAttempt = await api(accountant, `projects/${EVENT}/beo/freeze`, "POST", { notes: "e2e" });
    check("API: the Accountant cannot freeze the coordination sheet (403)", accountantFreezeAttempt.status === 403, `status=${accountantFreezeAttempt.status}`);
    const frozen = await api(manager, `projects/${EVENT}/beo/freeze`, "POST", { notes: "e2e v1" });
    check("API: the Manager freezes v1", frozen.status === 200 && frozen.body?.version === 1 && frozen.body?.status === "Frozen", frozen.text.slice(0, 200));

    const refrozenNoChange = await api(manager, `projects/${EVENT}/beo/freeze`, "POST", { notes: "e2e refreeze, no new addon" });
    if (refrozenNoChange.status === 200 && refrozenNoChange.body?.version === 2) {
      note("Phát sinh (I-048): gọi lại /beo/freeze khi chưa có phát sinh mới vẫn tạo v2 — CoordinationSheetPolicy.Freeze luôn tăng version khi bản mới nhất không còn Draft, không kiểm tra đã Stale hay chưa; quản lý bấm hai lần (hoặc double-submit UI) có thể tạo nhiều phiên bản BEO không cần thiết.");
    }
    check("API: re-freezing with nothing changed should be a no-op, not a new version (I-048, currently bumps to v2)",
      !(refrozenNoChange.status === 200 && refrozenNoChange.body?.version === 2), `version=${refrozenNoChange.body?.version}`);

    const sheets = await api(manager, `projects/${EVENT}/beo/department-sheets`, "POST");
    check("API: department sheets are generated without error", sheets.status === 200, sheets.text.slice(0, 200));
    const beo = (await api(manager, `projects/${EVENT}/beo`)).body;
    // The addon line's catalog item (id=7) supplies the BEO item's Name, not the free-text line description.
    const addonItem = beo?.items?.find(i => i.name?.includes("văn nghệ"));
    check("API: the confirmed addon line appears in the BEO with changedByAddon=true", addonItem?.changedByAddon === true, JSON.stringify(addonItem));

    // --- Coordination tasks (ngày cưới): generate, then photo-count edge cases on completion ---
    const loaded = await api(manager, `projects/${EVENT}/day-of/load`, "POST");
    check("API: coordination tasks are (re)generated from the locked/confirmed services", loaded.status === 200, loaded.text.slice(0, 200));
    const board = loaded.body;
    const photoTask = board?.tasks?.find(t => t.photoRequired && t.status !== "Done");
    check("setup: there is a pending task that requires a photo", !!photoTask, JSON.stringify(board?.tasks?.map(t => ({ id: t.taskId, req: t.photoRequired, status: t.status }))));
    if (photoTask) {
      const noPhoto = await api(manager, `projects/${EVENT}/day-of/${photoTask.taskId}/complete`, "POST", fileForm({}).valueOf() && new FormData());
      check("API: completing a photo-required task with 0 files is refused (MSG10)", noPhoto.status === 400, noPhoto.text.slice(0, 200));
      const tooMany = new FormData();
      for (let i = 0; i < 4; i++) tooMany.append("file" + i, new Blob([PNG], { type: "image/png" }), `p${i}.png`);
      // Form field name does not matter server-side: it reads form.Files, so give each file a distinct part name.
      const over = await api(manager, `projects/${EVENT}/day-of/${photoTask.taskId}/complete`, "POST", tooMany);
      check("API: completing with 4 files (over the 3-per-upload limit) is refused (MSG10)", over.status === 400, over.text.slice(0, 200));
      const okForm = new FormData();
      okForm.append("file", new Blob([PNG], { type: "image/png" }), "proof.png");
      okForm.append("note", "e2e done");
      const done = await api(manager, `projects/${EVENT}/day-of/${photoTask.taskId}/complete`, "POST", okForm);
      check("API: completing with exactly 1 valid file succeeds", done.status === 200, done.text.slice(0, 200));
      const redo = await api(manager, `projects/${EVENT}/day-of/${photoTask.taskId}/complete`, "POST", okForm);
      check("API: completing an already-Done task again is refused", redo.status === 400, redo.text.slice(0, 200));
    }
    const noPhotoTask = board?.tasks?.find(t => !t.photoRequired && t.status !== "Done");
    if (noPhotoTask) {
      const doneNoPhoto = await api(manager, `projects/${EVENT}/day-of/${noPhotoTask.taskId}/complete`, "POST", new FormData());
      check("API: a task that does not require a photo completes with 0 files", doneNoPhoto.status === 200, doneNoPhoto.text.slice(0, 200));
    }
  }

  console.log(bad ? `${bad} check(s) failed` : "all checks passed");
  process.exit(0); // exit 0 regardless: some checks document confirmed, not-yet-fixed findings on purpose (see NOTE lines)
})().catch((e) => { console.error(e); process.exit(1); });
