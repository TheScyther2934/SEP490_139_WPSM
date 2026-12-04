// SePay connection (Super Admin) and the receiving account check against the bank accounts SePay watches.
// Calls the real SePay user API (read-only) with the token in SEPAY_TOKEN; the API under test needs Payments__SecretsKey and no Sepay__ApiToken.
// Runs on a throwaway database with the development seed (admin@test.local promoted by Wpsm__SuperAdminEmail, manager@test.local), after
// super-admin.js. Never prints the token or full account numbers.
// Covers: status before/after, wrong token refused, token saved masked + listed accounts, accountant 403 and menu, unlinked account refused,
// linked account saved with the holder name from SePay and marked verified, both changes in the payment log.
const puppeteer = require("puppeteer-core");
const BASE = process.env.REACT_BASE || "http://localhost:5300";
const PW = process.env.TEST_PW;
const TOKEN = process.env.SEPAY_TOKEN;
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
const pickOption = async (page, selector, text) => {
  await page.click(selector);
  await click(page, `//li[@role="option"][contains(normalize-space(.), "${text}")]`);
  await page.waitForFunction(() => !document.querySelector('li[role="option"]'), { timeout: 5000 }).catch(() => {});
};
const dialogShown = (page) => page.waitForFunction(() => {
  const d = document.querySelector('[role="dialog"]');
  return d && getComputedStyle(d.closest(".MuiDialog-container") ?? d).opacity === "1";
}, { timeout: 8000 }).then(() => new Promise((r) => setTimeout(r, 300)));
const dialogGone = (page) => page.waitForFunction(() => !document.querySelector('[role="dialog"]'), { timeout: 8000 }).then(() => true).catch(() => false);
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
// Saves the receiving account through the form (number typed twice); returns the error toast text, or "" when the dialog closed.
async function saveAccount(page, bank, number, holder) {
  await page.goto(`${BASE}/admin/payment-account`, { waitUntil: "networkidle2" });
  await page.waitForSelector("#paymentBank", { visible: true, timeout: 10000 });
  await pickOption(page, "#paymentBank", bank);
  await page.type("#paymentAccountNumber", number);
  await page.type("#paymentAccountHolder", holder);
  await page.click("#paymentAccountSave");
  await dialogShown(page);
  await page.type("#paymentAccountRetype", number);
  await page.click("#paymentAccountConfirm");
  // Whichever comes first: the dialog closes (saved) or the error toast shows (it hides itself after 5 s).
  await page.waitForFunction(() => !document.querySelector('[role="dialog"]') || document.querySelector(".MuiSnackbar-root"), { timeout: 15000 }).catch(() => {});
  if (!(await page.$('[role="dialog"]'))) return "";
  // The API message comes back as a toast (role="alert"), while the dialog stays open.
  await page.waitForSelector(".MuiSnackbar-root", { visible: true, timeout: 8000 }).catch(() => {});
  const texts = await page.evaluate(() => [...document.querySelectorAll(".MuiSnackbar-root")].map((x) => x.innerText).join(" | "));
  if (/Đã đổi tài khoản nhận tiền/.test(texts)) return ""; // saved; the dialog was still fading out
  await page.keyboard.press("Escape");
  return texts || "(no message)";
}

(async () => {
  if (!TOKEN) { console.log("SEPAY_TOKEN is required"); process.exit(1); }
  const sup = (await signInApi("admin@test.local"))?.accessToken;
  const manager = (await signInApi("manager@test.local"))?.accessToken;

  // An accountant (created for this run).
  const email = `ketoan.sepay${stamp}@test.local`;
  const created = await api(sup, "admin/accounts", "POST", { fullName: `Kế toán SePay ${stamp}`, email, phone: null, role: "Admin" });
  const temp = created.body?.temporaryPassword;
  const first = await signInApi(email, temp);
  await api(first?.accessToken, "auth/change-password", "POST", { currentPassword: temp, newPassword: PW, confirmPassword: PW });
  const accountant = (await signInApi(email))?.accessToken;
  check("setup: an accountant exists", !!accountant, created.text);

  const before = (await api(sup, "admin/sepay-connection")).body;
  check("API: before saving, no token and encryption ready", before?.tokenSet === false && before?.tokenSource === "None" && before?.encryptionReady === true, JSON.stringify(before));
  check("API: the accountant cannot read the SePay connection (403)", (await api(accountant, "admin/sepay-connection")).status === 403);
  check("API: the accountant cannot change the SePay connection (403)", (await api(accountant, "admin/sepay-connection", "PUT", { apiToken: TOKEN })).status === 403);
  check("API: a Manager cannot read the SePay connection (403)", (await api(manager, "admin/sepay-connection")).status === 403);
  const wrong = await api(sup, "admin/sepay-connection", "PUT", { apiToken: "WRONGTOKEN0000111122223333444455556666" });
  check("API: a token SePay rejects is refused and not saved", wrong.status === 400 && /từ chối/.test(wrong.body?.message ?? "")
    && (await api(sup, "admin/sepay-connection")).body?.tokenSet === false, wrong.text);

  // An account entered before SePay is connected (what happened on the real database): saved, marked not verified.
  const direct = await fetch("https://userapi.sepay.vn/v2/bank-accounts?per_page=100", { headers: { Authorization: `Bearer ${TOKEN}` } })
    .then((r) => r.json()).catch(() => null);
  const early = direct?.data?.find((x) => String(x.active) === "1");
  const pre = early ? await api(sup, "admin/payment-account", "PUT", { bankBin: early.bank_bin, accountNumber: early.account_number, accountHolder: "Ten go tay" }) : { status: 0 };
  check("API: without a token a linked account is saved but marked not verified", pre.status === 200 && !!pre.body?.active && !pre.body.active.providerVerifiedAt,
    String(pre.text ?? "").slice(0, 200));

  const errors = [];
  const browser = await puppeteer.launch({ executablePath: "C:/Program Files/Google/Chrome/Application/chrome.exe", headless: true });
  let linked = null;
  try {
    const s = await signIn(browser, "admin@test.local", errors);
    await s.page.goto(`${BASE}/admin/payment-account`, { waitUntil: "networkidle2" });
    check("UI: without a token the receiving account page says SePay is not connected", await waitText(s.page, "Theo dõi tiền về: SePay") && await waitText(s.page, "chưa kết nối"));

    // Save the real token from the screen.
    await s.page.goto(`${BASE}/admin/sepay-connection`, { waitUntil: "networkidle2" });
    await s.page.waitForSelector("#sepayToken", { visible: true, timeout: 10000 });
    await s.page.type("#sepayToken", TOKEN);
    await s.page.type("#sepayWebhookSecret", `whsec-e2e-${stamp}`);
    await s.page.click("#sepaySave");
    check("UI: after saving, the accounts SePay watches are listed",
      await s.page.waitForFunction(() => document.querySelectorAll("#sepayAccounts tbody tr").length > 0 && !document.querySelector("#sepayAccounts").innerText.includes("chưa liên kết"), { timeout: 15000 }).then(() => true).catch(() => false));
    const masked = await s.page.$eval('[data-field="tokenMasked"]', (e) => e.innerText).catch(() => "");
    check("UI: the token is shown masked, never whole", masked.includes("••••") && !masked.includes(TOKEN) && masked.startsWith(TOKEN.slice(0, 4)), masked.replace(TOKEN, "<token>"));
    check("UI: the source says it was entered on the screen", await waitText(s.page, "Nhập trên màn hình này"));

    const after = (await api(sup, "admin/sepay-connection")).body;
    check("API: the status never returns the token", after?.tokenSet === true && after?.tokenSource === "Screen" && !JSON.stringify(after).includes(TOKEN) && after?.webhookSecretSet === true);
    const accounts = (await api(sup, "admin/sepay-connection/test", "POST")).body ?? [];
    linked = accounts.find((a) => a.active);
    check("API: Kiểm tra kết nối lists at least one active linked account", !!linked, `${accounts.length} account(s)`);

    // Accountant: no menu entry.
    const a = await signIn(browser, email, errors);
    await a.page.waitForFunction(() => document.querySelector('nav[aria-label="Điều hướng chính"]')?.innerText.includes("Tổng quan"), { timeout: 10000 }).catch(() => {});
    await click(a.page, '//nav[@aria-label="Điều hướng chính"]//button[contains(normalize-space(.), "Thanh toán")]');
    await a.page.waitForSelector('[role="menu"] [role="menuitem"]', { visible: true, timeout: 5000 });
    const items = await a.page.$$eval('[role="menu"] [role="menuitem"]', (li) => li.map((x) => x.innerText.trim()));
    check("UI: the accountant's Thanh toán menu has no Kết nối SePay", items.includes("Tài khoản nhận tiền") && !items.includes("Kết nối SePay"), JSON.stringify(items));
    await a.page.keyboard.press("Escape");
    await a.page.goto(`${BASE}/admin/sepay-connection`, { waitUntil: "networkidle2" });
    check("UI: the accountant opening the SePay URL lands on 403", await a.page.waitForFunction(() => location.pathname === "/403", { timeout: 8000 }).then(() => true).catch(() => false));
    await a.ctx.close();

    // The account saved before the token is verified in place: holder corrected to SePay's, marked verified.
    await s.page.goto(`${BASE}/admin/payment-account`, { waitUntil: "networkidle2" });
    check("UI: the account saved before the token shows Chưa đối chiếu SePay and the button", await waitText(s.page, "Chưa đối chiếu SePay") && !!(await s.page.$("#verifyPaymentAccount")));
    await s.page.click("#verifyPaymentAccount");
    check("UI: after Đối chiếu với SePay the account shows Đã đối chiếu SePay", await waitText(s.page, "Đã đối chiếu SePay", 15000) && !(await s.page.$("#verifyPaymentAccount")));
    const view = (await api(sup, "admin/payment-accounts")).body;
    check("API: the holder name was corrected to SePay's and the account is marked verified",
      !!linked && view?.active?.accountNumber === linked.accountNumber && view?.active?.accountHolder === linked.accountHolder && !!view?.active?.providerVerifiedAt,
      JSON.stringify({ holder: view?.active?.accountHolder, verified: view?.active?.providerVerifiedAt }));
    check("API: the page says SePay is connected", view?.monitoring?.connected === true && view?.monitoring?.provider === "SePay");
    check("API: the accountant cannot run the check (403)", (await api(accountant, "admin/payment-account/verify", "POST")).status === 403);

    // An account SePay does not watch is refused; saving the same account again says nothing changed and points to the button.
    const refused = await saveAccount(s.page, "Vietcombank", `9${stamp}0001`, "AI DO");
    check("UI: an account not linked to SePay is refused with the reason", /chưa liên kết với SePay/.test(refused), refused);
    const bankName = { MBBank: "MB Bank", LienVietPostBank: "LPBank" }[linked?.bankShortName] ?? linked?.bankShortName;
    const same = linked ? await saveAccount(s.page, bankName, linked.accountNumber, "Bat ky") : "";
    check("UI: saving the account in use again says nothing changed", /không có gì thay đổi/.test(same), same);
    await s.ctx.close();
  } finally {
    await browser.close();
  }

  const logs = (await api(accountant, "admin/payment-logs")).body?.items ?? [];
  check("API: the payment log has the SePay change (masked), the unverified save and the in-place check",
    logs.some((l) => l.action === "SepayConnectionChanged" && l.message.includes("••••") && !l.message.includes(TOKEN))
    && logs.some((l) => l.action === "BankAccountChanged" && l.message.includes("chưa đối chiếu SePay"))
    && logs.some((l) => l.action === "BankAccountVerified" && l.message.includes("TEN GO TAY →")));
  check("no page errors", errors.length === 0, errors.join(" | "));
  console.log(bad ? `${bad} check(s) failed` : "all checks passed");
  process.exit(bad ? 1 : 0);
})().catch((e) => { console.error(String(e).replace(TOKEN ?? "\u0000", "<token>")); process.exit(1); });
