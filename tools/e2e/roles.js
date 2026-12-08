// Four roles: Admin (system, accounts, catalog), Accountant (contracts and money), Manager (events), Customer.
// Runs against the React build served by an API with the development seed (admin@test.local Admin, accountant@test.local Accountant,
// manager@test.local, password in TEST_PW; Wpsm__Seed__Accountant__Email set) on a throwaway PostgreSQL database.
// Covers: the role carried by each sign-in; an Admin creates an Accountant; what each role may and may not call (cross checks);
// refusals on oneself (demote, lock); the receiving account (Admin changes it, logged, the Accountant reads it); the two menus, the
// route guards both ways, the Accountant home, the account form options and the payment log screen.
const puppeteer = require("puppeteer-core");
const BASE = process.env.REACT_BASE || "http://localhost:5300";
const PW = process.env.TEST_PW;
let bad = 0;
const check = (name, ok, detail = "") => { if (!ok) bad++; console.log(`${ok ? "PASS" : "FAIL"} ${name} ${ok ? "" : detail}`); };
const stamp = Date.now().toString().slice(-6);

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
const signInApi = async (email, password = PW) => (await api(null, "auth/token", "POST", { email, password })).body;
const status = async (token, p, method = "GET", body) => (await api(token, p, method, body)).status;
const waitText = (page, text, timeout = 10000) =>
  page.waitForFunction((t) => document.body.innerText.includes(t), { timeout }, text).then(() => true).catch(() => false);
const click = async (page, xpath) => (await page.waitForSelector(`::-p-xpath(${xpath})`, { visible: true, timeout: 10000 })).click();
const dialogShown = (page) => page.waitForFunction(() => {
  const d = document.querySelector('[role="dialog"]');
  return d && getComputedStyle(d.closest(".MuiDialog-container") ?? d).opacity === "1";
}, { timeout: 8000 }).then(() => new Promise((r) => setTimeout(r, 300)));
const dialogGone = (page) => page.waitForFunction(() => !document.querySelector('[role="dialog"]'), { timeout: 8000 }).then(() => true).catch(() => false);
const pickOption = async (page, selector, text) => {
  await page.click(selector);
  await click(page, `//li[@role="option"][contains(normalize-space(.), "${text}")]`);
  await page.waitForFunction(() => !document.querySelector('li[role="option"]'), { timeout: 5000 }).catch(() => {});
};
// The top bar renders after the session is restored: wait for its items before reading it.
const navText = async (page) => {
  await page.waitForFunction(() => (document.querySelector('nav[aria-label="Điều hướng chính"]')?.innerText ?? "").trim().length > 0, { timeout: 10000 }).catch(() => {});
  return page.$eval('nav[aria-label="Điều hướng chính"]', (n) => n.innerText).catch(() => "");
};
const groupItems = async (page, group) => {
  await click(page, `//nav[@aria-label="Điều hướng chính"]//button[contains(normalize-space(.), "${group}")]`);
  await page.waitForSelector('[role="menu"] [role="menuitem"]', { visible: true, timeout: 5000 });
  const texts = await page.$$eval('[role="menu"] [role="menuitem"]', (li) => li.map((x) => x.innerText.trim()));
  await page.keyboard.press("Escape");
  await page.waitForFunction(() => !document.querySelector('[role="menu"]'), { timeout: 5000 }).catch(() => {});
  return texts;
};
const landsOn403 = (page) => page.waitForFunction(() => location.pathname === "/403", { timeout: 8000 }).then(() => true).catch(() => false);
const userLabel = (page) => page.$eval('button[aria-label="Tài khoản"]', (b) => b.innerText).catch(() => "");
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

(async () => {
  const adminLogin = await signInApi("admin@test.local");
  const accountantLogin = await signInApi("accountant@test.local");
  const managerLogin = await signInApi("manager@test.local");
  const admin = adminLogin?.accessToken, accountant = accountantLogin?.accessToken, manager = managerLogin?.accessToken;
  check("each seeded account signs in with its role", adminLogin?.user?.role === "Admin" && accountantLogin?.user?.role === "Accountant"
    && managerLogin?.user?.role === "Manager", JSON.stringify([adminLogin?.user?.role, accountantLogin?.user?.role, managerLogin?.user?.role]));
  check("the session no longer carries a Super Admin flag", adminLogin?.user && !("isSuperAdmin" in adminLogin.user), JSON.stringify(adminLogin?.user));

  // An Admin creates an Accountant; in Development without SMTP the temporary password comes back.
  const email = `ketoan${stamp}@test.local`;
  const created = await api(admin, "admin/accounts", "POST", { fullName: `Kế toán ${stamp}`, email, phone: null, role: "Accountant" });
  check("Admin creates an Accountant account", created.status === 201 && created.body?.account?.role === "Accountant", created.text);
  check("an unknown role is refused", await status(admin, "admin/accounts", "POST", { fullName: "X", email: `y${stamp}@test.local`, role: "SuperAdmin" }) === 400);
  check("a Customer cannot be created from the staff form", await status(admin, "admin/accounts", "POST", { fullName: "X", email: `z${stamp}@test.local`, role: "Customer" }) === 400);
  const temp = created.body?.temporaryPassword;
  const first = await signInApi(email, temp);
  const changed = await api(first?.accessToken, "auth/change-password", "POST", { currentPassword: temp, newPassword: PW, confirmPassword: PW });
  check("the new Accountant sets a password and signs in as Accountant", changed.status === 200 && (await signInApi(email))?.user?.role === "Accountant", changed.text);

  // Accountant: contracts and money; no system, accounts or catalog writes.
  check("Accountant: no account list (403)", await status(accountant, "admin/accounts") === 403);
  check("Accountant: no system audit log (403)", await status(accountant, "admin/audit-logs") === 403);
  check("Accountant: no Admin dashboard (403)", await status(accountant, "admin/dashboard") === 403);
  check("Accountant: no SePay connection (403)", await status(accountant, "admin/sepay-connection") === 403);
  check("Accountant: cannot change the receiving account (403)",
    await status(accountant, "admin/payment-account", "PUT", { bankBin: "970422", accountNumber: "0123456789", accountHolder: "A B" }) === 403);
  check("Accountant: cannot change the policies (403)", await status(accountant, "policies", "PUT", {}) === 403);
  check("Accountant: reads contracts, the Manager list, payment log, receiving account, events and reports",
    await status(accountant, "admin/contract-drafts") === 200 && await status(accountant, "admin/contract-drafts/managers") === 200
    && await status(accountant, "admin/payment-logs") === 200 && await status(accountant, "admin/payment-accounts") === 200
    && await status(accountant, "admin/projects") === 200 && await status(accountant, "projects") === 200
    && await status(accountant, "admin/reports") !== 403 && await status(accountant, "notifications") === 200);

  // Admin: reads contracts and money, writes none of it.
  check("Admin: reads the contracts", await status(admin, "admin/contract-drafts") === 200);
  check("Admin: cannot write a contract (403)", await status(admin, "admin/contract-drafts", "POST", {}) === 403);
  check("Admin: cannot list the Managers for a contract (403)", await status(admin, "admin/contract-drafts/managers") === 403);
  check("Admin: keeps the system screens", await status(admin, "admin/dashboard") === 200 && await status(admin, "admin/audit-logs") === 200
    && await status(admin, "admin/accounts") === 200 && await status(admin, "admin/payment-logs") === 200);

  // Manager and Customer stay out of both offices.
  check("Manager: no payment log, no contracts (403)", await status(manager, "admin/payment-logs") === 403 && await status(manager, "admin/contract-drafts") === 403);
  check("Manager: no accounts (403)", await status(manager, "admin/accounts") === 403);

  // Refusals on oneself.
  const accounts = (await api(admin, "admin/accounts")).body ?? [];
  const adminId = accounts.find((a) => a.email === "admin@test.local")?.id;
  check("an Admin cannot change their own role",
    await status(admin, `admin/accounts/${adminId}`, "PUT", { fullName: "Admin", email: "admin@test.local", phone: null, role: "Accountant" }) === 400);
  check("an Admin cannot lock themselves", await status(admin, `admin/accounts/${adminId}/status`, "POST", { active: false }) === 400);

  // Changing a role ends the sessions; the next sign-in carries the new role.
  const newId = (await api(admin, "admin/accounts")).body?.find((x) => x.email === email)?.id;
  const promoted = await api(admin, `admin/accounts/${newId}`, "PUT", { fullName: `Kế toán ${stamp}`, email, phone: null, role: "Admin" });
  check("Admin makes the Accountant an Admin", promoted.status === 200 && promoted.body?.role === "Admin", promoted.text);
  const asAdmin = await signInApi(email);
  check("the promoted account signs in as Admin and lists accounts", asAdmin?.user?.role === "Admin" && await status(asAdmin?.accessToken, "admin/accounts") === 200);
  const back = await api(asAdmin?.accessToken, `admin/accounts/${newId}`, "PUT", { fullName: `Kế toán ${stamp}`, email, phone: null, role: "Accountant" });
  check("the second Admin cannot demote themselves either", back.status === 400, back.text);
  const demoted = await api(admin, `admin/accounts/${newId}`, "PUT", { fullName: `Kế toán ${stamp}`, email, phone: null, role: "Accountant" });
  check("another Admin can take the Admin role back", demoted.status === 200 && demoted.body?.role === "Accountant", demoted.text);

  // Receiving account via the API (refusals); the UI sets the real one below.
  const wrongBank = await api(admin, "admin/payment-account", "PUT", { bankBin: "123456", accountNumber: "0123456789", accountHolder: "A B" });
  check("a bank outside the list is refused", wrongBank.status === 400 && /ngân hàng/i.test(wrongBank.body?.message ?? ""), wrongBank.text);
  const before = (await api(admin, "admin/payment-accounts")).body;
  check("the bank list is served with the account", (before?.banks ?? []).some((b) => b.bin === "970436" && b.shortName === "Vietcombank"));

  const errors = [];
  const browser = await puppeteer.launch({ executablePath: "C:/Program Files/Google/Chrome/Application/chrome.exe", headless: true });
  try {
    // Admin: menu, label, receiving account form, account form, no Lập hợp đồng.
    const s = await signIn(browser, "admin@test.local", errors);
    const nav = await navText(s.page);
    check("UI Admin: the menu has the Payment and System groups", nav.includes("Thanh toán") && nav.includes("Hệ thống"), nav);
    const system = await groupItems(s.page, "Hệ thống");
    check("UI Admin: System holds Accounts and System log", system.includes("Tài khoản") && system.includes("Nhật ký hệ thống"), JSON.stringify(system));
    check("UI Admin: the menu items do not overlap", await s.page.$$eval('nav[aria-label="Điều hướng chính"] > *', (els) => {
      const r = els.map((e) => e.getBoundingClientRect());
      return r.every((b, i) => i === 0 || b.left >= r[i - 1].right - 1);
    }));
    check("UI Admin: labelled \"Admin\"", (await userLabel(s.page)).includes("Admin"));

    await s.page.goto(`${BASE}/admin/payment-account`, { waitUntil: "networkidle2" });
    await s.page.waitForSelector("#paymentBank", { visible: true, timeout: 10000 });
    const number = `9${stamp}123`;
    await pickOption(s.page, "#paymentBank", "Vietcombank");
    await s.page.type("#paymentAccountNumber", number);
    await s.page.type("#paymentAccountHolder", "Công ty TNHH Tiệc cưới Đông Á");
    await s.page.click("#paymentAccountSave");
    await dialogShown(s.page);
    await s.page.type("#paymentAccountRetype", `${number}0`);
    check("UI Admin: confirmation stays disabled until the number is typed again correctly", await s.page.$eval("#paymentAccountConfirm", (b) => b.disabled));
    await s.page.keyboard.press("Backspace");
    await s.page.click("#paymentAccountConfirm");
    check("UI Admin: the dialog closes after saving", await dialogGone(s.page));
    check("UI Admin: the new account is shown as in use",
      await s.page.waitForFunction((n) => document.querySelector("#activePaymentAccount")?.innerText.includes(n), { timeout: 8000 }, number).then(() => true).catch(() => false));
    const after = (await api(admin, "admin/payment-accounts")).body;
    check("holder stored upper case without diacritics", after?.active?.accountHolder === "CONG TY TNHH TIEC CUOI DONG A", JSON.stringify(after?.active));
    check("the previous account (if any) moved to the history",
      !before?.active || after?.history?.some((h) => h.paymentAccountId === before.active.paymentAccountId && h.retiredByName));

    await s.page.goto(`${BASE}/admin/payment-logs?search=${number.slice(-4)}`, { waitUntil: "networkidle2" });
    check("UI Admin: the payment log lists the account change", await waitText(s.page, "Đổi tài khoản nhận tiền") || await waitText(s.page, "Đặt tài khoản nhận tiền"));
    await s.page.click("#paymentLogTable tbody tr[data-log]");
    check("UI Admin: the details show the new value, the role and the IP",
      await s.page.waitForFunction((n) => {
        const d = document.querySelector("#paymentLogDetail");
        return d && d.innerText.includes(n) && d.innerText.includes("Admin") && d.innerText.includes("Địa chỉ IP");
      }, { timeout: 8000 }, number).then(() => true).catch(() => false));
    const logs = (await api(accountant, "admin/payment-logs?action=BankAccountChanged")).body;
    check("the Accountant reads the same log line, done by an Admin", logs?.items?.some((l) => l.message.includes(number.slice(-4)) && l.actorRole === "Admin"), JSON.stringify(logs?.items?.[0]));

    await s.page.goto(`${BASE}/admin/contracts`, { waitUntil: "networkidle2" });
    check("UI Admin: the contract list opens without Lập hợp đồng", await waitText(s.page, "Hợp đồng") && !(await s.page.$("#newContract")));
    await s.page.goto(`${BASE}/admin/contracts/new`, { waitUntil: "networkidle2" });
    check("UI Admin: there is no contract editor under /admin", !(await s.page.waitForSelector("#customerPhone", { timeout: 3000 }).catch(() => null)));
    await s.page.goto(`${BASE}/accountant/contracts`, { waitUntil: "networkidle2" });
    check("UI Admin: the Accountant area lands on 403", await landsOn403(s.page));

    await s.page.goto(`${BASE}/admin/accounts`, { waitUntil: "networkidle2" });
    await click(s.page, '//button[contains(normalize-space(.), "Thêm tài khoản")]');
    await dialogShown(s.page);
    await s.page.click("#accountRole");
    const options = await s.page.waitForSelector('li[role="option"]', { visible: true }).then(() =>
      s.page.$$eval('li[role="option"]', (li) => li.map((x) => x.innerText.trim())));
    check("UI Admin: the account form offers Quản lý vận hành, Kế toán and Admin only",
      options.length === 3 && ["Quản lý vận hành", "Kế toán", "Admin"].every((t) => options.includes(t)), JSON.stringify(options));
    await s.page.keyboard.press("Escape");
    await s.ctx.close();

    // Accountant: own area, contracts first, read-only receiving account, no Admin screens.
    const a = await signIn(browser, "accountant@test.local", errors);
    check("UI Accountant: signing in opens the contract list", await a.page.waitForFunction(() => location.pathname === "/accountant/contracts", { timeout: 10000 }).then(() => true).catch(() => false), a.page.url());
    const accNav = await navText(a.page);
    check("UI Accountant: the menu has Hợp đồng, Sự kiện, Báo cáo, Thanh toán and no Hệ thống",
      ["Hợp đồng", "Sự kiện", "Báo cáo", "Thanh toán"].every((t) => accNav.includes(t)) && !accNav.includes("Hệ thống"), accNav);
    check("UI Accountant: labelled \"Kế toán\"", (await userLabel(a.page)).includes("Kế toán"));
    check("UI Accountant: Lập hợp đồng is offered", !!(await a.page.waitForSelector("#newContract", { visible: true, timeout: 8000 }).catch(() => null)));
    await a.page.goto(`${BASE}/accountant/projects`, { waitUntil: "networkidle2" });
    check("UI Accountant: the event list opens in the Accountant area", a.page.url().includes("/accountant/projects") && !(await landsOn403(a.page)));
    // Report tabs must stay under /accountant (they used to point at /admin/reports/... and landed on 403).
    for (const [tab, path] of [["Công suất sảnh", "/accountant/reports/hall-utilization"], ["Doanh thu thuần", "/accountant/reports/net-revenue"],
      ["Phát sinh & sự kiện", "/accountant/reports/addons"], ["Tổng hợp", "/accountant/reports"]]) {
      if (!a.page.url().includes("/accountant/reports")) await a.page.goto(`${BASE}/accountant/reports`, { waitUntil: "networkidle2" });
      await (await a.page.waitForSelector(`::-p-xpath(//*[@role="tab"][normalize-space(.)="${tab}"])`, { visible: true, timeout: 10000 })).click();
      const opened = await a.page.waitForFunction((p) => location.pathname === p, { timeout: 8000 }, path).then(() => true).catch(() => false);
      check(`UI Accountant: report tab "${tab}" opens ${path}`, opened, a.page.url());
    }
    await a.page.goto(`${BASE}/accountant/payment-account`, { waitUntil: "networkidle2" });
    check("UI Accountant: sees the account but no form", await waitText(a.page, "Chỉ Admin được đổi tài khoản nhận tiền.") && !(await a.page.$("#paymentAccountSave")));
    for (const p of ["admin/accounts", "admin/audit-logs", "admin/contracts", "admin/policies"]) {
      await a.page.goto(`${BASE}/${p}`, { waitUntil: "networkidle2" });
      check(`UI Accountant: /${p} lands on 403`, await landsOn403(a.page));
    }
    await a.ctx.close();

    // Manager: neither office.
    const m = await signIn(browser, "manager@test.local", errors);
    for (const p of ["admin/contracts", "accountant/contracts"]) {
      await m.page.goto(`${BASE}/${p}`, { waitUntil: "networkidle2" });
      check(`UI Manager: /${p} lands on 403`, await landsOn403(m.page));
    }
    await m.ctx.close();
  } finally {
    await browser.close();
  }

  check("no page errors", errors.length === 0, errors.join(" | "));
  console.log(bad ? `${bad} check(s) failed` : "all checks passed");
  process.exit(bad ? 1 : 0);
})().catch((e) => { console.error(e); process.exit(1); });
