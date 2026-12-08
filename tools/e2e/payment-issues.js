// Payment issues (payment flow step 4): a deposit paid in two transfers without the code is merged by the Accountant into the request (UI),
// the excess becomes a refund recorded with proof (UI), money of no request is refunded whole, a manual issue needs a written resolution.
// Only the Accountant acts; the Admin reads, the Manager is refused. Runs on a throwaway PostgreSQL database with the development seed
// (admin@test.local, accountant@test.local, manager@test.local, password in TEST_PW), a receiving account, the React build and Chrome.
const puppeteer = require("puppeteer-core");
const fs = require("fs");
const os = require("os");
const path = require("path");
const { saveDraft, call, PNG } = require("./lib/book");
const { sendWebhook } = require("../sepay/simulate-webhook");
const BASE = process.env.REACT_BASE || "http://localhost:5300";
const PW = process.env.TEST_PW;
const SECRET = `whsec-e2e-${Date.now()}`;
let bad = 0;
const check = (name, ok, detail = "") => { if (!ok) bad++; console.log(`${ok ? "PASS" : "FAIL"} ${name} ${ok ? "" : detail}`); };
const stamp = Date.now().toString().slice(-6);
const isoIn = (days) => { const d = new Date(); d.setDate(d.getDate() + days); return d.toISOString().slice(0, 10); };
const signInToken = async (email) => {
  const r = await fetch(`${BASE}/api/wpsm/auth/token`, { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ email, password: PW }) });
  return (await r.json()).accessToken;
};
const pngForm = (fields, fileField) => {
  const form = new FormData();
  Object.entries(fields).forEach(([k, v]) => form.append(k, String(v)));
  if (fileField) form.append(fileField, new Blob([PNG], { type: "image/png" }), "chung-tu.png");
  return form;
};

async function issuedDeposit(acct, daysAway, email) {
  const day = isoIn(daysAway);
  const halls = (await call(BASE, acct, `halls?date=${day}`)).body ?? [];
  const hall = halls.filter((h) => h.slots.some((s) => s.available)).sort((a, b) => a.maxTables - b.maxTables)[0];
  const combo = ((await call(BASE, acct, "packages")).body ?? []).find((c) => c.packageId === hall.suggestedPackageId);
  const tables = hall.minTables;
  const draft = await saveDraft(BASE, acct, {
    coupleName: `Khách Vấn Đề ${stamp}`, customerEmail: email, customerPhone: "0912345678", hall: hall.name, slot: hall.slots.find((s) => s.available).slotName,
    eventDate: day, baseValue: 0, depositAmount: 0, packageId: combo.packageId, tableCount: tables,
    items: combo.items.map((i) => ({ catalogItemId: i.catalogItemId, description: i.name, quantity: i.perTable ? i.quantity * tables : i.quantity, unitPrice: i.unitPrice })),
  });
  const issued = await call(BASE, acct, `admin/contract-drafts/${draft.id}/issue`, "POST");
  const deposit = issued.body?.draft?.deposit;
  return { id: draft.id, code: deposit?.code, amount: deposit?.amount, account: deposit?.accountNumber };
}

const issueByContent = async (token, text) => ((await call(BASE, token, `admin/payment-issues?search=${encodeURIComponent(text)}`)).body ?? [])[0];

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

const statusOf = (page) => page.$eval('[data-field="issueStatus"]', (e) => e.getAttribute("data-status")).catch(() => null);
const waitStatus = (page, status) => page.waitForFunction((s) => document.querySelector('[data-field="issueStatus"]')?.getAttribute("data-status") === s,
  { timeout: 15000 }, status).then(() => true).catch(() => false);

(async () => {
  const admin = await signInToken("admin@test.local");
  const acct = await signInToken("accountant@test.local");
  const manager = await signInToken("manager@test.local");
  check("setup: admin, accountant and manager sign in", !!admin && !!acct && !!manager);
  const saved = await call(BASE, admin, "admin/sepay-connection", "PUT", { webhookSecret: SECRET });
  check("setup: webhook secret saved", saved.status === 200, saved.text.slice(0, 200));

  const d = await issuedDeposit(acct, 40 + (Number(stamp) % 50), `issue${stamp}@example.com`);
  check("setup: a deposit request is issued", /^MSKDC/.test(d.code ?? "") && d.amount > 0, JSON.stringify(d));

  // The customer pays in two transfers and forgets the code; together 500 more than asked.
  const first = Math.floor(d.amount / 2);
  const second = d.amount - first + 500;
  await sendWebhook({ base: BASE, secret: SECRET, content: `coc lan 1 ${stamp}`, amount: first, account: d.account, id: Number(stamp) * 10 + 1 });
  await sendWebhook({ base: BASE, secret: SECRET, content: `coc lan 2 ${stamp}`, amount: second, account: d.account, id: Number(stamp) * 10 + 2 });
  const i1 = await issueByContent(acct, `coc lan 1 ${stamp}`);
  const i2 = await issueByContent(acct, `coc lan 2 ${stamp}`);
  check("API: each transfer without the code is an open payment issue", i1?.status === "Open" && i2?.status === "Open" && i1.hasTransfer, JSON.stringify([i1, i2]));

  // Roles: the Manager is refused, the Admin reads but cannot act.
  check("API: the Manager cannot read payment issues (403)", (await call(BASE, manager, "admin/payment-issues")).status === 403);
  check("API: the Admin reads the list and the detail", (await call(BASE, admin, "admin/payment-issues")).status === 200
    && (await call(BASE, admin, `admin/payment-issues/${i1.id}`)).body?.transfer?.amount === first);
  check("API: the Admin cannot assign, close or open (403)", (await call(BASE, admin, `admin/payment-issues/${i1.id}/assign`, "POST", { paymentCode: d.code })).status === 403
    && (await call(BASE, admin, `admin/payment-issues/${i1.id}/resolve`, "POST", { resolution: "Admin đóng thử vấn đề" })).status === 403
    && (await call(BASE, admin, "admin/payment-issues", "POST", pngForm({ kind: "Reversal", title: "Admin mở", detail: "Admin mở thử vấn đề" }))).status === 403);

  // One transfer alone is not enough (no partial payment).
  const short = await call(BASE, acct, `admin/payment-issues/${i1.id}/assign`, "POST", { paymentCode: d.code });
  check("API: one transfer alone cannot pay the request", short.status === 400 && /Chưa đủ/.test(short.body?.message ?? ""), short.text.slice(0, 200));

  const errors = [];
  const browser = await puppeteer.launch({ executablePath: "C:/Program Files/Google/Chrome/Application/chrome.exe", headless: true });
  const tmp = path.join(os.tmpdir(), `chung-tu-${stamp}.png`);
  fs.writeFileSync(tmp, PNG);
  try {
    // The Accountant: list, take, merge the two transfers into the request.
    const { ctx, page } = await signIn(browser, "accountant@test.local", errors);
    await page.goto(`${BASE}/accountant/payment-issues`, { waitUntil: "networkidle2" });
    await page.waitForSelector(`[data-issue="${i2.id}"]`, { timeout: 10000 }).catch(() => {});
    check("UI: the Accountant's menu has payment issues and the list shows both transfers",
      !!(await page.$(`[data-issue="${i1.id}"]`)) && !!(await page.$(`[data-issue="${i2.id}"]`)) && !!(await page.$("#openIssue")));
    await page.click(`[data-issue="${i1.id}"]`);
    await page.waitForSelector("#issueTransfer", { timeout: 10000 });
    const transferText = await page.$eval("#issueTransfer", (e) => e.textContent);
    check("UI: the detail shows the transfer as the bank reported it", transferText.includes(`coc lan 1 ${stamp}`));
    await page.click("#takeIssue");
    check("UI: taking the issue marks it in progress", await waitStatus(page, "InProgress"));
    await page.click("#assignIssue");
    await page.waitForSelector("#assignCode", { visible: true });
    await page.type("#assignCode", d.code);
    await page.click(`[data-merge="${i2.id}"] input`).catch(async () => page.click(`[data-merge="${i2.id}"]`));
    const totalText = await page.$eval("#assignTotal", (e) => e.textContent);
    check("UI: the dialog adds the merged transfer to the total", totalText.replace(/\D/g, "").includes(String(first + second)), totalText);
    await page.click("#assignConfirm");
    check("UI: assigning closes the issue", await waitStatus(page, "Resolved"));
    const resolution = await page.$eval("#issueResolution", (e) => e.textContent).catch(() => "");
    check("UI: the resolution names the request and the merge", resolution.includes(d.code) && resolution.includes("gộp 2"), resolution);

    const draft = (await call(BASE, acct, `admin/contract-drafts/${d.id}`)).body;
    check("API: the deposit request is paid by bank with the excess flagged", draft?.deposit?.status === "Paid" && draft?.deposit?.bankVerification === "Verified",
      JSON.stringify(draft?.deposit));
    check("API: the merged issue is closed too", (await call(BASE, acct, `admin/payment-issues/${i2.id}`)).body?.summary?.status === "Resolved");
    const again = await call(BASE, acct, `admin/payment-issues/${i2.id}/assign`, "POST", { paymentCode: d.code });
    check("API: a closed issue cannot be assigned again", again.status === 400);

    // The excess: an Overpaid issue, refunded with proof from the UI.
    const over = ((await call(BASE, acct, `admin/payment-issues?search=${d.code}`)).body ?? []).find((i) => i.kind === "Overpaid");
    check("API: the excess opens an Overpaid issue of 500", over?.amount === 500, JSON.stringify(over));
    const noProof = await call(BASE, acct, `admin/payment-issues/${over.id}/refund`, "POST", pngForm({ amount: 500 }));
    check("API: a refund without proof is refused", noProof.status === 400 && /chứng từ/.test(noProof.body?.message ?? ""), noProof.text.slice(0, 200));
    await page.goto(`${BASE}/accountant/payment-issues/${over.id}`, { waitUntil: "networkidle2" });
    await page.waitForSelector("#refundOwed", { timeout: 10000 });
    await page.click("#refundIssue");
    await page.waitForSelector("#refundAmount", { visible: true });
    await page.type("#refundAmount", "500");
    await (await page.$("#refundProofFile")).uploadFile(tmp);
    await page.waitForFunction(() => !document.querySelector("#refundConfirm")?.disabled, { timeout: 5000 }).catch(() => {});
    await page.click("#refundConfirm");
    check("UI: recording the refund closes the issue", await waitStatus(page, "Resolved"));
    check("UI: the refund proof is listed", (await page.$eval("#issueEvidence", (e) => e.textContent).catch(() => "")).includes("Chứng từ hoàn tiền"));
    const overDetail = (await call(BASE, acct, `admin/payment-issues/${over.id}`)).body;
    check("API: the request's excess is refunded", overDetail?.request?.refundStatus === "Refunded", JSON.stringify(overDetail?.request));
    await ctx.close();

    // The Admin reads the same screens without action buttons.
    const a = await signIn(browser, "admin@test.local", errors);
    await a.page.goto(`${BASE}/admin/payment-issues?status=All`, { waitUntil: "networkidle2" });
    await a.page.waitForSelector(`[data-issue="${i1.id}"]`, { timeout: 10000 }).catch(() => {});
    check("UI: the Admin sees the list without the open button", !!(await a.page.$(`[data-issue="${i1.id}"]`)) && !(await a.page.$("#openIssue")));
    await a.page.goto(`${BASE}/admin/payment-issues/${i1.id}`, { waitUntil: "networkidle2" });
    await a.page.waitForSelector('[data-field="issueStatus"]', { timeout: 10000 });
    check("UI: the Admin's detail has no action", (await statusOf(a.page)) === "Resolved" && !(await a.page.$("#addEvidence")) && !(await a.page.$("#resolveIssue")));
    await a.ctx.close();
  } finally {
    await browser.close();
    fs.rmSync(tmp, { force: true });
  }

  // Money that belongs to no request: refunded whole, the transfer set aside.
  await sendWebhook({ base: BASE, secret: SECRET, content: `nham tai khoan ${stamp}`, amount: 777000, account: d.account, id: Number(stamp) * 10 + 3 });
  const stray = await issueByContent(acct, `nham tai khoan ${stamp}`);
  const strayRefund = await call(BASE, acct, `admin/payment-issues/${stray.id}/refund`, "POST", pngForm({ amount: 777000, note: "Trả lại khách" }, "proof"));
  const strayDetail = (await call(BASE, acct, `admin/payment-issues/${stray.id}`)).body;
  check("API: money of no request is refunded whole and the transfer set aside", strayRefund.status === 200 && strayDetail?.summary?.status === "Resolved"
    && strayDetail?.transfer?.matchStatus === "Ignored", strayRefund.text.slice(0, 200));

  // A manual issue with a file, closed only with a written resolution (CK_PaymentIssues_Resolved on PostgreSQL).
  const opened = await call(BASE, acct, "admin/payment-issues", "POST",
    pngForm({ kind: "MissedWebhook", severity: "Critical", title: `Khách báo đã chuyển ${stamp}`, detail: "Khách gửi ảnh chuyển khoản, SePay chưa báo", paymentCode: d.code }, "evidence"));
  check("API: the Accountant opens a manual issue with a file", opened.status === 200 && opened.body?.id > 0, opened.text.slice(0, 200));
  const manual = (await call(BASE, acct, `admin/payment-issues/${opened.body?.id}`)).body;
  check("API: the manual issue is critical, tied to the request, with its file", manual?.summary?.severity === "Critical" && manual?.request?.code === d.code
    && manual?.evidence?.length === 1);
  const file = await call(BASE, acct, `files/${manual?.evidence?.[0]?.fileId}`);
  check("API: the Accountant gets a signed link to the issue file", file.status === 200 && !!file.body?.url, file.text.slice(0, 200));
  const badKind = await call(BASE, acct, "admin/payment-issues", "POST", pngForm({ kind: "Overpaid", title: "Sai loại vấn đề", detail: "Loại này hệ thống tự mở" }));
  check("API: a kind the system opens by itself is refused", badKind.status === 400);
  check("API: closing needs at least 10 characters", (await call(BASE, acct, `admin/payment-issues/${opened.body?.id}/resolve`, "POST", { resolution: "ok" })).status === 400);
  const closed = await call(BASE, acct, `admin/payment-issues/${opened.body?.id}/resolve`, "POST", { resolution: "Tiền đã về, SePay khớp tự động sau 2 giờ." });
  check("API: closing with a resolution works", closed.status === 200 && closed.body?.detail?.summary?.status === "Resolved", closed.text.slice(0, 200));
  const logs = ((await call(BASE, admin, `admin/payment-logs?search=${d.code}`)).body?.items ?? []).map((l) => l.action);
  check("API: the payment log has the assignment, the refund and the closing", ["TransactionMatched", "Refunded", "IssueResolved"].every((x) => logs.includes(x)),
    JSON.stringify(logs));

  check("no page errors", errors.length === 0, errors.join(" | "));
  console.log(bad ? `${bad} check(s) failed` : "all checks passed");
  process.exit(bad ? 1 : 0);
})().catch((e) => { console.error(e); process.exit(1); });
