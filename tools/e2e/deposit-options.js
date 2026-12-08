// Three ways to pay the deposit (DEPOSIT-OPTIONS): cash at the counter, transfer at the counter, transfer from home.
// Runs on a throwaway database with the development seed (admin@test.local Admin, accountant@test.local Accountant, manager@test.local), a receiving account set by
// roles.js / sepay.js, the React build and Chrome, with Smtp empty (the temporary password is then returned on screen).
// Covers: the policy key (read, range, saved), issue refusals (unknown option, from home without the signed contract), transfer from home
// (account at once, hold for the policy days, Manager told and listed, customer sees QR and contract, other customer sees nothing, signed
// contract file only for its customer), change of the way to pay (reason, contract needed, same code, refused once paid), SePay paying a
// transfer from home creates the event by itself and the customer screen changes live; a counter transfer paid by SePay still waits for
// the accountant; the accountant screens (issue dialog, filter "Chờ khách chuyển khoản"); the policy screen.
const puppeteer = require("puppeteer-core");
const fs = require("fs");
const os = require("os");
const path = require("path");
const { saveDraft, call, PNG } = require("./lib/book");
const { sendWebhook } = require("../sepay/simulate-webhook");
const BASE = process.env.REACT_BASE || "http://localhost:5300";
const PW = process.env.TEST_PW;
const SECRET = `whsec-opt-${Date.now()}`;
let bad = 0;
const check = (name, ok, detail = "") => { if (!ok) bad++; console.log(`${ok ? "PASS" : "FAIL"} ${name} ${ok ? "" : detail}`); };
const stamp = Date.now().toString().slice(-6);
const isoIn = (days) => { const d = new Date(); d.setDate(d.getDate() + days); return d.toISOString().slice(0, 10); };
const token = async (email, password = PW) => {
  const r = await fetch(`${BASE}/api/wpsm/auth/token`, { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ email, password }) });
  return (await r.json().catch(() => ({}))).accessToken;
};
const click = async (page, xpath) => (await page.waitForSelector(`::-p-xpath(${xpath})`, { visible: true, timeout: 10000 })).click();
const waitText = (page, text, timeout = 10000) =>
  page.waitForFunction((t) => document.body.innerText.includes(t), { timeout }, text).then(() => true).catch(() => false);
const dialogShown = (page) => page.waitForFunction(() => {
  const d = document.querySelector('[role="dialog"]');
  return d && getComputedStyle(d.closest(".MuiDialog-container") ?? d).opacity === "1";
}, { timeout: 8000 }).then(() => new Promise((r) => setTimeout(r, 300)));
const photo = () => new Blob([PNG], { type: "image/png" });

let dayOffset = 30 + (Number(stamp) % 40);
async function draftFor(acct, email, name) {
  for (let tries = 0; tries < 10; tries++) {
    const day = isoIn(dayOffset++);
    const halls = (await call(BASE, acct, `halls?date=${day}`)).body ?? [];
    const hall = halls.filter((h) => h.slots.some((s) => s.available)).sort((a, b) => a.maxTables - b.maxTables)[0];
    if (!hall) continue;
    const combo = ((await call(BASE, acct, "packages")).body ?? []).find((c) => c.packageId === hall.suggestedPackageId);
    const tables = hall.minTables;
    const draft = await saveDraft(BASE, acct, {
      coupleName: name, customerEmail: email, customerPhone: "0912345678", hall: hall.name, slot: hall.slots.find((s) => s.available).slotName,
      eventDate: day, baseValue: 0, depositAmount: 0, packageId: combo.packageId, tableCount: tables,
      items: combo.items.map((i) => ({ catalogItemId: i.catalogItemId, description: i.name, quantity: i.perTable ? i.quantity * tables : i.quantity, unitPrice: i.unitPrice })),
    });
    if (draft.status === 201) return draft.id;
  }
  throw new Error("no free slot for a draft");
}
const issue = (acct, id, option, withContract = false, note = "") => {
  const form = new FormData();
  form.append("option", option);
  if (withContract) form.append("signedContract", photo(), "hop-dong-da-ky.png");
  if (note) form.append("note", note);
  return call(BASE, acct, `admin/contract-drafts/${id}/issue`, "POST", form);
};
const changeOption = (acct, id, option, reason, withContract = false) => {
  const form = new FormData();
  form.append("option", option);
  form.append("reason", reason);
  if (withContract) form.append("signedContract", photo(), "hop-dong-da-ky.png");
  return call(BASE, acct, `admin/contract-drafts/${id}/change-option`, "POST", form);
};
// A customer created with a temporary password: changes it to the test password so the UI can sign in.
async function customerToken(email, temporaryPassword) {
  const first = await token(email, temporaryPassword);
  if (!first) return null;
  await call(BASE, first, "auth/change-password", "POST", { currentPassword: temporaryPassword, newPassword: PW, confirmPassword: PW });
  return token(email);
}
const pay = (code, amount, account, id) => sendWebhook({ base: BASE, secret: SECRET, code, amount, account, id });

(async () => {
  const admin = await token("admin@test.local");
  const acct = await token("accountant@test.local");
  const manager = await token("manager@test.local");
  check("setup: admin, accountant and manager sign in", !!admin && !!acct && !!manager);
  const saved = await call(BASE, admin, "admin/sepay-connection", "PUT", { webhookSecret: SECRET });
  check("setup: webhook secret saved", saved.status === 200, saved.text.slice(0, 200));

  // Policy key.
  const policy = (await call(BASE, admin, "policies")).body;
  check("API: the policy has the deposit transfer days (default 3)", policy?.depositTransferDays === 3, JSON.stringify(policy));
  const base = { depositRatio: policy.depositRatio, maxDecreaseRatio: policy.maxDecreaseRatio, bookingMinDays: policy.bookingMinDays, bookingMaxDays: policy.bookingMaxDays,
    lockDays: policy.lockDays, supplierDeadlineDays: policy.supplierDeadlineDays, settlementDueDays: policy.settlementDueDays, hotline: policy.hotline };
  const tooMany = await call(BASE, admin, "policies", "PUT", { ...base, depositTransferDays: 31 });
  check("API: 31 transfer days are refused", tooMany.status === 400 && /1 đến 30/.test(tooMany.body?.message ?? ""), tooMany.text);
  const four = await call(BASE, admin, "policies", "PUT", { ...base, depositTransferDays: 4 });
  check("API: the Admin sets 4 transfer days", four.status === 200 && four.body?.depositTransferDays === 4, four.text.slice(0, 200));
  const managerPolicy = await call(BASE, manager, "policies", "PUT", { ...base, depositTransferDays: 9 });
  check("API: a Manager cannot change the policy (403)", managerPolicy.status === 403);

  // Issue refusals.
  const homeEmail = `nha${stamp}@example.com`;
  const homeId = await draftFor(acct, homeEmail, `Khách Về Nhà ${stamp}`);
  check("API: an unknown way to pay is refused", (await issue(acct, homeId, "Bitcoin")).status === 400);
  const noContract = await issue(acct, homeId, "LaterTransfer");
  check("API: transfer from home without the signed contract is refused", noContract.status === 400 && /ảnh hợp đồng/.test(noContract.body?.message ?? ""), noContract.text);
  check("API: no account was created by the refusal", !((await call(BASE, admin, "admin/accounts")).body ?? []).some((a) => a.email === homeEmail));

  // Transfer from home.
  const before = Date.now();
  const home = await issue(acct, homeId, "LaterTransfer", true, "Khách về nhà chuyển");
  const homeDeposit = home.body?.draft?.deposit;
  check("API: transfer from home issues, creates the account and returns the temporary password (no Smtp)",
    home.status === 200 && home.body?.newCustomerAccount === true && !!home.body?.temporaryPassword && home.body?.draft?.summary?.paymentOption === "LaterTransfer"
    && home.body?.draft?.summary?.customerAccountEmail === homeEmail, home.text.slice(0, 300));
  const holdMs = new Date(homeDeposit?.holdUntil) - before;
  check("API: the hall is held for the policy's 4 days", Math.abs(holdMs - 4 * 86400000) < 120000, `${holdMs / 86400000} days`);
  check("API: the signed contract is stored at issue", (home.body?.draft?.evidence ?? []).some((e) => e.kind === "SignedContract"));
  check("API: still no event", !home.body?.draft?.summary?.projectCode);
  const pending = (await call(BASE, manager, "manager/pending-contracts")).body ?? [];
  check("API: the Manager sees the contract awaiting the deposit", pending.some((p) => p.id === homeId && p.paymentOption === "LaterTransfer"), JSON.stringify(pending).slice(0, 200));
  const managerNotes = (await call(BASE, manager, "notifications")).body;
  check("API: the Manager is told at once", JSON.stringify(managerNotes ?? "").includes(`Khách Về Nhà ${stamp}`));
  check("API: the accountant cannot read the Manager list (403)", (await call(BASE, acct, "manager/pending-contracts")).status === 403);

  const customer = await customerToken(homeEmail, home.body?.temporaryPassword);
  check("setup: the new customer signs in and sets a password", !!customer);
  const mine = (await call(BASE, customer, "customer/contracts")).body ?? [];
  const c = mine.find((x) => x.id === homeId);
  check("API: the customer sees the contract, the QR and the code", c?.status === "Issued" && c?.deposit?.code === homeDeposit?.code && /qr\.sepay\.vn/.test(c?.deposit?.qrUrl ?? "")
    && c?.items?.length > 0 && !!c?.hotline, JSON.stringify(c).slice(0, 300));
  const signedFile = c?.evidence?.find((e) => e.kind === "SignedContract");
  check("API: the customer opens the signed contract", (await call(BASE, customer, `files/${signedFile?.fileId}`)).status === 200);
  check("API: the dashboard of a customer without an event is empty (404), not an error", (await call(BASE, customer, "customer/dashboard")).status === 404);

  // Another customer sees nothing of it.
  const otherEmail = `khac${stamp}@example.com`;
  const otherId = await draftFor(acct, otherEmail, `Khách Khác ${stamp}`);
  const other = await issue(acct, otherId, "LaterTransfer", true);
  const otherCustomer = await customerToken(otherEmail, other.body?.temporaryPassword);
  check("API: another customer only sees their own contract (GBR-12)",
    ((await call(BASE, otherCustomer, "customer/contracts")).body ?? []).every((x) => x.id === otherId));
  check("API: another customer cannot open the signed contract (404)", (await call(BASE, otherCustomer, `files/${signedFile?.fileId}`)).status === 404);
  check("API: the accountant opens the signed contract before the event exists", (await call(BASE, acct, `files/${signedFile?.fileId}`)).status === 200);

  // Change of the way to pay.
  const counterId = await draftFor(acct, `quay${stamp}@example.com`, `Khách Tại Quầy ${stamp}`);
  const counter = await issue(acct, counterId, "Cash");
  const counterCode = counter.body?.draft?.deposit?.code;
  check("API: cash at the counter holds until the end of the day, no account",
    counter.status === 200 && counter.body?.newCustomerAccount === false && new Date(counter.body?.draft?.deposit?.holdUntil) <= new Date(Date.now() + 86400000), counter.text.slice(0, 200));
  check("API: changing without a reason is refused", (await changeOption(acct, counterId, "CounterTransfer", "x")).status === 400);
  check("API: changing to the same way is refused", (await changeOption(acct, counterId, "Cash", "Bấm nhầm lựa chọn")).status === 400);
  check("API: changing to transfer from home without the contract is refused", (await changeOption(acct, counterId, "LaterTransfer", "Khách về nhà chuyển")).status === 400);
  const toCounter = await changeOption(acct, counterId, "CounterTransfer", "Bấm nhầm lựa chọn tiền mặt");
  check("API: cash → counter transfer keeps the code", toCounter.status === 200 && toCounter.body?.draft?.deposit?.code === counterCode
    && toCounter.body?.draft?.summary?.paymentOption === "CounterTransfer", toCounter.text.slice(0, 200));
  const log = ((await call(BASE, admin, "admin/payment-logs?action=OptionChanged")).body?.items ?? [])[0];
  check("API: the change is logged with its reason", /Bấm nhầm lựa chọn tiền mặt/.test(log?.message ?? ""), JSON.stringify(log).slice(0, 200));

  // SePay pays the counter transfer: the accountant still uploads the contract; the way to pay can no longer change.
  const account = counter.body?.draft?.deposit?.accountNumber;
  const paidCounter = await pay(counterCode, counter.body?.draft?.deposit?.amount, account, Number(stamp) * 100 + 1);
  check("setup: the counter transfer is reported by SePay", paidCounter.status === 200);
  const afterCounter = (await call(BASE, acct, `admin/contract-drafts/${counterId}`)).body;
  check("API: a counter transfer paid by SePay waits for the accountant (no event yet)", afterCounter?.deposit?.status === "Paid" && !afterCounter?.summary?.projectCode);
  check("API: the way to pay cannot change once the money arrived", (await changeOption(acct, counterId, "LaterTransfer", "Đổi sau khi tiền về", true)).status === 400);

  const errors = [];
  const browser = await puppeteer.launch({ executablePath: "C:/Program Files/Google/Chrome/Application/chrome.exe", headless: true });
  const tmp = path.join(os.tmpdir(), `hop-dong-opt-${stamp}.png`);
  fs.writeFileSync(tmp, PNG);
  const signInUi = async (email) => {
    const ctx = await browser.createBrowserContext();
    const page = await ctx.newPage();
    await page.setViewport({ width: 1500, height: 1000 });
    page.on("pageerror", (e) => errors.push(e.message));
    await page.goto(`${BASE}/login`, { waitUntil: "networkidle2" });
    await page.type("#email", email);
    await page.type("#password", PW);
    await click(page, '//button[normalize-space(.)="Đăng nhập"]');
    await page.waitForFunction(() => location.pathname !== "/login", { timeout: 10000 }).catch(() => {});
    return page;
  };
  try {
    // Customer screen: QR, then the money arrives and the screen changes by itself (no reload).
    const cp = await signInUi(homeEmail);
    await cp.goto(`${BASE}/customer/contracts`, { waitUntil: "networkidle2" });
    check("UI customer: the contract awaiting the deposit shows the SePay QR and the code",
      !!(await cp.waitForSelector('[data-field="customerQr"]', { timeout: 10000 }).catch(() => null)) && await waitText(cp, homeDeposit.code));
    await cp.goto(`${BASE}/customer/overview`, { waitUntil: "networkidle2" });
    check("UI customer: the overview without an event points to the contracts", !!(await cp.waitForSelector("#noEventYet", { timeout: 8000 }).catch(() => null)));
    await cp.goto(`${BASE}/customer/contracts`, { waitUntil: "networkidle2" });
    await new Promise((r) => setTimeout(r, 1500)); // SignalR connected
    const paidHome = await pay(homeDeposit.code, homeDeposit.amount, homeDeposit.accountNumber, Number(stamp) * 100 + 2);
    check("setup: the transfer from home is reported by SePay", paidHome.status === 200);
    check("UI customer: the screen shows the event created without reloading", await waitText(cp, "Đã cọc, sự kiện đã tạo", 15000));
    const converted = (await call(BASE, acct, `admin/contract-drafts/${homeId}`)).body;
    check("API: the event was created by itself for the chosen Manager", converted?.summary?.status === "Converted" && /^WPSM-/.test(converted?.summary?.projectCode ?? ""),
      JSON.stringify(converted?.summary).slice(0, 200));
    check("API: the customer now has the event", (await call(BASE, customer, "customer/dashboard")).status === 200);
    check("API: the event is in the Manager's list", JSON.stringify((await call(BASE, manager, "projects")).body ?? "").includes(converted?.summary?.projectCode ?? "none"));
    check("API: no longer pending for the Manager", !((await call(BASE, manager, "manager/pending-contracts")).body ?? []).some((p) => p.id === homeId));

    // Accountant screens.
    const ap = await signInUi("accountant@test.local");
    const uiId = await draftFor(acct, `ui${stamp}@example.com`, `Khách Giao Diện ${stamp}`);
    await ap.goto(`${BASE}/accountant/contracts/${uiId}`, { waitUntil: "networkidle2" });
    if (!(await ap.waitForSelector("#issueDeposit", { visible: true, timeout: 10000 }).catch(() => null)))
      throw new Error(`no issue button on draft ${uiId} at ${ap.url()}: ${(await ap.evaluate(() => document.body.innerText)).slice(0, 400)}`);
    await ap.click("#issueDeposit");
    await dialogShown(ap);
    await ap.click("#option-LaterTransfer");
    check("UI accountant: transfer from home waits for the signed contract", await ap.$eval("#issueDepositSubmit", (b) => b.disabled));
    await (await ap.$("#issueSignedContractFile")).uploadFile(tmp);
    await ap.waitForFunction(() => !document.querySelector("#issueDepositSubmit")?.disabled, { timeout: 5000 }).catch(() => {});
    await ap.click("#issueDepositSubmit");
    check("UI accountant: issuing tells the account was created", !!(await ap.waitForSelector("#customerAccountReady", { visible: true, timeout: 15000 }).catch(() => null)));
    check("UI accountant: the way to pay is shown", await waitText(ap, "Về nhà chuyển khoản"));
    check("UI accountant: the confirm dialog knows the contract is stored", await (async () => {
      // The issue dialog fades out first: a second dialog opened during the fade is not the first [role=dialog].
      await ap.waitForFunction(() => !document.querySelector('[role="dialog"]'), { timeout: 8000 });
      await ap.click("#confirmDeposit");
      await dialogShown(ap);
      const ok = !!(await ap.$("#signedContractStored"));
      await click(ap, '//div[@role="dialog"]//button[normalize-space(.)="Hủy"]');
      return ok;
    })());
    await ap.goto(`${BASE}/accountant/contracts?status=AwaitingTransfer`, { waitUntil: "networkidle2" });
    check("UI accountant: the filter Chờ khách chuyển khoản lists it", !!(await ap.waitForSelector(`[data-draft="${uiId}"]`, { timeout: 10000 }).catch(() => null)));
    check("UI accountant: a converted contract is not in that filter", !(await ap.$(`[data-draft="${homeId}"]`)));
    // Policies belong to the Admin.
    const adm = await signInUi("admin@test.local");
    await adm.goto(`${BASE}/admin/policies`, { waitUntil: "networkidle2" });
    check("UI admin: the policy screen shows the transfer days", await adm.waitForFunction(() => document.querySelector('[data-field="deposit-transfer-days"]')?.innerText.includes("4 ngày"),
      { timeout: 8000 }).then(() => true).catch(() => false));

    // Manager dashboard card.
    const mp = await signInUi("manager@test.local");
    await mp.goto(`${BASE}/manager/dashboard`, { waitUntil: "networkidle2" });
    check("UI manager: the dashboard lists the contract awaiting the deposit", !!(await mp.waitForSelector(`[data-pending="${uiId}"]`, { timeout: 10000 }).catch(() => null)));

    check("UI: no page errors", errors.length === 0, errors.join(" | "));
  } finally {
    await browser.close();
    fs.rmSync(tmp, { force: true });
    await call(BASE, admin, "policies", "PUT", { ...base, depositTransferDays: 3 });
  }
  console.log(bad ? `${bad} check(s) failed` : "All deposit option checks passed");
  process.exit(bad ? 1 : 0);
})().catch((e) => { console.error(e); process.exit(1); });
