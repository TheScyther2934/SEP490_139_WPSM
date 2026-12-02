// A-11 net revenue by customer. Runs against the React build served by an API with the development seed
// (admin@test.local / manager@test.local, password in TEST_PW), on a throwaway PostgreSQL database.
// Covers: the API (grouping, totals equal the monthly rows, wrong range refused, Admin only) and the screen
// (totals row of the monthly table, customer rows with real amounts, detail with events and payments, search and owing filter on the URL).
const puppeteer = require("puppeteer-core");
const BASE = process.env.REACT_BASE || "http://localhost:5300";
const PW = process.env.TEST_PW;
let bad = 0;
const check = (name, ok, detail = "") => { if (!ok) bad++; console.log(`${ok ? "PASS" : "FAIL"} ${name} ${ok ? "" : detail}`); };
const money = (v) => `${new Intl.NumberFormat("vi-VN").format(Number(v) || 0)} ₫`;
const iso = (d) => d.toISOString().slice(0, 10);
const shift = (days) => { const d = new Date(); d.setDate(d.getDate() + days); return iso(d); };

async function api(token, p) {
  const r = await fetch(`${BASE}/api/wpsm/${p}`, { headers: token ? { Authorization: `Bearer ${token}` } : {} });
  const text = await r.text();
  let json = null;
  try { json = JSON.parse(text); } catch { /* empty body */ }
  return { status: r.status, body: json, text };
}
async function token(email) {
  const r = await fetch(`${BASE}/api/wpsm/auth/token`, { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ email, password: PW }) });
  return (await r.json().catch(() => ({}))).accessToken;
}
const text = (page, sel) => page.$eval(sel, (e) => e.innerText).catch(() => "");

(async () => {
  const admin = await token("admin@test.local");
  const manager = await token("manager@test.local");
  check("admin and manager sign in", !!admin && !!manager);

  const from = shift(-360), to = shift(360);
  const range = `from=${from}&to=${to}`;
  check("API: a Manager cannot read revenue by customer (403)", (await api(manager, `admin/reports/net-revenue/customers?${range}`)).status === 403);
  check("API: a wrong range is refused (400)", (await api(admin, `admin/reports/net-revenue/customers?from=${to}&to=${from}`)).status === 400);

  const res = await api(admin, `admin/reports/net-revenue/customers?${range}`);
  const customers = res.body ?? [];
  check("API: seeded customers are listed", res.status === 200 && customers.length > 0, res.text.slice(0, 200));
  const report = (await api(admin, `admin/reports?${range}`)).body;
  const sum = (rows, key) => rows.reduce((s, r) => s + r[key], 0);
  check("API: customer totals equal the monthly rows (contract, addons, outstanding)",
    sum(customers, "contractValue") === sum(report.revenue, "contractValue") && sum(customers, "addonValue") === sum(report.revenue, "addonValue")
    && sum(customers, "outstanding") === sum(report.revenue, "outstanding"),
    JSON.stringify({ c: sum(customers, "contractValue"), m: sum(report.revenue, "contractValue"), co: sum(customers, "outstanding"), mo: sum(report.revenue, "outstanding") }));
  check("API: each customer adds up its events", customers.every((c) => c.outstanding === sum(c.events, "outstanding") && c.received === sum(c.events, "received")));
  check("API: largest debt first", customers.every((c, i) => i === 0 || customers[i - 1].outstanding >= c.outstanding));
  check("API: received equals the payments listed", customers.every((c) => c.received === sum(c.payments, "amount")));
  const target = customers.find((c) => c.payments.length > 0) ?? customers[0];

  const browser = await puppeteer.launch({ executablePath: "C:/Program Files/Google/Chrome/Application/chrome.exe", headless: true, defaultViewport: { width: 1500, height: 1100 } });
  const errors = [];
  try {
    const page = await browser.newPage();
    page.on("pageerror", (e) => errors.push(e.message));
    await page.goto(`${BASE}/login`, { waitUntil: "networkidle2" });
    await page.type("#email", "admin@test.local");
    await page.type("#password", PW);
    await (await page.waitForSelector('::-p-xpath(//button[normalize-space(.)="Đăng nhập"])', { visible: true })).click();
    await page.waitForFunction(() => location.pathname !== "/login", { timeout: 10000 }).catch(() => {});

    await page.goto(`${BASE}/admin/reports/net-revenue?${range}`, { waitUntil: "networkidle2" });
    await page.waitForSelector("#customerRevenueTable [data-customer]", { visible: true, timeout: 10000 }).catch(() => {});
    check("UI: the monthly table has a total row with the received sum", (await text(page, "tfoot [data-total]")).includes(money(sum(report.revenue, "received"))),
      await text(page, "tfoot [data-total]"));

    const row = `#customerRevenueTable [data-customer="${target.customerId}"]`;
    const rowText = await text(page, row);
    check("UI: a customer row shows the name and the real amounts", rowText.includes(target.customerName) && rowText.includes(money(target.received))
      && rowText.includes(money(target.outstanding)), rowText);
    const footer = await text(page, "#customerRevenueTable tfoot");
    check("UI: the customer total row shows the count and the outstanding sum", footer.includes(`${customers.length} khách`) && footer.includes(money(sum(customers, "outstanding"))), footer);

    await page.click(row);
    const detail = `[data-customer-detail="${target.customerId}"]`;
    await page.waitForSelector(detail, { visible: true, timeout: 5000 }).catch(() => {});
    const detailText = await text(page, detail);
    check("UI: the detail lists the events with their codes", target.events.every((e) => detailText.includes(e.projectCode)), detailText);
    check("UI: the detail lists every payment with its amount", (await page.$$(`${detail} [data-payment]`)).length === target.payments.length
      && target.payments.every((p) => detailText.includes(money(p.amount))), detailText);

    // Search on the URL: one customer left, kept after a reload.
    await page.type("#customerRevenueSearch", target.events[0].projectCode);
    await page.waitForFunction(() => document.querySelectorAll("#customerRevenueTable [data-customer]").length === 1, { timeout: 5000 }).catch(() => {});
    check("UI: searching an event code leaves its customer", (await page.$$("#customerRevenueTable [data-customer]")).length === 1 && !!(await page.$(row)));
    check("UI: the search is on the URL", decodeURIComponent(page.url()).includes(`customer=${target.events[0].projectCode}`), page.url());
    await page.reload({ waitUntil: "networkidle2" });
    await page.waitForSelector("#customerRevenueTable [data-customer]", { visible: true, timeout: 10000 }).catch(() => {});
    check("UI: the search is kept after a reload", (await page.$eval("#customerRevenueSearch", (e) => e.value).catch(() => "")) === target.events[0].projectCode
      && (await page.$$("#customerRevenueTable [data-customer]")).length === 1);

    // Owing only.
    await page.goto(`${BASE}/admin/reports/net-revenue?${range}&owing=1`, { waitUntil: "networkidle2" });
    await page.waitForSelector("#customerRevenueTable tbody tr", { visible: true, timeout: 10000 }).catch(() => {});
    const owing = customers.filter((c) => c.outstanding > 0).length;
    const shown = (await page.$$("#customerRevenueTable [data-customer]")).length;
    check("UI: 'Chỉ khách còn nợ' keeps only customers who owe", shown === owing && (await page.$eval("#customerRevenueOwing", (e) => e.checked).catch(() => false)),
      `${shown} vs ${owing}`);
    check("UI: no page errors", errors.length === 0, errors.join(" | "));
  } finally {
    await browser.close();
  }
  console.log(bad ? `${bad} failed` : "all passed");
  process.exit(bad ? 1 : 0);
})().catch((e) => { console.error(e); process.exit(1); });
