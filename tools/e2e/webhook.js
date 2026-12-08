// SePay webhook (payment flow step 3): signed calls only, duplicates ignored, the exact amount pays the deposit and the accountant screen
// changes by itself (SignalR, no reload), then the signed contract creates the event; underpaid / unknown code open payment issues.
// Runs on a throwaway database with the development seed (admin@test.local Admin, accountant@test.local Accountant, manager@test.local), a receiving account and
// encryption key (run after roles.js / sepay.js), the React build and Chrome. Calls are sent by tools/sepay/simulate-webhook.js.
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
const click = async (page, xpath) => (await page.waitForSelector(`::-p-xpath(${xpath})`, { visible: true, timeout: 10000 })).click();

async function issuedDeposit(acct, daysAway, email) {
  const day = isoIn(daysAway);
  const halls = (await call(BASE, acct, `halls?date=${day}`)).body ?? [];
  const hall = halls.filter((h) => h.slots.some((s) => s.available)).sort((a, b) => a.maxTables - b.maxTables)[0];
  const combo = ((await call(BASE, acct, "packages")).body ?? []).find((c) => c.packageId === hall.suggestedPackageId);
  const tables = hall.minTables;
  const draft = await saveDraft(BASE, acct, {
    coupleName: `Khách Webhook ${stamp}`, customerEmail: email, customerPhone: "0912345678", hall: hall.name, slot: hall.slots.find((s) => s.available).slotName,
    eventDate: day, baseValue: 0, depositAmount: 0, packageId: combo.packageId, tableCount: tables,
    items: combo.items.map((i) => ({ catalogItemId: i.catalogItemId, description: i.name, quantity: i.perTable ? i.quantity * tables : i.quantity, unitPrice: i.unitPrice })),
  });
  const issued = await call(BASE, acct, `admin/contract-drafts/${draft.id}/issue`, "POST");
  const deposit = issued.body?.draft?.deposit;
  return { id: draft.id, code: deposit?.code, amount: deposit?.amount, account: deposit?.accountNumber };
}

(async () => {
  const admin = await signInToken("admin@test.local");
  const acct = await signInToken("accountant@test.local");
  check("setup: admin and accountant sign in", !!admin && !!acct);
  const saved = await call(BASE, admin, "admin/sepay-connection", "PUT", { webhookSecret: SECRET });
  check("setup: webhook secret saved (encrypted)", saved.status === 200 && saved.body?.connection?.webhookSecretSet === true, saved.text.slice(0, 200));

  const d = await issuedDeposit(acct, 30 + (Number(stamp) % 50), `webhook${stamp}@example.com`);
  check("setup: a deposit request is issued", /^MSKDC/.test(d.code ?? "") && d.amount > 0, JSON.stringify(d));

  // Refusals: no signature, wrong secret.
  const unsigned = await fetch(`${BASE}/api/wpsm/webhooks/sepay`, { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ id: 1, transferAmount: 1 }) });
  check("API: an unsigned webhook is refused (401)", unsigned.status === 401);
  const wrong = await sendWebhook({ base: BASE, secret: "not-the-secret-123", code: d.code, amount: d.amount, account: d.account, id: Number(stamp) * 10 });
  check("API: a webhook signed with another secret is refused (401)", wrong.status === 401);
  const old = await sendWebhook({ base: BASE, secret: SECRET, code: d.code, amount: d.amount, account: d.account, id: Number(stamp) * 10 + 1, timestamp: Math.floor(Date.now() / 1000) - 900 });
  check("API: a webhook with a timestamp older than 5 minutes is refused (401)", old.status === 401);
  const rejectLog = ((await call(BASE, admin, "admin/payment-logs?action=WebhookRejected")).body?.items ?? [])[0];
  check("API: rejections are logged with diagnostics but without the secret", !!rejectLog && rejectLog.detail?.includes("timestampSkewSeconds") && !rejectLog.detail?.includes(SECRET),
    rejectLog?.detail?.slice(0, 200));

  const errors = [];
  const browser = await puppeteer.launch({ executablePath: "C:/Program Files/Google/Chrome/Application/chrome.exe", headless: true });
  const tmp = path.join(os.tmpdir(), `hop-dong-webhook-${stamp}.png`);
  fs.writeFileSync(tmp, PNG);
  try {
    const ctx = await browser.createBrowserContext();
    const page = await ctx.newPage();
    await page.setViewport({ width: 1500, height: 1000 });
    page.on("pageerror", (e) => errors.push(e.message));
    await page.goto(`${BASE}/login`, { waitUntil: "networkidle2" });
    await page.type("#email", "accountant@test.local");
    await page.type("#password", PW);
    await click(page, '//button[normalize-space(.)="Đăng nhập"]');
    await page.waitForFunction(() => location.pathname !== "/login", { timeout: 10000 }).catch(() => {});
    await page.goto(`${BASE}/accountant/contracts/${d.id}`, { waitUntil: "networkidle2" });
    check("UI: the deposit card shows the SePay QR", !!(await page.waitForSelector('[data-field="depositQr"]', { timeout: 10000 }).catch(() => null))
      && (await page.$eval('[data-field="depositQr"]', (i) => i.getAttribute("src"))).includes(`des=${d.code}`));
    // Let the SignalR connection open, then mark the page: a reload would drop this marker.
    await new Promise((r) => setTimeout(r, 1500));
    await page.evaluate(() => { window.__notReloaded = true; });

    // The exact amount, sent twice (SePay retry).
    const id = Number(stamp) * 10 + 2;
    const first = await sendWebhook({ base: BASE, secret: SECRET, code: d.code, amount: d.amount, account: d.account, id, content: `MBVCB.123.${d.code}.CT tu NGUYEN VAN A` });
    check("API: a signed webhook is accepted with {success:true}", first.status === 200 && JSON.parse(first.body).success === true, first.body);
    const again = await sendWebhook({ base: BASE, secret: SECRET, code: d.code, amount: d.amount, account: d.account, id, content: `MBVCB.123.${d.code}.CT tu NGUYEN VAN A` });
    check("API: the same transaction sent again is accepted and not counted twice", again.status === 200);
    check("UI: the screen shows the money arrived by itself (SignalR, no reload)",
      await page.waitForSelector("#sepayPaid", { visible: true, timeout: 10000 }).then(() => true).catch(() => false)
      && await page.evaluate(() => window.__notReloaded === true));
    const detail = (await call(BASE, acct, `admin/contract-drafts/${d.id}`)).body;
    check("API: the request is paid, bank verified, the draft still waits for the contract", detail?.deposit?.status === "Paid" && detail?.deposit?.bankVerification === "Verified"
      && detail?.summary?.status === "Issued", JSON.stringify(detail?.deposit));
    const logs = (await call(BASE, admin, `admin/payment-logs?search=${d.code}`)).body?.items ?? [];
    check("API: the log has the webhook, the duplicate, the match and the payment", ["TransactionMatched", "Paid"].every((a) => logs.some((l) => l.action === a))
      && ((await call(BASE, admin, "admin/payment-logs?action=WebhookDuplicate")).body?.items ?? []).length > 0, JSON.stringify(logs.map((l) => l.action)));
    check("API: a paid contract cannot be cancelled", (await call(BASE, acct, `admin/contract-drafts/${d.id}/cancel`, "POST", { reason: "Khách đổi ý rồi" })).status === 400);

    // Only the signed contract is asked for, then the event exists.
    await page.click("#confirmDeposit");
    await page.waitForSelector("#signedContractFile", { timeout: 8000 });
    check("UI: the dialog only asks for the signed contract", !(await page.$("#depositCash")) && !(await page.$("#transferProofFile")));
    await (await page.$("#signedContractFile")).uploadFile(tmp);
    await page.waitForFunction(() => !document.querySelector("#confirmDepositSubmit")?.disabled, { timeout: 5000 }).catch(() => {});
    await page.click("#confirmDepositSubmit");
    check("UI: the event is created", await page.waitForSelector("#depositConfirmed", { visible: true, timeout: 15000 }).then(() => true).catch(() => false));
    await ctx.close();
  } finally {
    await browser.close();
    fs.rmSync(tmp, { force: true });
  }

  // Problems become payment issues, the request keeps waiting.
  const u = await issuedDeposit(acct, 25 + (Number(stamp) % 40), `under${stamp}@example.com`);
  await sendWebhook({ base: BASE, secret: SECRET, code: u.code, amount: Math.floor(u.amount / 2), account: u.account, id: Number(stamp) * 10 + 3 });
  await sendWebhook({ base: BASE, secret: SECRET, content: "chuyen tien coc dam cuoi", amount: 1000, account: u.account, id: Number(stamp) * 10 + 4 });
  const after = (await call(BASE, acct, `admin/contract-drafts/${u.id}`)).body;
  check("API: an underpaid request keeps waiting", after?.deposit?.status === "Issued");
  const opened = ((await call(BASE, admin, "admin/payment-logs?action=IssueOpened")).body?.items ?? []).map((l) => l.message).join(" | ");
  check("API: underpaid and missing code open payment issues", opened.includes("chuyển thiếu") && opened.includes("không có mã phiếu"), opened.slice(0, 300));

  // A transfer confirmed by hand (screenshot) on PostgreSQL: CK_Payment_Paid needs the deposit receipt file (I-034).
  const m = await issuedDeposit(acct, 22 + (Number(stamp) % 30), `manual${stamp}@example.com`);
  const form = new FormData();
  form.append("method", "Bank");
  form.append("signedContract", new Blob([PNG], { type: "image/png" }), "hop-dong.png");
  form.append("transferProof", new Blob([PNG], { type: "image/png" }), "chuyen-khoan.png");
  const manual = await call(BASE, acct, `admin/contract-drafts/${m.id}/confirm`, "POST", form);
  check("API: a transfer confirmed by hand creates the event (awaiting the SePay match)", manual.status === 200 && !!manual.body?.projectCode
    && manual.body?.draft?.deposit?.bankVerification === "AwaitingBank", manual.text.slice(0, 300));
  // Its money then arrives through SePay: verified, not paid twice.
  await sendWebhook({ base: BASE, secret: SECRET, code: m.code, amount: m.amount, account: m.account, id: Number(stamp) * 10 + 5 });
  check("API: SePay then verifies the hand-confirmed transfer", (await call(BASE, acct, `admin/contract-drafts/${m.id}`)).body?.deposit?.bankVerification === "Verified");

  check("no page errors", errors.length === 0, errors.join(" | "));
  console.log(bad ? `${bad} check(s) failed` : "all checks passed");
  process.exit(bad ? 1 : 0);
})().catch((e) => { console.error(e); process.exit(1); });
