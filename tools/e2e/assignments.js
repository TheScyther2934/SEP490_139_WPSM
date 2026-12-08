// Manager assignment (payment flow step 5): the Manager given an event must accept it within 24 hours before changing anything; a refusal
// goes back to the Accountant who chooses someone else (the Admin only reads); after acceptance only the Manager in charge hands it over,
// and the receiver must accept. Co-operators only read.
// Runs on a throwaway PostgreSQL database with the development seed (accountant@test.local, manager@test.local, admin@test.local, password in
// TEST_PW), the React build and Chrome. The 24-hour expiry runs in the job (unit tested; Hangfire is off here).
const puppeteer = require("puppeteer-core");
const { bookEvent, call } = require("./lib/book");
const BASE = process.env.REACT_BASE || "http://localhost:5300";
const PW = process.env.TEST_PW;
let bad = 0;
const check = (name, ok, detail = "") => { if (!ok) bad++; console.log(`${ok ? "PASS" : "FAIL"} ${name} ${ok ? "" : detail}`); };
const stamp = Date.now().toString().slice(-6);
const isoIn = (days) => { const d = new Date(); d.setDate(d.getDate() + days); return d.toISOString().slice(0, 10); };
const token = async (email, password = PW) => {
  const r = await fetch(`${BASE}/api/wpsm/auth/token`, { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ email, password }) });
  return (await r.json().catch(() => null))?.accessToken;
};

async function signIn(browser, email, errors) {
  const ctx = await browser.createBrowserContext();
  const page = await ctx.newPage();
  await page.setViewport({ width: 1500, height: 1000 });
  page.on("pageerror", (e) => errors.push(e.message));
  await page.goto(`${BASE}/login`, { waitUntil: "networkidle2" });
  await page.type("#email", email);
  await page.type("#password", PW);
  await (await page.waitForSelector('::-p-xpath(//button[normalize-space(.)="Đăng nhập"])', { visible: true })).click();
  await page.waitForFunction(() => location.pathname !== "/login", { timeout: 10000 }).catch(() => {});
  return { ctx, page };
}
const click = async (page, selector) => (await page.waitForSelector(selector, { visible: true, timeout: 10000 })).click();
const text = (page, selector) => page.$eval(selector, (e) => e.textContent).catch(() => "");

// HandoverDialog: choose the Manager by name, write the reason, confirm.
async function chooseManager(page, name, reason) {
  await click(page, "#handoverManager");
  await click(page, `::-p-xpath(//li[@role="option"][contains(normalize-space(.), "${name}")])`);
  await page.waitForFunction(() => !document.querySelector('li[role="option"]'), { timeout: 5000 }).catch(() => {});
  if (reason) await page.type("#handoverReason", reason);
  await click(page, "#handoverConfirm");
  await page.waitForFunction(() => !document.querySelector("#handoverConfirm"), { timeout: 10000 }).catch(() => {});
}

(async () => {
  const acct = await token("accountant@test.local");
  const admin = await token("admin@test.local");
  const manager = await token("manager@test.local");
  check("setup: accountant, admin and manager sign in", !!acct && !!admin && !!manager);

  // A second Manager, created by the Admin.
  const secondEmail = `mgr${stamp}@example.com`;
  const secondName = `Quản Lý Hai ${stamp}`;
  const created = await call(BASE, admin, "admin/accounts", "POST", { fullName: secondName, email: secondEmail, phone: "0912000111", role: "Manager" });
  const temp = created.body?.temporaryPassword;
  const firstToken = await token(secondEmail, temp);
  await call(BASE, firstToken, "auth/change-password", "POST", { currentPassword: temp, newPassword: PW, confirmPassword: PW });
  const second = await token(secondEmail);
  check("setup: a second Manager signs in", created.status === 201 && !!second, created.text?.slice(0, 200));

  // An event given to manager@test.local, not accepted yet.
  const day = isoIn(50 + (Number(stamp) % 40));
  const halls = (await call(BASE, acct, `halls?date=${day}`)).body ?? [];
  const hall = halls.filter((h) => h.slots.some((s) => s.available)).sort((a, b) => a.maxTables - b.maxTables)[0];
  const combo = ((await call(BASE, acct, "packages")).body ?? []).find((c) => c.packageId === hall.suggestedPackageId);
  const booked = await bookEvent(BASE, acct, {
    coupleName: `Khách Phân Công ${stamp}`, customerEmail: `assign${stamp}@example.com`, customerPhone: "0912345678", hall: hall.name,
    slot: hall.slots.find((s) => s.available).slotName, eventDate: day, baseValue: 0, depositAmount: 0, packageId: combo.packageId, tableCount: hall.minTables,
    items: combo.items.map((i) => ({ catalogItemId: i.catalogItemId, description: i.name, quantity: i.perTable ? i.quantity * hall.minTables : i.quantity, unitPrice: i.unitPrice })),
  }, { accept: false });
  const code = booked.projectCode;
  check("setup: the event is booked and waits for its Manager", !!code, booked.text?.slice(0, 200));

  const view = (await call(BASE, manager, `projects/${code}/assignment`)).body;
  check("API: the Manager is asked to accept within 24 hours", view?.canAnswer === true && view?.accepted === false && !!view?.pending?.dueAt, JSON.stringify(view));
  const mine = (await call(BASE, manager, "manager/assignments")).body ?? [];
  check("API: the request is in the Manager's list", mine.some((a) => a.projectCode === code));
  const blocked = await call(BASE, manager, `projects/${code}/specification`, "PUT", { summary: "", guestCount: 0, items: [], note: "Sửa trước khi nhận" });
  check("API: nothing can be changed before accepting (403 with a message)", blocked.status === 403 && /nhận/.test(blocked.body?.message ?? ""), `${blocked.status} ${blocked.text?.slice(0, 200)}`);
  check("API: the event can still be read", (await call(BASE, manager, `projects/${code}`)).status === 200);
  const waiting = (await call(BASE, acct, "admin/assignments")).body ?? [];
  check("API: the Accountant sees the event waiting", waiting.some((r) => r.projectCode === code && r.state === "Waiting"), JSON.stringify(waiting.slice(0, 2)));

  const errors = [];
  const browser = await puppeteer.launch({ executablePath: "C:/Program Files/Google/Chrome/Application/chrome.exe", headless: true });
  try {
    // The Manager refuses on the event page.
    const m = await signIn(browser, "manager@test.local", errors);
    await m.page.goto(`${BASE}/manager/dashboard`, { waitUntil: "networkidle2" });
    await m.page.waitForSelector(`[data-assignment="${code}"]`, { timeout: 10000 }).catch(() => {});
    check("UI: the Manager dashboard lists the request", !!(await m.page.$(`[data-assignment="${code}"]`)));
    await m.page.goto(`${BASE}/manager/projects/${code}`, { waitUntil: "networkidle2" });
    await m.page.waitForSelector("#assignmentRequest", { timeout: 10000 }).catch(() => {});
    check("UI: the event page asks to accept or refuse", /Kế toán đã giao/.test(await text(m.page, "#assignmentRequest")));
    await click(m.page, "#refuseAssignment");
    await (await m.page.waitForSelector('[data-field="dialogText"]', { visible: true })).type("Trùng lịch một tiệc khác");
    await click(m.page, '[data-action="confirm"]');
    await m.page.waitForSelector("#assignmentWaiting", { timeout: 10000 }).catch(() => {});
    check("UI: after refusing, the event waits for the Accountant", /kế toán đang chọn/.test(await text(m.page, "#assignmentWaiting")));
    await m.ctx.close();

    const refused = (await call(BASE, acct, "admin/assignments")).body ?? [];
    const row = refused.find((r) => r.projectCode === code);
    check("API: the Accountant sees the refusal and its reason", row?.state === "Refused" && /Trùng lịch/.test(row?.lastNote ?? ""), JSON.stringify(row));
    const managers = (await call(BASE, acct, `projects/${code}/assignment/managers`)).body ?? [];
    const secondId = managers.find((x) => x.email === secondEmail)?.id;
    check("API: the Admin only reads (reassign 403)", (await call(BASE, admin, `projects/${code}/assignment/reassign`, "POST", { managerId: secondId })).status === 403);

    // The Accountant gives it to the second Manager.
    const a = await signIn(browser, "accountant@test.local", errors);
    await a.page.goto(`${BASE}/accountant/assignments`, { waitUntil: "networkidle2" });
    await a.page.waitForSelector(`[data-awaiting="${code}"]`, { timeout: 10000 }).catch(() => {});
    check("UI: the Accountant's page shows the refused event", /Đã từ chối/.test(await text(a.page, `[data-awaiting="${code}"]`)));
    await click(a.page, `[data-awaiting="${code}"] [data-action="reassign"]`);
    await chooseManager(a.page, secondName, "");
    await a.page.waitForFunction((c, n) => document.querySelector(`[data-awaiting="${c}"]`)?.textContent.includes(n), { timeout: 10000 }, code, secondName).catch(() => {});
    check("UI: the event now waits for the second Manager", /Đang chờ nhận/.test(await text(a.page, `[data-awaiting="${code}"]`)));
    await a.ctx.close();
    check("API: the first Manager no longer operates the event", [403, 404].includes((await call(BASE, manager, `projects/${code}/assignment/accept`, "POST")).status)
      || (await call(BASE, manager, `projects/${code}/assignment`)).body?.canAnswer !== true);

    // The second Manager accepts.
    const s = await signIn(browser, secondEmail, errors);
    await s.page.goto(`${BASE}/manager/projects/${code}`, { waitUntil: "networkidle2" });
    await click(s.page, "#acceptAssignment");
    await s.page.waitForSelector("#handover", { timeout: 10000 }).catch(() => {});
    check("UI: after accepting, the banner offers the handover", !!(await s.page.$("#handover")) && !(await s.page.$("#assignmentRequest")));
    const accepted = (await call(BASE, second, `projects/${code}/assignment`)).body;
    check("API: the second Manager is in charge and accepted", accepted?.accepted === true && accepted?.managerId === secondId, JSON.stringify(accepted));
    check("API: the event left the Accountant's list", !((await call(BASE, acct, "admin/assignments")).body ?? []).some((r) => r.projectCode === code));
    check("API: the Accountant cannot reassign after acceptance (400)",
      (await call(BASE, acct, `projects/${code}/assignment/reassign`, "POST", { managerId: managers.find((x) => x.email === "manager@test.local")?.id })).status === 400);

    // A co-operator only reads.
    const firstId = managers.find((x) => x.email === "manager@test.local")?.id;
    const added = await call(BASE, second, `projects/${code}/managers`, "POST", { managerId: firstId, reason: "Hỗ trợ ngày cưới" });
    check("setup: the Manager in charge adds a co-operator", added.status === 200, added.text?.slice(0, 200));
    const co = (await call(BASE, manager, `projects/${code}/assignment`)).body;
    check("API: the co-operator is told they only read", co?.isCoOperator === true && co?.canHandOver === false, JSON.stringify(co));
    const coWrite = await call(BASE, manager, `projects/${code}/specification`, "PUT", { summary: "", guestCount: 0, items: [], note: "Đồng điều hành sửa" });
    check("API: the co-operator cannot change the event (403)", coWrite.status === 403, `${coWrite.status}`);
    check("API: the co-operator cannot hand it over", (await call(BASE, manager, `projects/${code}/handover`, "POST", { managerId: secondId, reason: "Tôi muốn nhận" })).status === 400);

    // Handover from the second Manager back to the first, accepted by the receiver.
    await s.page.reload({ waitUntil: "networkidle2" });
    await click(s.page, "#handover");
    await chooseManager(s.page, "WPSM Development Manager", "Nghỉ phép dài ngày");
    await s.page.waitForSelector("#pendingHandover", { timeout: 10000 }).catch(() => {});
    check("UI: the pending handover is shown with a withdraw button", !!(await s.page.$("#cancelHandover")));
    check("API: still in charge until the receiver accepts", (await call(BASE, second, `projects/${code}/assignment`)).body?.managerId === secondId);
    const handAccept = await call(BASE, manager, `projects/${code}/assignment/accept`, "POST");
    check("API: the receiver accepts the handover", handAccept.status === 200, handAccept.text?.slice(0, 200));
    const after = (await call(BASE, manager, `projects/${code}/assignment`)).body;
    check("API: the event moved to the receiver", after?.managerId === firstId && after?.accepted === true && after?.isCoOperator === false, JSON.stringify(after));
    check("API: the history keeps every step", (after?.history ?? []).length >= 3, JSON.stringify(after?.history?.map((h) => h.status)));
    const oldWrite = await call(BASE, second, `projects/${code}/specification`, "PUT", { summary: "", guestCount: 0, items: [], note: "Sau khi bàn giao" });
    check("API: the Manager who handed over cannot change it any more", [403, 404].includes(oldWrite.status), `${oldWrite.status}`);
    await s.ctx.close();
  } finally {
    await browser.close();
  }
  check("UI: no page errors", errors.length === 0, errors.join(" | "));
  console.log(bad === 0 ? "ALL PASS" : `${bad} FAILED`);
  process.exit(bad === 0 ? 0 : 1);
})().catch((e) => { console.error(e); process.exit(1); });
