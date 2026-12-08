// Stage-2 adjustments confirmed by the customer (payment flow step 6): the operator's change is only a proposal; the customer confirms it in
// the app (services and total change, the Accountants are told old → new) or refuses with a reason; the operator can withdraw or replace it.
// Runs on a throwaway PostgreSQL database with the development seed (accountant@test.local, manager@test.local, admin@test.local, password in
// TEST_PW), the React build and Chrome. The expiry on the lock date runs in the daily job (unit tested; Hangfire is off here).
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

// Every line as it is now, the first one with `extra` more of it.
const linesWith = (spec, extra, index = 0) => spec.map((s, i) => ({ catalogItemId: Number(s.catalogItemId), description: s.description, quantity: s.quantity + (i === index ? extra : 0), unitPrice: s.unitPrice }));

(async () => {
  const acct = await token("accountant@test.local");
  const admin = await token("admin@test.local");
  const manager = await token("manager@test.local");
  check("setup: accountant, admin and manager sign in", !!acct && !!admin && !!manager);

  // An event in stage 2 (40+ days away), with a new customer account.
  const day = isoIn(45 + (Number(stamp) % 30));
  const halls = (await call(BASE, acct, `halls?date=${day}`)).body ?? [];
  const hall = halls.filter((h) => h.slots.some((s) => s.available)).sort((a, b) => a.maxTables - b.maxTables)[0];
  const combo = ((await call(BASE, acct, "packages")).body ?? []).find((c) => c.packageId === hall.suggestedPackageId);
  const email = `adjust${stamp}@example.com`;
  const booked = await bookEvent(BASE, acct, {
    coupleName: `Khách Điều Chỉnh ${stamp}`, customerEmail: email, customerPhone: "0912345678", hall: hall.name, slot: hall.slots.find((s) => s.available).slotName,
    eventDate: day, baseValue: 0, depositAmount: 0, packageId: combo.packageId, tableCount: hall.minTables,
    items: combo.items.map((i) => ({ catalogItemId: i.catalogItemId, description: i.name, quantity: i.perTable ? i.quantity * hall.minTables : i.quantity, unitPrice: i.unitPrice })),
  });
  const code = booked.projectCode;
  check("setup: the event is booked with a customer account", !!code && !!booked.body?.temporaryPassword, booked.text?.slice(0, 200));
  const first = await token(email, booked.body?.temporaryPassword);
  await call(BASE, first, "auth/change-password", "POST", { currentPassword: booked.body?.temporaryPassword, newPassword: PW, confirmPassword: PW });
  const customer = await token(email);
  check("setup: the customer signs in", !!customer);

  const project = (await call(BASE, manager, `projects/${code}`)).body;
  const before = Number(project.currentTotal);
  const spec = project.specification;
  const unit = Number(spec[0].unitPrice);

  // The operator proposes: nothing changes yet.
  const proposed = await call(BASE, manager, `projects/${code}/specification`, "PUT",
    { summary: "", guestCount: 0, items: linesWith(spec, 2), note: "Khách thêm 2 phần theo danh sách mới", noteType: "Adjustment" });
  check("API: the operator's change is saved as a proposal", proposed.status === 200 && Number(proposed.body?.currentTotal) === before, proposed.text.slice(0, 200));
  const list = (await call(BASE, manager, `projects/${code}/adjustments`)).body ?? [];
  check("API: the proposal waits for the customer with the totals and the lock date", list[0]?.status === "Pending" && Number(list[0]?.totalBefore) === before
    && Number(list[0]?.totalAfter) === before + 2 * unit && !!list[0]?.expiresOn, JSON.stringify(list[0]));
  check("API: the line change is marked", list[0]?.lines?.some((l) => l.change === "Changed" && l.currentQuantity === spec[0].quantity));
  check("API: the Admin and the Accountant read the proposals", (await call(BASE, admin, `projects/${code}/adjustments`)).status === 200
    && (await call(BASE, acct, `projects/${code}/adjustments`)).status === 200);
  check("API: the customer cannot use the operator's endpoints", (await call(BASE, customer, `projects/${code}/specification`, "PUT", { items: linesWith(spec, 1), note: "Tự sửa" })).status === 403);
  const same = await call(BASE, manager, `projects/${code}/specification`, "PUT", { summary: "", guestCount: 0, items: linesWith(spec, 0), note: "Không đổi gì cả", noteType: "Adjustment" });
  check("API: a proposal equal to the current services is refused", same.status === 400);
  const other = await token("khoaanh.wedding@gmail.com", "Wedding2025!");
  if (other) check("API: another customer cannot confirm it (404)", (await call(BASE, other, `customer/adjustments/${list[0].id}/confirm`, "POST")).status === 404);

  const errors = [];
  const browser = await puppeteer.launch({ executablePath: "C:/Program Files/Google/Chrome/Application/chrome.exe", headless: true });
  try {
    // The customer confirms in the app.
    const c = await signIn(browser, email, errors);
    await c.page.goto(`${BASE}/customer/event`, { waitUntil: "networkidle2" });
    check("UI: the customer is told a proposal waits", await c.page.waitForSelector("#adjustmentWaiting", { timeout: 10000 }).then(() => true).catch(() => false));
    const total = await c.page.$eval('#pendingAdjustment [data-field="adjustmentTotal"]', (e) => e.textContent).catch(() => "");
    check("UI: the proposal shows the change and the totals", !!(await c.page.$('#pendingAdjustment [data-change="Changed"]')) && total.includes("→"), total);
    await c.page.click("#confirmAdjustment");
    check("UI: after confirming no proposal waits", await c.page.waitForFunction(() => !document.querySelector("#pendingAdjustment"), { timeout: 10000 }).then(() => true).catch(() => false));
    check("UI: the history shows it confirmed", !!(await c.page.$('#adjustmentProposals [data-status="Confirmed"]')));
    await c.ctx.close();

    const after = (await call(BASE, manager, `projects/${code}`)).body;
    check("API: the services and the total changed", Number(after.currentTotal) === before + 2 * unit && after.specification[0].quantity === spec[0].quantity + 2,
      `${after.currentTotal} vs ${before + 2 * unit}`);
    const acctNotes = (await call(BASE, acct, "notifications?pageSize=50")).body?.items ?? [];
    check("API: the Accountant is told the total old → new", acctNotes.some((n) => (n.message ?? "").includes(code) && (n.message ?? "").includes("→")),
      JSON.stringify(acctNotes.slice(0, 3).map((n) => n.message)));

    // The operator proposes from the screen, then withdraws.
    const m = await signIn(browser, "manager@test.local", errors);
    await m.page.goto(`${BASE}/manager/projects/${encodeURIComponent(code)}/specification`, { waitUntil: "networkidle2" });
    await m.page.waitForSelector("[data-spec-quantity]", { timeout: 10000 });
    await m.page.waitForSelector("#latestProposal", { timeout: 10000 }).catch(() => {});
    check("UI: the operator sees the last answer", (await m.page.$eval("#latestProposal", (e) => e.getAttribute("data-status")).catch(() => null)) === "Confirmed");
    const qty = await m.page.$("[data-spec-quantity]");
    await qty.click({ clickCount: 3 });
    await qty.type(String(spec[0].quantity + 3));
    await m.page.click("#saveSpecificationBtn");
    await m.page.waitForSelector('[role="dialog"] textarea', { visible: true });
    await m.page.type('[role="dialog"] textarea:not([readonly])', "Khách thêm 1 phần nữa sau buổi thử món");
    await m.page.click("#sendProposal");
    check("UI: the proposal is sent and shown as waiting", await m.page.waitForSelector("#pendingProposal", { timeout: 10000 }).then(() => true).catch(() => false));
    check("API: the event total did not move", Number((await call(BASE, manager, `projects/${code}`)).body?.currentTotal) === before + 2 * unit);
    await m.page.click("#withdrawProposal");
    check("UI: withdrawing clears the waiting proposal", await m.page.waitForFunction(() => !document.querySelector("#pendingProposal")
      && document.querySelector("#latestProposal")?.getAttribute("data-status") === "Withdrawn", { timeout: 10000 }).then(() => true).catch(() => false));
    check("API: the customer has nothing to answer after the withdrawal",
      !((await call(BASE, customer, "customer/adjustments")).body ?? []).some((a) => a.status === "Pending"));

    // A refusal needs a reason; the operator reads it.
    const now = (await call(BASE, manager, `projects/${code}`)).body.specification;
    await call(BASE, manager, `projects/${code}/specification`, "PUT", { summary: "", guestCount: 0, items: linesWith(now, -1), note: "Khách bớt 1 phần", noteType: "Adjustment" });
    const pending = ((await call(BASE, customer, "customer/adjustments")).body ?? []).find((a) => a.status === "Pending");
    check("API: a refusal without a reason is refused", (await call(BASE, customer, `customer/adjustments/${pending?.id}/reject`, "POST", { reason: "ko" })).status === 400);
    check("API: the customer refuses with a reason", (await call(BASE, customer, `customer/adjustments/${pending?.id}/reject`, "POST", { reason: "Gia đình vẫn giữ số phần cũ" })).status === 200);
    await m.page.reload({ waitUntil: "networkidle2" });
    await m.page.waitForSelector("#latestProposal", { timeout: 10000 }).catch(() => {});
    const latest = await m.page.$eval("#latestProposal", (e) => [e.getAttribute("data-status"), e.textContent]).catch(() => []);
    check("UI: the operator sees the refusal and its reason", latest[0] === "Rejected" && (latest[1] ?? "").includes("Gia đình vẫn giữ số phần cũ"), JSON.stringify(latest));
    check("API: a refused proposal cannot be confirmed", (await call(BASE, customer, `customer/adjustments/${pending?.id}/confirm`, "POST")).status === 400);
    await m.ctx.close();
  } finally {
    await browser.close();
  }

  check("no page errors", errors.length === 0, errors.join(" | "));
  console.log(bad ? `${bad} check(s) failed` : "all checks passed");
  process.exit(bad ? 1 : 0);
})().catch((e) => { console.error(e); process.exit(1); });
