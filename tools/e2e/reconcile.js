// SePay reconciliation (payment flow step 3): the hourly job asks SePay for the last 48 hours and stores what the webhook missed; the
// Accountant can run it now ("Đối soát ngay") from the payment issues screen, the Admin only sees the last run. Every run is in the payment log.
// Runs on a throwaway PostgreSQL database with no SePay token (L-22: nothing goes out), so the run reports the missing token: storing a
// missed transfer and matching it again are unit tested (SepayWebhookTests) with a fake SePay.
const puppeteer = require("puppeteer-core");
const { call } = require("./lib/book");
const BASE = process.env.REACT_BASE || "http://localhost:5300";
const PW = process.env.TEST_PW;
let bad = 0;
const check = (name, ok, detail = "") => { if (!ok) bad++; console.log(`${ok ? "PASS" : "FAIL"} ${name} ${ok ? "" : detail}`); };
const token = async (email) => {
  const r = await fetch(`${BASE}/api/wpsm/auth/token`, { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ email, password: PW }) });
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

(async () => {
  const acct = await token("accountant@test.local");
  const admin = await token("admin@test.local");
  const manager = await token("manager@test.local");
  check("setup: accountant, admin and manager sign in", !!acct && !!admin && !!manager);

  check("API: the Admin cannot run it (403)", (await call(BASE, admin, "admin/payment-issues/reconcile", "POST")).status === 403);
  check("API: a Manager cannot see it (403)", (await call(BASE, manager, "admin/payment-issues/reconcile")).status === 403);
  const run = await call(BASE, acct, "admin/payment-issues/reconcile", "POST");
  // No token here: refused with the reason, unless transactions were waiting to be matched again (then 200 with the error inside).
  check("API: without a SePay token the run says so", (run.status === 400 && /token/.test(run.body?.message ?? "")) || (run.status === 200 && /token/.test(run.body?.error ?? "")),
    `${run.status} ${run.text?.slice(0, 200)}`);
  const status = (await call(BASE, admin, "admin/payment-issues/reconcile")).body;
  check("API: the last run is in the payment log, readable by the Admin", /không chạy được/.test(status?.lastRun?.message ?? "") && !!status?.lastRun?.at, JSON.stringify(status));
  const logs = await call(BASE, acct, "admin/payment-logs?action=ReconcileRun");
  check("API: the payment log lists the run", logs.status === 200 && JSON.stringify(logs.body).includes("Đối soát SePay"), `${logs.status} ${logs.text?.slice(0, 200)}`);

  const errors = [];
  const browser = await puppeteer.launch({ executablePath: "C:/Program Files/Google/Chrome/Application/chrome.exe", headless: true });
  try {
    const a = await signIn(browser, "accountant@test.local", errors);
    await a.page.goto(`${BASE}/accountant/payment-issues`, { waitUntil: "networkidle2" });
    await a.page.waitForSelector("#lastReconcile", { timeout: 10000 }).catch(() => {});
    const before = await a.page.$eval("#lastReconcile", (e) => e.textContent).catch(() => "");
    check("UI: the Accountant sees the last run", /Lần đối soát SePay gần nhất/.test(before), before);
    await (await a.page.waitForSelector("#reconcileNow", { visible: true })).click();
    const toast = await a.page.waitForFunction(() => /token API của SePay/.test(document.body.innerText), { timeout: 15000 }).then(() => true).catch(() => false);
    check("UI: the button shows why SePay could not be asked", toast);
    await a.ctx.close();

    const d = await signIn(browser, "admin@test.local", errors);
    await d.page.goto(`${BASE}/admin/payment-issues`, { waitUntil: "networkidle2" });
    await d.page.waitForSelector("#lastReconcile", { timeout: 10000 }).catch(() => {});
    check("UI: the Admin sees the last run without the button", !!(await d.page.$("#lastReconcile")) && !(await d.page.$("#reconcileNow")));
    await d.ctx.close();
  } finally {
    await browser.close();
  }
  check("UI: no page errors", errors.length === 0, errors.join(" | "));
  console.log(bad === 0 ? "ALL PASS" : `${bad} FAILED`);
  process.exit(bad === 0 ? 0 : 1);
})().catch((e) => { console.error(e); process.exit(1); });
