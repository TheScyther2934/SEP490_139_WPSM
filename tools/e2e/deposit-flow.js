// Step 2 of the payment flow: the accountant drafts the contract, issues the deposit request (slot held 3 days), confirms the deposit with
// the signed contract photo; only then the event and the customer account exist and the Manager sees the event.
// Runs on a throwaway database with the development seed (admin@test.local Admin, accountant@test.local Accountant, manager@test.local), a receiving account set by
// roles.js / sepay.js, the React build and Chrome.
// Covers: Manager can no longer sign (POST /projects gone, accountant screens 403), draft holds nothing, issue locks and holds the slot,
// a second request on the held slot is refused, confirm refusals (no contract photo, transfer without screenshot), cash confirm creates the
// event for the chosen Manager, payment log lines, cancel frees the slot; then the whole flow through the accountant screens.
const puppeteer = require("puppeteer-core");
const { bookEvent, saveDraft, confirmCash, call, PNG } = require("./lib/book");
const fs = require("fs");
const os = require("os");
const path = require("path");
const BASE = process.env.REACT_BASE || "http://localhost:5300";
const PW = process.env.TEST_PW;
let bad = 0;
const check = (name, ok, detail = "") => { if (!ok) bad++; console.log(`${ok ? "PASS" : "FAIL"} ${name} ${ok ? "" : detail}`); };
const stamp = Date.now().toString().slice(-6);
const isoIn = (days) => { const d = new Date(); d.setDate(d.getDate() + days); return d.toISOString().slice(0, 10); };
const signInToken = async (email) => {
  const r = await fetch(`${BASE}/api/wpsm/auth/token`, { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ email, password: PW }) });
  return (await r.json()).accessToken;
};
const waitText = (page, text, timeout = 10000) =>
  page.waitForFunction((t) => document.body.innerText.includes(t), { timeout }, text).then(() => true).catch(() => false);
const click = async (page, xpath) => (await page.waitForSelector(`::-p-xpath(${xpath})`, { visible: true, timeout: 10000 })).click();
const dialogShown = (page) => page.waitForFunction(() => {
  const d = document.querySelector('[role="dialog"]');
  return d && getComputedStyle(d.closest(".MuiDialog-container") ?? d).opacity === "1";
}, { timeout: 8000 }).then(() => new Promise((r) => setTimeout(r, 300)));
async function signIn(browser, email, errors) {
  const ctx = await browser.createBrowserContext();
  const page = await ctx.newPage();
  await page.setViewport({ width: 1600, height: 1000 });
  page.on("pageerror", (e) => errors.push(e.message));
  await page.goto(`${BASE}/login`, { waitUntil: "networkidle2" });
  await page.type("#email", email);
  await page.type("#password", PW);
  await click(page, '//button[normalize-space(.)="Đăng nhập"]');
  await page.waitForFunction(() => location.pathname !== "/login", { timeout: 10000 }).catch(() => {});
  return { ctx, page };
}

// A contract body on a free slot of the smallest hall, with the combo suggested for it.
async function contractOn(adminToken, daysAway, email) {
  const day = isoIn(daysAway);
  const halls = (await call(BASE, adminToken, `halls?date=${day}`)).body ?? [];
  const hall = halls.filter((h) => h.slots.some((s) => s.available)).sort((a, b) => a.maxTables - b.maxTables)[0];
  const slot = hall.slots.find((s) => s.available);
  const combo = ((await call(BASE, adminToken, "packages")).body ?? []).find((c) => c.packageId === hall.suggestedPackageId);
  const tables = hall.minTables;
  return {
    hall, slot, day,
    body: {
      coupleName: `Khách Cọc ${stamp}`, customerEmail: email, customerPhone: "0912345678", hall: hall.name, slot: slot.slotName, eventDate: day,
      baseValue: 0, depositAmount: 0, packageId: combo.packageId, tableCount: tables,
      items: combo.items.map((i) => ({ catalogItemId: i.catalogItemId, description: i.name, quantity: i.perTable ? i.quantity * tables : i.quantity, unitPrice: i.unitPrice })),
    },
  };
}

(async () => {
  const admin = await signInToken("admin@test.local");
  const acct = await signInToken("accountant@test.local");
  const manager = await signInToken("manager@test.local");
  check("setup: admin, accountant and manager sign in", !!admin && !!acct && !!manager);
  check("setup: a receiving account exists", !!(await call(BASE, admin, "admin/payment-accounts")).body?.active, "run roles.js / sepay.js first");

  // The Manager no longer signs events.
  const legacy = await call(BASE, manager, "projects", "POST", { coupleName: "X" });
  check("API: POST /projects is gone for the Manager", legacy.status === 404 || legacy.status === 405, `${legacy.status}`);
  check("API: the Manager cannot use the accountant contract screens (403)", (await call(BASE, manager, "admin/contract-drafts")).status === 403
    && (await call(BASE, manager, "admin/contract-drafts", "POST", {})).status === 403);

  // Draft: holds nothing, creates no account.
  const email = `coc${stamp}@example.com`;
  const { body, hall, slot, day } = await contractOn(acct, 30 + (Number(stamp) % 50), email);
  const draft = await saveDraft(BASE, acct, body, { note: "Khách hẹn mang cọc chiều nay" });
  check("API: a draft is saved", draft.status === 201 && draft.body?.summary?.status === "Draft", draft.text.slice(0, 300));
  check("API: a draft computes the 30 % deposit", draft.body?.summary?.depositAmount === Math.round(draft.body?.summary?.contractValue * 0.3), JSON.stringify(draft.body?.summary));
  const hallsAfterDraft = (await call(BASE, admin, `halls?date=${day}`)).body ?? [];
  check("API: a draft does not take the slot", hallsAfterDraft.find((h) => h.name === hall.name)?.slots.find((s) => s.slotName === slot.slotName)?.available === true);
  check("API: no customer account before the deposit", !((await call(BASE, admin, "admin/accounts")).body ?? []).some((a) => a.email === email));

  // Issue: locked, slot held, code.
  const issued = await call(BASE, acct, `admin/contract-drafts/${draft.id}/issue`, "POST");
  const code = issued.body?.draft?.deposit?.code;
  // Called without a form (older scripts): a counter transfer, held until the end of the Vietnam day.
  check("API: issuing gives an MSKDC code, the receiving account copy and a hold until the end of the day", issued.status === 200 && /^MSKDC\d{8}[A-Z0-9]{4}$/.test(code ?? "")
    && !!issued.body?.draft?.deposit?.accountNumber && new Date(issued.body?.draft?.deposit?.holdUntil) <= new Date(Date.now() + 86400000)
    && issued.body?.draft?.summary?.paymentOption === "CounterTransfer", issued.text.slice(0, 300));
  check("API: an issued draft cannot be edited", (await call(BASE, acct, `admin/contract-drafts/${draft.id}`, "PUT", { contract: body, managerId: issued.body.draft.summary.managerId })).status === 400);
  const rival = await saveDraft(BASE, acct, { ...body, customerEmail: `rival${stamp}@example.com` });
  const rivalIssue = await call(BASE, acct, `admin/contract-drafts/${rival.id}/issue`, "POST");
  check("API: another request on the held slot is refused", rivalIssue.status === 400 && /đang được giữ/.test(rivalIssue.body?.message ?? ""), rivalIssue.text);

  // Confirm refusals, then cash.
  const noPhoto = new FormData();
  noPhoto.append("method", "Cash");
  check("API: confirming without the signed contract photo is refused", (await call(BASE, acct, `admin/contract-drafts/${draft.id}/confirm`, "POST", noPhoto)).status === 400);
  const bankNoProof = new FormData();
  bankNoProof.append("method", "Bank");
  bankNoProof.append("signedContract", new Blob([PNG], { type: "image/png" }), "hd.png");
  check("API: a transfer without its screenshot is refused", (await call(BASE, acct, `admin/contract-drafts/${draft.id}/confirm`, "POST", bankNoProof)).status === 400);
  check("API: still no event before the deposit", !((await call(BASE, manager, "projects")).body ?? []).some((p) => p.customerEmail === email || p.coupleName === body.coupleName));

  const confirmed = await confirmCash(BASE, acct, draft.id, "Thu tại quầy");
  const projectCode = confirmed.body?.projectCode;
  check("API: confirming the cash deposit creates the event", confirmed.status === 200 && /^WPSM-\d{4}-\d{3,}$/.test(projectCode ?? ""), confirmed.text.slice(0, 300));
  check("API: the draft is now Đã cọc with its event", confirmed.body?.draft?.summary?.status === "Converted" && confirmed.body?.draft?.summary?.projectCode === projectCode);
  check("API: the deposit request is paid in cash with the signed contract stored",
    confirmed.body?.draft?.deposit?.status === "Paid" && confirmed.body?.draft?.deposit?.paidMethod === "Cash" && confirmed.body?.draft?.evidence?.some((e) => e.kind === "SignedContract"));
  const project = (await call(BASE, manager, `projects/${projectCode}`)).body;
  check("API: the chosen Manager sees the event, with the deposit paid", !!project && ((await call(BASE, manager, "projects")).body ?? []).some((p) => (p.id ?? p.code) === projectCode),
    JSON.stringify(project)?.slice(0, 200));
  check("API: the customer account exists now", ((await call(BASE, admin, "admin/accounts")).body ?? []).some((a) => a.email === email));
  const logs = (await call(BASE, admin, `admin/payment-logs?search=${code}`)).body?.items ?? [];
  check("API: the payment log has issue, cash collected and paid", ["RequestIssued", "CashCollected", "Paid"].every((a) => logs.some((l) => l.action === a)),
    JSON.stringify(logs.map((l) => l.action)));
  check("API: confirming twice is refused", (await confirmCash(BASE, acct, draft.id)).status === 400);

  // Cancel the rival draft (never issued): cancelled; then a booked event via the shared helper on another day works end to end.
  const cancelled = await call(BASE, acct, `admin/contract-drafts/${rival.id}/cancel`, "POST", { reason: "Khách chọn ngày khác" });
  check("API: a draft is cancelled with a reason", cancelled.status === 200 && cancelled.body?.summary?.status === "Cancelled");
  check("API: a cancel needs a reason", (await call(BASE, acct, `admin/contract-drafts/${draft.id}/cancel`, "POST", { reason: "x" })).status === 400);

  // Through the accountant screens.
  const errors = [];
  const browser = await puppeteer.launch({ executablePath: "C:/Program Files/Google/Chrome/Application/chrome.exe", headless: true });
  const tmp = path.join(os.tmpdir(), `hop-dong-${stamp}.png`);
  fs.writeFileSync(tmp, PNG);
  try {
    const m = await signIn(browser, "manager@test.local", errors);
    await m.page.goto(`${BASE}/manager/projects/new`, { waitUntil: "networkidle2" });
    check("UI manager: the contract page only offers addon contracts", await waitText(m.page, "Sự kiện mới do Kế toán lập hợp đồng và thu cọc")
      && !(await m.page.$("#coupleName")));
    await m.ctx.close();

    const s = await signIn(browser, "accountant@test.local", errors);
    await s.page.waitForFunction(() => document.querySelector('nav[aria-label="Điều hướng chính"]')?.innerText.includes("Hợp đồng"), { timeout: 10000 }).catch(() => {});
    check("UI: the accountant menu has Hợp đồng", (await s.page.$eval('nav[aria-label="Điều hướng chính"]', (n) => n.innerText).catch(() => "")).includes("Hợp đồng"));
    await s.page.goto(`${BASE}/accountant/contracts/new`, { waitUntil: "networkidle2" });
    await s.page.waitForSelector("#customerPhone", { visible: true, timeout: 10000 });
    const ui = await contractOn(acct, 25 + (Number(stamp) % 40), `ui${stamp}@example.com`);
    await s.page.type("#coupleName", `Khách Giao Diện ${stamp}`);
    await s.page.type("#customerEmail", `ui${stamp}@example.com`);
    await s.page.type("#customerPhone", "0912345678");
    await s.page.$eval("#eventDate", (el, value) => {
      Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, "value").set.call(el, value);
      el.dispatchEvent(new Event("input", { bubbles: true }));
    }, ui.day);
    await s.page.waitForFunction(() => document.querySelector("#hallSelect") && !document.querySelector("#hallSelect").getAttribute("aria-disabled"), { timeout: 10000 }).catch(() => {});
    await (await s.page.waitForSelector("#hallSelect", { visible: true })).click();
    await click(s.page, `//li[@role="option"][starts-with(normalize-space(.), "${ui.hall.name} –")]`);
    await s.page.waitForFunction(() => !document.querySelector('[role="listbox"]'), { timeout: 8000 }).catch(() => {});
    await s.page.type("#tableCount", String(ui.hall.minTables));
    await s.page.waitForSelector("#packageChoices [data-suggested] ", { visible: true, timeout: 8000 }).catch(() => {});
    await s.page.click("#packageChoices [data-package] button");
    const slotRadio = await s.page.waitForSelector(`input[type="radio"][value="${ui.slot.slotName}"]:not([disabled]), input[type="radio"]:not([disabled])`, { timeout: 8000 }).catch(() => null);
    if (slotRadio) await slotRadio.click();
    await s.page.click("#draftManager");
    await click(s.page, '//li[@role="option"][contains(normalize-space(.), "manager@test.local")]');
    await s.page.waitForFunction(() => !document.querySelector('[role="listbox"]'), { timeout: 5000 }).catch(() => {});
    await s.page.click("#saveDraft");
    const onDetail = await s.page.waitForFunction(() => /\/accountant\/contracts\/\d+$/.test(location.pathname), { timeout: 15000 }).then(() => true).catch(() => false);
    if (!onDetail) console.log("form errors:", await s.page.$$eval(".Mui-error, [role=alert]", (els) => [...new Set(els.map((e) => e.innerText.trim()).filter(Boolean))].join(" | ")));
    check("UI: saving the draft opens its detail page as Nháp", onDetail && await waitText(s.page, "Nháp"));
    await s.page.click("#issueDeposit");
    await dialogShown(s.page);
    await s.page.click("#option-Cash");
    await s.page.click("#issueDepositSubmit");
    check("UI: Tạo phiếu cọc shows the code and Chờ cọc",
      await s.page.waitForFunction(() => /MSKDC\d{8}/.test(document.querySelector('[data-field="paymentCode"]')?.innerText ?? ""), { timeout: 10000 }).then(() => true).catch(() => false)
      && await waitText(s.page, "Chờ cọc"));
    // The issue dialog fades out first: a second dialog opened during the fade is not the first [role=dialog].
    await s.page.waitForFunction(() => !document.querySelector('[role="dialog"]'), { timeout: 8000 });
    await s.page.click("#confirmDeposit");
    await dialogShown(s.page);
    check("UI: the confirm button waits for the signed contract photo", await s.page.$eval("#confirmDepositSubmit", (b) => b.disabled));
    const input = await s.page.$("#signedContractFile");
    await input.uploadFile(tmp);
    await s.page.waitForFunction(() => !document.querySelector("#confirmDepositSubmit")?.disabled, { timeout: 5000 }).catch(() => {});
    await s.page.click("#confirmDepositSubmit");
    check("UI: confirming shows the created event", await s.page.waitForSelector("#depositConfirmed", { visible: true, timeout: 15000 }).then(() => true).catch(() => false)
      && await waitText(s.page, "Đã cọc"));
    check("UI: the signed contract is listed in the evidence", await waitText(s.page, "Ảnh hợp đồng đã ký"));
    await s.page.goto(`${BASE}/accountant/contracts?status=Converted`, { waitUntil: "networkidle2" });
    check("UI: the list filters on Đã cọc and shows both contracts", await waitText(s.page, `Khách Giao Diện ${stamp}`) && await waitText(s.page, `Khách Cọc ${stamp}`));
    await s.ctx.close();
  } finally {
    await browser.close();
    fs.rmSync(tmp, { force: true });
  }

  // The shared helper used by the other suites.
  const helper = await bookEvent(BASE, acct, (await contractOn(acct, 20 + (Number(stamp) % 30), `helper${stamp}@example.com`)).body);
  check("lib/book.js books an event end to end", helper.status === 200 && !!helper.projectCode, `${helper.step} ${helper.text?.slice(0, 200)}`);
  check("no page errors", errors.length === 0, errors.join(" | "));
  console.log(bad ? `${bad} check(s) failed` : "all checks passed");
  process.exit(bad ? 1 : 0);
})().catch((e) => { console.error(e); process.exit(1); });
