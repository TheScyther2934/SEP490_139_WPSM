// Hall rent in a new contract (M-03, reported 30/11/2026): the hall price was shown in the hall list but never counted in the contract value.
// Runs against the React build served by an API with the development seed (manager@test.local, password in TEST_PW),
// on a throwaway PostgreSQL database. The contract is created through the API, the form is checked in Chrome.
const puppeteer = require("puppeteer-core");
const { bookEvent, saveDraft, accountantToken } = require("./lib/book");
const BASE = process.env.REACT_BASE || "http://localhost:5300";
const PW = process.env.TEST_PW;
let bad = 0;
const check = (name, ok, detail = "") => { if (!ok) bad++; console.log(`${ok ? "PASS" : "FAIL"} ${name} ${ok ? "" : detail}`); };
const money = (v) => `${new Intl.NumberFormat("vi-VN").format(Number(v) || 0)} ₫`;
const isoIn = (days) => { const d = new Date(); d.setDate(d.getDate() + days); return d.toISOString().slice(0, 10); };

async function api(token, p, method = "GET", body) {
  const r = await fetch(`${BASE}/api/wpsm/${p}`, {
    method,
    headers: { ...(token ? { Authorization: `Bearer ${token}` } : {}), ...(body ? { "Content-Type": "application/json" } : {}) },
    body: body ? JSON.stringify(body) : undefined,
  });
  const text = await r.text();
  let json = null;
  try { json = JSON.parse(text); } catch { /* empty body */ }
  return { status: r.status, body: json };
}

(async () => {
  const manager = (await api(null, "auth/token", "POST", { email: "manager@test.local", password: PW })).body?.accessToken;
  check("manager signs in", !!manager);
  const admin = (await api(null, "auth/token", "POST", { email: "admin@test.local", password: PW })).body?.accessToken;
  check("admin (accountant) signs in", !!admin);
  const catalog = (await api(manager, "catalog")).body ?? [];
  const frames = (await api(manager, "price-frames")).body ?? [];
  const priceOf = (c) => { const f = frames.find((x) => x.catalogItemId === Number(c.id)); return f ? f.minPrice : c.basePrice; };
  const hallService = catalog.find((c) => c.active && c.category === "Sảnh");
  const service = catalog.find((c) => c.active && c.category !== "Sảnh");
  check("setup: catalog has an active hall service and another service", !!hallService && !!service);

  // Find a free hall slot inside the booking window.
  let date, hall, slot;
  for (let days = 40; days < 80 && !slot; days++) {
    date = isoIn(days);
    hall = ((await api(manager, `halls?date=${date}`)).body ?? []).find((h) => h.basePrice > 0 && h.slots?.some((s) => s.available));
    slot = hall?.slots.find((s) => s.available)?.slotName;
  }
  check("setup: a free slot exists", !!slot);
  const base = { coupleName: "Khách Giá Sảnh", customerPhone: "0912345678", hall: hall?.name, slot, eventDate: date, depositAmount: 0, paymentMethod: "Cash", baseValue: 0 };
  const line = { catalogItemId: Number(service?.id), description: "", quantity: 2, unitPrice: priceOf(service ?? {}) };

  // API: a Hall-category service added by hand is refused (the hall would be counted twice).
  // Contracts are drafted by the accountant (payment flow step 2); the same rules apply to the draft.
  const twice = await saveDraft(BASE, await accountantToken(BASE), { ...base, customerEmail: `hall2x${Date.now()}@example.com`,
    items: [{ catalogItemId: Number(hallService?.id), description: "", quantity: 1, unitPrice: priceOf(hallService ?? {}) }, line] });
  check("API: a Hall service added by hand is refused", twice.status === 400 && /Tiền sảnh được tính tự động/.test(twice.body?.message ?? ""), JSON.stringify(twice.body));

  // API: the contract value includes the hall price, as its own line.
  const created = await bookEvent(BASE, await accountantToken(BASE), { ...base, customerEmail: `hall${Date.now()}@example.com`, items: [line] });
  check("API: contract is created (draft, deposit request, cash deposit)", created.status === 200 && !!created.projectCode, `${created.step} ${created.text?.slice(0, 300)}`);
  const project = (await api(manager, `projects/${created.projectCode}`)).body;
  const expected = Number(hall?.basePrice) + line.quantity * line.unitPrice;
  check("API: contract value = hall price + services", Number(project?.baseValue) === expected, `${project?.baseValue} != ${expected}`);
  check("API: deposit is 30% of the value with the hall", Number(project?.depositAmount) === Math.round(expected * 0.3), `${project?.depositAmount}`);
  const detail = (await api(manager, `projects/${project?.id}`)).body;
  const hallLine = detail?.specification?.find((s) => s.description === `Thuê ${hall?.name}`);
  check("API: the event has a hall line at the hall price", hallLine?.quantity === 1 && Number(hallLine?.unitPrice) === Number(hall?.basePrice), JSON.stringify(detail?.specification));

  // UI: choosing the hall adds a read-only hall row and counts it in the summary; Hall services are not offered.
  const browser = await puppeteer.launch({ executablePath: "C:/Program Files/Google/Chrome/Application/chrome.exe", headless: true, defaultViewport: { width: 1400, height: 1000 } });
  const errors = [];
  try {
    const page = await browser.newPage();
    page.on("pageerror", (e) => errors.push(e.message));
    await page.goto(`${BASE}/login`, { waitUntil: "networkidle2" });
    await page.type("#email", "accountant@test.local");
    await page.type("#password", PW);
    await (await page.waitForSelector('::-p-xpath(//button[normalize-space(.)="Đăng nhập"])', { visible: true })).click();
    await page.waitForFunction(() => location.pathname !== "/login", { timeout: 10000 }).catch(() => {});
    await page.goto(`${BASE}/accountant/contracts/new`, { waitUntil: "networkidle2" });
    await page.waitForSelector("#eventDate", { visible: true, timeout: 10000 });
    await page.$eval("#eventDate", (el, value) => {
      Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, "value").set.call(el, value);
      el.dispatchEvent(new Event("input", { bubbles: true }));
    }, isoIn(41));
    await page.waitForFunction(() => document.querySelector("#hallSelect") && !document.querySelector("#hallSelect").getAttribute("aria-disabled"), { timeout: 10000 }).catch(() => {});
    await (await page.waitForSelector("#hallSelect", { visible: true })).click();
    const option = await page.waitForSelector(`::-p-xpath(//li[@role="option"][starts-with(normalize-space(.), "${hall?.name} –")])`, { visible: true, timeout: 8000 });
    await option.click();
    await page.waitForFunction(() => !document.querySelector('[role="listbox"]'), { timeout: 8000 });
    const row = await page.waitForSelector("#hallContractLine", { visible: true, timeout: 8000 }).catch(() => null);
    const rowText = row ? await row.evaluate((e) => e.innerText) : "";
    check("UI: the hall row shows the hall and its price", rowText.includes(`Thuê ${hall?.name}`) && rowText.includes(money(hall?.basePrice)), rowText);
    const body = await page.evaluate(() => document.body.innerText);
    check("UI: summary counts the hall in the contract value", body.includes("Tiền sảnh") && /Giá trị hợp đồng\s+/.test(body) && body.includes(money(hall?.basePrice)));
    const picker = await page.evaluateHandle(() => [...document.querySelectorAll('[role="combobox"]')]
      .find((c) => document.getElementById(c.getAttribute("aria-labelledby"))?.innerText.trim() === "Chọn dịch vụ"));
    await picker.asElement().click();
    await page.waitForSelector('li[role="option"]', { visible: true, timeout: 8000 });
    const offered = await page.$$eval('li[role="option"]', (els) => els.map((e) => e.innerText));
    check("UI: Hall services are not offered in the service list", offered.length > 0 && !offered.some((t) => t.startsWith("Sảnh ·")), offered.join(" | "));
  } catch (e) {
    check("suite ran to the end", false, e.stack);
  } finally {
    check("no page errors", errors.length === 0, errors.join(" | "));
    await browser.close();
  }
  console.log(`${bad === 0 ? "all" : "some"} hall price checks passed (${bad} failed)`);
  process.exit(bad ? 1 : 0);
})();
