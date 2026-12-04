// Super Admin and the accountant (Admin) split, the receiving bank account and the payment log.
// Runs against the React build served by an API with the development seed (admin@test.local / manager@test.local, password in TEST_PW) and
// Wpsm__SuperAdminEmail=admin@test.local, on a throwaway PostgreSQL database.
// Covers: the first Super Admin from configuration; a Super Admin creates an accountant; what the accountant and a Manager may not call;
// changing the receiving account (logged, history kept); refusals (self demotion, self lock, wrong bank); the menus and route guards in the
// browser; the account form with the Super Admin option; the payment log screen and its details.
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
// The top bar renders after the session is restored: wait for its first item before reading it.
const navText = async (page) => {
  await page.waitForFunction(() => document.querySelector('nav[aria-label="Điều hướng chính"]')?.innerText.includes("Tổng quan"), { timeout: 10000 }).catch(() => {});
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
  // The first Super Admin comes from Wpsm__SuperAdminEmail.
  const superLogin = await signInApi("admin@test.local");
  const manager = (await signInApi("manager@test.local"))?.accessToken;
  const sup = superLogin?.accessToken;
  check("admin@test.local was promoted to Super Admin at start-up", superLogin?.user?.isSuperAdmin === true && superLogin?.user?.role === "Admin",
    JSON.stringify(superLogin?.user));

  // The Super Admin creates an accountant (Admin) account; in Development without SMTP the temporary password comes back.
  const email = `ketoan${stamp}@test.local`;
  const created = await api(sup, "admin/accounts", "POST", { fullName: `Kế toán ${stamp}`, email, phone: null, role: "Admin" });
  check("Super Admin creates an accountant account", created.status === 201 && created.body?.account?.roleOption === "Admin", created.text);
  const temp = created.body?.temporaryPassword;
  const first = await signInApi(email, temp);
  const changed = await api(first?.accessToken, "auth/change-password", "POST", { currentPassword: temp, newPassword: PW, confirmPassword: PW });
  check("the accountant sets a password", changed.status === 200, changed.text);
  const accountantLogin = await signInApi(email);
  const accountant = accountantLogin?.accessToken;
  check("the accountant is an Admin without Super Admin", accountantLogin?.user?.role === "Admin" && accountantLogin?.user?.isSuperAdmin === false);

  // What the accountant may and may not do.
  check("API: the accountant cannot list accounts (403)", (await api(accountant, "admin/accounts")).status === 403);
  check("API: the accountant cannot create an account (403)",
    (await api(accountant, "admin/accounts", "POST", { fullName: "X", email: `x${stamp}@test.local`, role: "Manager" })).status === 403);
  check("API: the accountant cannot read the system audit log (403)", (await api(accountant, "admin/audit-logs")).status === 403);
  check("API: the accountant cannot change the receiving account (403)",
    (await api(accountant, "admin/payment-account", "PUT", { bankBin: "970422", accountNumber: "0123456789", accountHolder: "A B" })).status === 403);
  check("API: the accountant still has the Admin screens (dashboard, payment log, receiving account)",
    (await api(accountant, "admin/dashboard")).status === 200 && (await api(accountant, "admin/payment-logs")).status === 200
    && (await api(accountant, "admin/payment-accounts")).status === 200);
  check("API: a Manager cannot read the payment log (403)", (await api(manager, "admin/payment-logs")).status === 403);
  check("API: the Super Admin keeps every Admin screen", (await api(sup, "admin/dashboard")).status === 200 && (await api(sup, "admin/audit-logs")).status === 200);

  // Refusals on the Super Admin itself.
  const superId = (await api(sup, "admin/accounts")).body?.find((a) => a.email === "admin@test.local")?.id;
  const selfDemote = await api(sup, `admin/accounts/${superId}`, "PUT", { fullName: "Admin", email: "admin@test.local", phone: null, role: "Admin" });
  check("API: a Super Admin cannot remove their own Super Admin right", selfDemote.status === 400, selfDemote.text);
  check("API: a Super Admin cannot lock themselves", (await api(sup, `admin/accounts/${superId}/status`, "POST", { active: false })).status === 400);

  // Receiving account via the API (refusals); the UI sets the real one below.
  const wrongBank = await api(sup, "admin/payment-account", "PUT", { bankBin: "123456", accountNumber: "0123456789", accountHolder: "A B" });
  check("API: a bank outside the list is refused", wrongBank.status === 400 && /ngân hàng/i.test(wrongBank.body?.message ?? ""), wrongBank.text);
  const before = (await api(sup, "admin/payment-accounts")).body;
  check("API: the bank list is served with the account", (before?.banks ?? []).some((b) => b.bin === "970436" && b.shortName === "Vietcombank"));

  const errors = [];
  const browser = await puppeteer.launch({ executablePath: "C:/Program Files/Google/Chrome/Application/chrome.exe", headless: true });
  try {
    // Super Admin: menu, label, receiving account form.
    const s = await signIn(browser, "admin@test.local", errors);
    const nav = await navText(s.page);
    check("UI: the Super Admin menu has the Payment and System groups", nav.includes("Thanh toán") && nav.includes("Hệ thống"), nav);
    const system = await groupItems(s.page, "Hệ thống");
    check("UI: the System group holds Accounts and System log", system.includes("Tài khoản") && system.includes("Nhật ký hệ thống"), JSON.stringify(system));
    const payments = await groupItems(s.page, "Thanh toán");
    check("UI: the Payment group holds Payment log and Receiving account", payments.includes("Nhật ký thanh toán") && payments.includes("Tài khoản nhận tiền"), JSON.stringify(payments));
    check("UI: the menu items do not overlap", await s.page.$$eval('nav[aria-label="Điều hướng chính"] > *', (els) => {
      const r = els.map((e) => e.getBoundingClientRect());
      return r.every((b, i) => i === 0 || b.left >= r[i - 1].right - 1);
    }));
    check("UI: the Super Admin is labelled \"Super Admin\"", await s.page.$eval('button[aria-label="Tài khoản"]', (b) => b.innerText).then((t) => t.includes("Super Admin")).catch(() => false));

    await s.page.goto(`${BASE}/admin/payment-account`, { waitUntil: "networkidle2" });
    await s.page.waitForSelector("#paymentBank", { visible: true, timeout: 10000 });
    const number = `9${stamp}123`;
    await pickOption(s.page, "#paymentBank", "Vietcombank");
    await s.page.type("#paymentAccountNumber", number);
    await s.page.type("#paymentAccountHolder", "Công ty TNHH Tiệc cưới Đông Á");
    await s.page.click("#paymentAccountSave");
    await dialogShown(s.page);
    await s.page.type("#paymentAccountRetype", `${number}0`);
    check("UI: confirmation stays disabled until the number is typed again correctly", await s.page.$eval("#paymentAccountConfirm", (b) => b.disabled));
    await s.page.keyboard.press("Backspace");
    await s.page.click("#paymentAccountConfirm");
    check("UI: the dialog closes after saving", await dialogGone(s.page));
    check("UI: the new account is shown as in use",
      await s.page.waitForFunction((n) => document.querySelector("#activePaymentAccount")?.innerText.includes(n), { timeout: 8000 }, number).then(() => true).catch(() => false));
    const after = (await api(sup, "admin/payment-accounts")).body;
    check("API: holder stored upper case without diacritics", after?.active?.accountHolder === "CONG TY TNHH TIEC CUOI DONG A", JSON.stringify(after?.active));
    check("API: the previous account (if any) moved to the history",
      !before?.active || after?.history?.some((h) => h.paymentAccountId === before.active.paymentAccountId && h.retiredByName));

    // Payment log screen.
    await s.page.goto(`${BASE}/admin/payment-logs?search=${number.slice(-4)}`, { waitUntil: "networkidle2" });
    check("UI: the payment log lists the account change", await waitText(s.page, "Đổi tài khoản nhận tiền") || await waitText(s.page, "Đặt tài khoản nhận tiền"));
    await s.page.click("#paymentLogTable tbody tr[data-log]");
    check("UI: the details show old/new values, the IP and who did it",
      await s.page.waitForFunction((n) => {
        const d = document.querySelector("#paymentLogDetail");
        return d && d.innerText.includes(n) && d.innerText.includes("Super Admin") && d.innerText.includes("Địa chỉ IP");
      }, { timeout: 8000 }, number).then(() => true).catch(() => false));
    const logs = (await api(accountant, `admin/payment-logs?action=BankAccountChanged`)).body;
    check("API: the accountant reads the same log line", logs?.items?.some((l) => l.message.includes(number.slice(-4)) && l.actorRole === "SuperAdmin"), JSON.stringify(logs?.items?.[0]));

    // Accounts screen: the role options include Super Admin.
    await s.page.goto(`${BASE}/admin/accounts`, { waitUntil: "networkidle2" });
    await click(s.page, '//button[contains(normalize-space(.), "Thêm tài khoản")]');
    await dialogShown(s.page);
    await s.page.click("#accountRole");
    const options = await s.page.waitForSelector('li[role="option"]', { visible: true }).then(() =>
      s.page.$$eval('li[role="option"]', (li) => li.map((x) => x.innerText.trim())));
    check("UI: the account form offers Quản lý vận hành, Kế toán and Super Admin", ["Quản lý vận hành", "Kế toán", "Super Admin"].every((t) => options.includes(t)), JSON.stringify(options));
    await s.page.keyboard.press("Escape");
    await s.ctx.close();

    // Accountant: no account or system log screens, read-only receiving account.
    const a = await signIn(browser, email, errors);
    const accNav = await navText(a.page);
    check("UI: the accountant menu has the Payment group but not the System group", accNav.includes("Thanh toán") && !accNav.includes("Hệ thống"), accNav);
    check("UI: the accountant is labelled \"Kế toán\"", await a.page.$eval('button[aria-label="Tài khoản"]', (b) => b.innerText).then((t) => t.includes("Kế toán")).catch(() => false));
    await a.page.goto(`${BASE}/admin/accounts`, { waitUntil: "networkidle2" });
    check("UI: the accountant opening the accounts URL lands on 403", await a.page.waitForFunction(() => location.pathname === "/403", { timeout: 8000 }).then(() => true).catch(() => false));
    await a.page.goto(`${BASE}/admin/audit-logs`, { waitUntil: "networkidle2" });
    check("UI: the accountant opening the system log URL lands on 403", await a.page.waitForFunction(() => location.pathname === "/403", { timeout: 8000 }).then(() => true).catch(() => false));
    await a.page.goto(`${BASE}/admin/payment-account`, { waitUntil: "networkidle2" });
    check("UI: the accountant sees the account but no form", await waitText(a.page, "Chỉ Super Admin được đổi tài khoản nhận tiền.") && !(await a.page.$("#paymentAccountSave")));
    await a.ctx.close();
  } finally {
    await browser.close();
  }

  // Promoting the accountant ends their sessions; their next sign-in carries the Super Admin right. Then back to accountant.
  const accountantId = (await api(sup, "admin/accounts")).body?.find((x) => x.email === email)?.id;
  const promote = await api(sup, `admin/accounts/${accountantId}`, "PUT", { fullName: `Kế toán ${stamp}`, email, phone: null, role: "SuperAdmin" });
  check("API: the Super Admin grants Super Admin to the accountant", promote.status === 200 && promote.body?.isSuperAdmin === true, promote.text);
  const relogin = await signInApi(email);
  check("API: the promoted account signs in as Super Admin", relogin?.user?.isSuperAdmin === true);
  check("API: the promoted account can now list accounts", (await api(relogin?.accessToken, "admin/accounts")).status === 200);
  const back = await api(sup, `admin/accounts/${accountantId}`, "PUT", { fullName: `Kế toán ${stamp}`, email, phone: null, role: "Admin" });
  check("API: two Super Admins: one may take the right back from the other", back.status === 200 && back.body?.isSuperAdmin === false, back.text);

  check("no page errors", errors.length === 0, errors.join(" | "));
  console.log(bad ? `${bad} check(s) failed` : "all checks passed");
  process.exit(bad ? 1 : 0);
})().catch((e) => { console.error(e); process.exit(1); });
