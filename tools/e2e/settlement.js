// Settlement request (phiếu tất toán MSKTT, payment flow step 7) on PostgreSQL: the Manager in charge reports the event operated (UI), the draft
// is hidden from the customer, the Accountant returns it with a reason, the Manager reports again, the Accountant approves (UI) and the customer
// sees the SePay QR (UI); an underpaid transfer opens an issue, the exact transfer pays it, the event is settled with its receipt.
// Who may do what: the Admin and the Manager cannot approve, the Accountant cannot report, cash needs an approved request and the exact amount.
// Runs on a throwaway database with the development seed (admin@test.local, accountant@test.local, manager@test.local, password in TEST_PW;
// seed customers use Wedding2025!) after roles.js (receiving account set), the React build and Chrome. Uses the seeded event WPSM-DEMO-03
// (held 3 days ago, deposit paid): run on a fresh database. Transfers are sent by tools/sepay/simulate-webhook.js.
const puppeteer = require("puppeteer-core");
const { sendWebhook } = require("../sepay/simulate-webhook");
const BASE = process.env.REACT_BASE || "http://localhost:5300";
const PW = process.env.TEST_PW;
const EVENT = "WPSM-DEMO-03";
const CUSTOMER = "khoaanh.wedding@gmail.com";
const CUSTOMER_PW = "Wedding2025!";
const SECRET = `whsec-e2e-${Date.now()}`;
let bad = 0;
const check = (name, ok, detail = "") => { if (!ok) bad++; console.log(`${ok ? "PASS" : "FAIL"} ${name} ${ok ? "" : detail}`); };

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
const cashForm = (amount) => { const f = new FormData(); f.append("amount", String(amount)); f.append("note", "e2e"); return f; };
const waitFor = (page, fn, arg, timeout = 10000) => page.waitForFunction(fn, { timeout }, arg).then(() => true).catch(() => false);
const click = async (page, xpath) => (await page.waitForSelector(`::-p-xpath(${xpath})`, { visible: true, timeout: 10000 })).click();
const dialogShown = (page) => page.waitForFunction(() => {
  const d = document.querySelector('[role="dialog"]');
  return d && getComputedStyle(d.closest(".MuiDialog-container") ?? d).opacity === "1";
}, { timeout: 8000 }).then(() => new Promise((r) => setTimeout(r, 300)));
async function signIn(browser, email, password, errors) {
  const ctx = await browser.createBrowserContext();
  const page = await ctx.newPage();
  await page.setViewport({ width: 1500, height: 1000 });
  page.on("pageerror", (e) => errors.push(e.message));
  await page.goto(`${BASE}/login`, { waitUntil: "networkidle2" });
  await page.type("#email", email);
  await page.type("#password", password);
  await click(page, '//button[normalize-space(.)="Đăng nhập"]');
  await page.waitForFunction(() => location.pathname !== "/login", { timeout: 10000 }).catch(() => {});
  return { ctx, page };
}

(async () => {
  const admin = await token("admin@test.local");
  const accountant = await token("accountant@test.local");
  const manager = await token("manager@test.local");
  const customer = await token(CUSTOMER, CUSTOMER_PW);
  check("setup: admin, accountant, manager and the customer sign in", !!admin && !!accountant && !!manager && !!customer);
  const account = (await api(admin, "admin/payment-accounts")).body?.active;
  check("setup: a receiving account exists", !!account, "run roles.js first");
  check("setup: webhook secret saved", (await api(admin, "admin/sepay-connection", "PUT", { webhookSecret: SECRET })).status === 200);
  const before = (await api(manager, `projects/${EVENT}/payments`)).body;
  const due = before?.summary?.outstandingBalance;
  check("setup: the seeded event is held, deposit paid, money left to collect", before?.summary?.isEventCompleted && !before?.summary?.isSettled && due > 0,
    JSON.stringify(before?.summary));

  // Who may report: not the Accountant; the old Manager recording is gone.
  check("API: the Accountant cannot report the event operated (403)", (await api(accountant, `projects/${EVENT}/settlement/report-done`, "POST", {})).status === 403);
  const legacy = await api(manager, `projects/${EVENT}/payments/record`, "POST", cashForm(due));
  check("API: the Manager no longer records money (old endpoint gone)", legacy.status === 404 || legacy.status === 405, `${legacy.status}`);
  check("API: the customer sees no settlement request yet", (await api(customer, "customer/settlement-request")).body === null);

  const errors = [];
  const browser = await puppeteer.launch({ executablePath: "C:/Program Files/Google/Chrome/Application/chrome.exe", headless: true });
  try {
    // Manager reports in the UI.
    const m = await signIn(browser, "manager@test.local", PW, errors);
    await m.page.goto(`${BASE}/manager/projects/${EVENT}/payments`, { waitUntil: "networkidle2" });
    check("UI Manager: no Ghi nhận tất toán button any more", !(await m.page.waitForFunction(() => [...document.querySelectorAll("button")].some((b) => b.innerText.includes("Ghi nhận tất toán")), { timeout: 2000 }).catch(() => null)));
    await (await m.page.waitForSelector("#reportOperationsDone", { visible: true, timeout: 10000 })).click();
    await dialogShown(m.page);
    await m.page.type('[data-field="dialogText"]', "Đã chốt hết, không phát sinh thêm");
    await m.page.click('[role="dialog"] [data-action="confirm"]');
    check("UI Manager: the card says the request waits for the Accountant",
      await waitFor(m.page, () => document.querySelector("#settlementRequest")?.dataset.status === "Draft" && document.querySelector('[data-field="settlementStatus"]')?.innerText.includes("chờ kế toán duyệt")));
    const first = (await api(manager, `projects/${EVENT}/settlement/request`)).body;
    check("API: the draft is for the exact remainder, code MSKTT", first?.status === "Draft" && first?.amount === due && /^MSKTT\d{8}[A-Z0-9]{4}$/.test(first?.code ?? ""), JSON.stringify(first));
    check("API: reporting twice is refused", (await api(manager, `projects/${EVENT}/settlement/report-done`, "POST", {})).status === 400);
    check("API: the customer does not see the draft", (await api(customer, "customer/settlement-request")).body === null);
    const notes = JSON.stringify((await api(accountant, "notifications")).body ?? "");
    check("API: the Accountant is told", notes.includes(first?.code ?? "none"));

    // Office reads; only the Accountant decides.
    const list = (await api(accountant, "admin/settlements?status=Draft")).body ?? [];
    check("API: the Accountant lists it waiting for approval", list.some((r) => r.id === first?.id && r.projectCode === EVENT));
    check("API: the Admin reads it", (await api(admin, `admin/settlements/${first?.id}`)).status === 200);
    check("API: the Admin cannot approve (403)", (await api(admin, `admin/settlements/${first?.id}/approve`, "POST")).status === 403);
    check("API: the Manager cannot approve (403)", (await api(manager, `admin/settlements/${first?.id}/approve`, "POST")).status === 403);
    check("API: cash before approval is refused", (await api(accountant, `admin/settlements/${first?.id}/cash`, "POST", cashForm(due))).status === 400);

    // Return with a reason, the Manager reports again.
    check("API: returning without a reason is refused", (await api(accountant, `admin/settlements/${first?.id}/return`, "POST", { reason: "x" })).status === 400);
    const returned = await api(accountant, `admin/settlements/${first?.id}/return`, "POST", { reason: "Thiếu hợp đồng phát sinh bàn thêm" });
    check("API: the Accountant returns it", returned.status === 200 && returned.body?.detail?.summary?.status === "Cancelled", returned.text.slice(0, 200));
    await m.page.reload({ waitUntil: "networkidle2" });
    check("UI Manager: the reason is shown and the button is back",
      await waitFor(m.page, () => document.querySelector('[data-field="settlementReturned"]')?.innerText.includes("Thiếu hợp đồng phát sinh") && !!document.querySelector("#reportOperationsDone")));
    const again = await api(manager, `projects/${EVENT}/settlement/report-done`, "POST", { note: "Đã bổ sung" });
    check("API: the Manager reports again", again.status === 200 && again.body?.code !== first?.code, again.text.slice(0, 200));
    await m.ctx.close();
    const request = (await api(manager, `projects/${EVENT}/settlement/request`)).body;

    // Accountant approves in the UI.
    const a = await signIn(browser, "accountant@test.local", PW, errors);
    await a.page.goto(`${BASE}/accountant/settlements`, { waitUntil: "networkidle2" });
    await (await a.page.waitForSelector(`[data-settlement="${request?.id}"]`, { visible: true, timeout: 10000 })).click();
    await a.page.waitForFunction((id) => location.pathname.endsWith(`/accountant/settlements/${id}`), { timeout: 8000 }, request?.id).catch(() => {});
    await (await a.page.waitForSelector("#approveSettlement", { visible: true, timeout: 10000 })).click();
    await dialogShown(a.page);
    await a.page.click('[role="dialog"] [data-action="confirm"]');
    check("UI Accountant: approving shows Đã gửi khách and the SePay QR with the code",
      await waitFor(a.page, (code) => document.querySelector('[data-field="settlementStatus"]')?.dataset.status === "Issued"
        && (document.querySelector('[data-field="settlementQr"]')?.getAttribute("src") ?? "").includes(`des=${code}`), request?.code));
    check("UI Accountant: Thu tiền mặt is offered", !!(await a.page.$("#collectSettlementCash")));
    check("API: cash for another amount is refused", (await api(accountant, `admin/settlements/${request?.id}/cash`, "POST", cashForm(due - 1000))).status === 400);

    // Customer sees the QR.
    const c = await signIn(browser, CUSTOMER, CUSTOMER_PW, errors);
    await c.page.goto(`${BASE}/customer/payments`, { waitUntil: "networkidle2" });
    check("UI customer: the transfer card shows the code and the QR",
      await waitFor(c.page, (code) => document.querySelector('[data-field="settlementCode"]')?.innerText === code
        && (document.querySelector('[data-field="settlementQr"]')?.getAttribute("src") ?? "").includes(`des=${code}`), request?.code));

    // Underpaid transfer: an issue, nothing paid. Exact transfer: paid, event settled.
    const short = await sendWebhook({ base: BASE, secret: SECRET, code: request?.code, amount: due - 50000, account: account?.accountNumber, id: Date.now() });
    check("SePay: the short transfer is accepted", short.status === 200, JSON.stringify(short));
    const issued = (await api(accountant, `admin/settlements/${request?.id}`)).body;
    check("API: an underpaid transfer leaves the request waiting", issued?.summary?.status === "Issued");
    const opened = ((await api(accountant, "admin/payment-logs?action=IssueOpened")).body?.items ?? []).map((l) => l.message).join(" | ");
    check("API: the underpayment is a payment issue", opened.includes(request?.code) && opened.includes("thiếu"), opened.slice(0, 300));

    const full = await sendWebhook({ base: BASE, secret: SECRET, code: request?.code, amount: due, account: account?.accountNumber, id: Date.now() + 7 });
    check("SePay: the exact transfer is accepted", full.status === 200, JSON.stringify(full));
    const paid = (await api(accountant, `admin/settlements/${request?.id}`)).body;
    check("API: the request is paid by transfer and the event settled", paid?.summary?.status === "Paid" && paid?.summary?.paidMethod === "Bank"
      && paid?.summary?.projectStatus === "Settled", JSON.stringify(paid?.summary));
    const after = (await api(manager, `projects/${EVENT}/payments`)).body;
    const row = after?.milestones?.find((x) => x.paymentType === "Settlement");
    check("API: the settlement payment is recorded paid with its receipt (CK_Payment_Paid on PostgreSQL)",
      after?.summary?.isSettled && after?.summary?.outstandingBalance === 0 && row?.status === "Paid" && row?.receiptAvailable, JSON.stringify(row));
    const receipt = await fetch(`${BASE}/api/wpsm/projects/${EVENT}/payments/Settlement/receipt`, { headers: { Authorization: `Bearer ${manager}` } });
    check("API: the settlement receipt PDF downloads", receipt.status === 200 && (receipt.headers.get("content-type") ?? "").includes("pdf"));
    check("UI Accountant: the page updates by itself to Đã thanh toán (SignalR)",
      await waitFor(a.page, () => document.querySelector('[data-field="settlementStatus"]')?.dataset.status === "Paid" && !!document.querySelector("#settlementPaid"), null, 15000));
    check("UI customer: the page says the settlement is paid", await waitFor(c.page, () => !!document.querySelector("#settlementPaid"), null, 15000));
    const logs = ((await api(accountant, `admin/payment-logs?search=${request?.code}`)).body?.items ?? []).map((l) => l.action);
    check("API: the payment log has report, approve, issue and paid", ["ApprovalRequested", "Approved", "RequestIssued", "Paid"].every((x) => logs.includes(x)), JSON.stringify(logs));
    check("API: a paid request cannot take cash", (await api(accountant, `admin/settlements/${request?.id}/cash`, "POST", cashForm(due))).status === 400);
    await a.ctx.close();
    await c.ctx.close();
  } finally {
    await browser.close();
  }

  check("no page errors", errors.length === 0, errors.join(" | "));
  console.log(bad ? `${bad} check(s) failed` : "all checks passed");
  process.exit(bad ? 1 : 0);
})().catch((e) => { console.error(e); process.exit(1); });
