// Admin-configured coordination-task-generation rules (COORD-RULES, requested on Discord #sep-code 09/12/2026):
// CoordinationPlan used to read a hard-coded Dictionary<Category, Rule[]>; a service category added later never
// generated tasks unless a developer edited that code. CoordinationTaskRules (migration CoordinationTaskRules) now
// holds those rules; this script checks the Admin CRUD, its validation, and that CoordinationPlan.EnsureTasksAsync
// (POST /projects/{code}/day-of/load) genuinely reads the table (editing it changes what gets generated, with no code change).
// Runs on a throwaway database with the development seed (admin@test.local, manager@test.local, password in TEST_PW).
// Uses the seeded event WPSM-DEMO-02 (Locked, has a Hall service line, so the seeded "Hall" rule already fired there).
const BASE = process.env.REACT_BASE || "http://localhost:5320";
const PW = process.env.TEST_PW;
const EVENT = "WPSM-DEMO-02";
let bad = 0;
const check = (name, ok, detail = "") => { if (!ok) bad++; console.log(`${ok ? "PASS" : "FAIL"} ${name} ${ok ? "" : detail}`); };
const note = (text) => console.log(`NOTE ${text}`);

async function api(token, p, method = "GET", body) {
  const r = await fetch(`${BASE}/api/wpsm/${p}`, {
    method,
    headers: { ...(token ? { Authorization: `Bearer ${token}` } : {}), ...(body ? { "Content-Type": "application/json" } : {}) },
    body: body ? JSON.stringify(body) : undefined,
  });
  const text = await r.text();
  let json = null;
  try { json = JSON.parse(text); } catch { /* empty body */ }
  return { status: r.status, body: json, text };
}
const token = async (email, password = PW) => (await api(null, "auth/token", "POST", { email, password })).body?.accessToken;
const baseRule = (over = {}) => ({
  category: "Hall", sortOrder: 50, taskName: "Việc test e2e cho sảnh", perItem: false, department: "Service",
  dayOffset: -1, atTime: "15:00", minutesBeforeSlot: null, proofRequired: false, ...over,
});

(async () => {
  const admin = await token("admin@test.local");
  const manager = await token("manager@test.local");
  check("setup: admin and manager sign in", !!admin && !!manager);

  // --- Read: the 13 rules the migration seeded (same as the old hard-coded CoordinationPlan.Rules) ---
  const list = await api(admin, "admin/coordination-task-rules");
  check("API: Admin lists the rules", list.status === 200 && Array.isArray(list.body) && list.body.length >= 13, `status=${list.status} count=${list.body?.length}`);
  const hallRule = list.body?.find((r) => r.category === "Hall");
  check("setup: the seeded Hall rule is present with its migrated fields",
    hallRule?.taskName === "Kiểm tra sảnh, điện nước và lối thoát hiểm" && hallRule?.department === "Service" && hallRule?.dayOffset === -1 && hallRule?.atTime === "16:00",
    JSON.stringify(hallRule));

  // --- Access control: only Admin reads or writes ---
  const managerList = await api(manager, "admin/coordination-task-rules");
  check("API: Manager cannot list the rules (403)", managerList.status === 403, `status=${managerList.status}`);
  const managerAdd = await api(manager, "admin/coordination-task-rules", "POST", baseRule());
  check("API: Manager cannot add a rule (403)", managerAdd.status === 403, `status=${managerAdd.status}`);
  const anon = await api(null, "admin/coordination-task-rules");
  check("API: no token is refused (401)", anon.status === 401, `status=${anon.status}`);

  // --- Validation ---
  const unknownCategory = await api(admin, "admin/coordination-task-rules", "POST", baseRule({ category: "NoSuchCategoryXYZ" }));
  check("API: an unknown category is refused (400)", unknownCategory.status === 400, unknownCategory.text.slice(0, 150));
  const perItemNoPlaceholder = await api(admin, "admin/coordination-task-rules", "POST", baseRule({ perItem: true, taskName: "Dựng và lắp đặt" }));
  check("API: PerItem without \"{0}\" in the name is refused (400)", perItemNoPlaceholder.status === 400, perItemNoPlaceholder.text.slice(0, 150));
  const notPerItemWithBraces = await api(admin, "admin/coordination-task-rules", "POST", baseRule({ taskName: "Việc {0} test" }));
  check("API: a non-PerItem name containing { or } is refused (400)", notPerItemWithBraces.status === 400, notPerItemWithBraces.text.slice(0, 150));
  const badDepartment = await api(admin, "admin/coordination-task-rules", "POST", baseRule({ department: "Front-Desk" }));
  check("API: an invalid department is refused (400)", badDepartment.status === 400, badDepartment.text.slice(0, 150));
  const bothTimings = await api(admin, "admin/coordination-task-rules", "POST", baseRule({ minutesBeforeSlot: 60 }));
  check("API: both timing modes set at once is refused (400)", bothTimings.status === 400, bothTimings.text.slice(0, 150));
  const noTimings = await api(admin, "admin/coordination-task-rules", "POST", baseRule({ dayOffset: null, atTime: null, minutesBeforeSlot: null }));
  check("API: neither timing mode set is refused (400)", noTimings.status === 400, noTimings.text.slice(0, 150));
  const dayOffsetTooFar = await api(admin, "admin/coordination-task-rules", "POST", baseRule({ dayOffset: -60 }));
  check("API: a DayOffset beyond 30 days is refused (400)", dayOffsetTooFar.status === 400, dayOffsetTooFar.text.slice(0, 150));

  // --- The point of COORD-RULES: generation genuinely reads this table, no code change needed ---
  const firstLoad = await api(manager, `projects/${EVENT}/day-of/load`, "POST");
  check("API: Manager loads the day-of board for the locked event", firstLoad.status === 200, firstLoad.text.slice(0, 150));
  const hallTaskBefore = firstLoad.body?.tasks?.find((t) => t.taskName === "Kiểm tra sảnh, điện nước và lối thoát hiểm");
  check("setup: the migrated Hall rule already generated its task (same text/department as before the migration)",
    !!hallTaskBefore && hallTaskBefore.department === "Service", JSON.stringify(hallTaskBefore));
  const newTaskNameBefore = firstLoad.body?.tasks?.some((t) => t.taskName === "Việc test e2e cho sảnh thứ hai");
  check("setup: the not-yet-added rule's task does not exist yet", !newTaskNameBefore);

  const added = await api(admin, "admin/coordination-task-rules", "POST", baseRule({ taskName: "Việc test e2e cho sảnh thứ hai", sortOrder: 90 }));
  check("API: Admin adds a second rule for Hall (no code change)", added.status === 200, added.text.slice(0, 200));
  const addedRule = Array.isArray(added.body) ? added.body.find((r) => r.taskName === "Việc test e2e cho sảnh thứ hai") : null;
  check("API: the new rule comes back in the list with an id", !!addedRule?.ruleId, JSON.stringify(addedRule));

  const secondLoad = await api(manager, `projects/${EVENT}/day-of/load`, "POST");
  check("API: reloading after the rule was added generates exactly the one new task", secondLoad.status === 200, secondLoad.text.slice(0, 150));
  const newTask = secondLoad.body?.tasks?.find((t) => t.taskName === "Việc test e2e cho sảnh thứ hai");
  check("API: the Admin-added rule's task now exists on the board (COORD-RULES fixed)", !!newTask, JSON.stringify(secondLoad.body?.tasks?.map((t) => t.taskName)));
  const stillOneHallCheck = secondLoad.body?.tasks?.filter((t) => t.taskName === "Kiểm tra sảnh, điện nước và lối thoát hiểm").length;
  check("API: the original Hall task was not duplicated by reloading", stillOneHallCheck === 1, String(stillOneHallCheck));

  // --- Update and delete ---
  if (addedRule?.ruleId) {
    const updated = await api(admin, `admin/coordination-task-rules/${addedRule.ruleId}`, "PUT",
      baseRule({ taskName: "Việc test e2e cho sảnh thứ hai (sửa)", sortOrder: 90 }));
    check("API: Admin updates the rule's name", updated.status === 200, updated.text.slice(0, 150));
    const notFoundUpdate = await api(admin, "admin/coordination-task-rules/999999", "PUT", baseRule());
    check("API: updating a non-existent rule is 404", notFoundUpdate.status === 404, `status=${notFoundUpdate.status}`);

    const deleted = await api(admin, `admin/coordination-task-rules/${addedRule.ruleId}`, "DELETE");
    check("API: Admin deletes the test rule (cleanup)", deleted.status === 204, `status=${deleted.status}`);
    const deleteAgain = await api(admin, `admin/coordination-task-rules/${addedRule.ruleId}`, "DELETE");
    check("API: deleting an already-deleted rule is 404", deleteAgain.status === 404, `status=${deleteAgain.status}`);
  } else {
    note("Bỏ qua phần sửa/xóa vì không lấy được ruleId của quy tắc vừa thêm.");
  }

  console.log(bad === 0 ? "\nALL PASS" : `\n${bad} FAILED`);
  process.exit(bad === 0 ? 0 : 1);
})();
