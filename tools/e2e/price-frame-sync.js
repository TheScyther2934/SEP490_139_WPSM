// The default price of a catalog service always stays inside its price frame (A-02/A-03, A-04/A-05).
// Runs against the React build served by an API with the development seed (admin@test.local / manager@test.local,
// password in TEST_PW), on a throwaway PostgreSQL database.
// Covers: a new service gets a ±20% frame from today; a price above the ceiling or below the floor widens the frame (a new version
// from today, history kept); the price frame screen refuses a frame without the default price; the permission (Admin only).
const puppeteer = require("puppeteer-core");
const BASE = process.env.REACT_BASE || "http://localhost:5300";
const PW = process.env.TEST_PW;
let bad = 0;
const check = (name, ok, detail = "") => { if (!ok) bad++; console.log(`${ok ? "PASS" : "FAIL"} ${name} ${ok ? "" : detail}`); };
const money = (v) => `${new Intl.NumberFormat("vi-VN").format(Number(v) || 0)} ₫`;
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
const token = async (email) => (await api(null, "auth/token", "POST", { email, password: PW })).body?.accessToken;
const waitText = (page, text, timeout = 10000) =>
  page.waitForFunction((t) => document.body.innerText.includes(t), { timeout }, text).then(() => true).catch(() => false);
const click = async (page, xpath) => (await page.waitForSelector(`::-p-xpath(${xpath})`, { visible: true, timeout: 10000 })).click();
const dialogShown = (page) => page.waitForFunction(() => {
  const d = document.querySelector('[role="dialog"]');
  return d && getComputedStyle(d.closest(".MuiDialog-container") ?? d).opacity === "1";
}, { timeout: 8000 }).then(() => new Promise((r) => setTimeout(r, 300)));
const dialogGone = (page) => page.waitForFunction(() => !document.querySelector('[role="dialog"]'), { timeout: 8000 }).then(() => true).catch(() => false);
const typeInto = async (page, selector, value) => {
  await page.click(selector, { clickCount: 3 });
  await page.keyboard.press("Backspace");
  await page.type(selector, value);
};
const service = (body) => ({ name: body.name, category: body.category, unit: body.unit, basePrice: body.basePrice, active: body.active ?? true });

(async () => {
  const admin = await token("admin@test.local");
  const manager = await token("manager@test.local");
  check("admin and manager sign in", !!admin && !!manager);

  // Permission.
  const item = { name: `Pháo hoa lạnh ${stamp}`, category: "Trang trí", unit: "Bộ", basePrice: 1_000_000, active: true };
  check("API: a Manager cannot add a service (403)", (await api(manager, "catalog", "POST", item)).status === 403);

  // A new service gets its first frame (±20%) from today, and appears on the price frame screen.
  const added = await api(admin, "catalog", "POST", item);
  check("API: a new service gets the frame 800.000 – 1.200.000", added.status === 200 && added.body.minPrice === 800000 && added.body.maxPrice === 1200000, added.text);
  const id = Number(added.body?.id);
  let frame = (await api(admin, "price-frames")).body?.find((f) => f.catalogItemId === id);
  check("API: the new service is listed on the price frame screen with its default price", !!frame && frame.defaultPrice === 1000000, JSON.stringify(frame));

  // Above the ceiling: the ceiling follows. The frame started today, so it changes in place (one version).
  const raised = await api(admin, `catalog/${id}`, "PUT", service({ ...item, basePrice: 1_500_000 }));
  check("API: a price above the ceiling becomes the new ceiling", raised.status === 200 && raised.body.minPrice === 800000 && raised.body.maxPrice === 1500000, raised.text);
  const lowered = await api(admin, `catalog/${id}`, "PUT", service({ ...item, basePrice: 600_000 }));
  check("API: a price below the floor becomes the new floor", lowered.body?.minPrice === 600000 && lowered.body?.maxPrice === 1500000, lowered.text);
  check("API: a frame started today is changed, not versioned", (await api(admin, `price-frames/history/${id}`)).body?.length === 1);
  const inside = await api(admin, `catalog/${id}`, "PUT", service({ ...item, basePrice: 1_000_000 }));
  check("API: a price inside the frame leaves it as it is", inside.body?.minPrice === 600000 && inside.body?.maxPrice === 1500000, inside.text);

  // A seeded service whose frame started earlier: the change is a new version from today, the old one stays.
  // A service whose frame in force started before today (reruns leave today's versions on the services they touched).
  const today = new Date().toLocaleDateString("sv-SE", { timeZone: "Asia/Ho_Chi_Minh" });
  let seeded = null, before = null;
  for (const c of (await api(admin, "catalog")).body.filter((x) => x.minPrice != null && x.id !== String(id))) {
    const history = (await api(admin, `price-frames/history/${c.id}`)).body;
    if (history.find((h) => h.effectiveFrom <= today)?.effectiveFrom < today) { seeded = c; before = history; break; }
  }
  const up = await api(admin, `catalog/${seeded.id}`, "PUT", service({ ...seeded, basePrice: seeded.maxPrice + 100_000 }));
  const after = (await api(admin, `price-frames/history/${seeded.id}`)).body;
  check("API: an older frame is kept and a new version starts today", up.body?.maxPrice === seeded.maxPrice + 100_000 && after.length === before.length + 1
    && after.some((h) => h.maxPrice === seeded.maxPrice), JSON.stringify({ before, after }));
  await api(admin, `catalog/${seeded.id}`, "PUT", service(seeded));   // back to its price (inside the widened frame)

  // The price frame screen refuses a frame without the default price (now 1.000.000).
  frame = (await api(admin, "price-frames")).body.find((f) => f.catalogItemId === id);
  const refused = await api(admin, `price-frames/${frame.id}`, "PUT", { minPrice: 1_100_000, maxPrice: 2_000_000 });
  check("API: a frame above the default price is refused (400)", refused.status === 400 && refused.text.includes("giá mặc định"), refused.text);
  const refusedLow = await api(admin, `price-frames/${frame.id}`, "PUT", { minPrice: 100_000, maxPrice: 900_000 });
  check("API: a frame below the default price is refused (400)", refusedLow.status === 400, refusedLow.text);
  check("API: a frame containing the default price is saved", (await api(admin, `price-frames/${frame.id}`, "PUT", { minPrice: 900_000, maxPrice: 1_100_000 })).status === 200);

  const browser = await puppeteer.launch({ executablePath: "C:/Program Files/Google/Chrome/Application/chrome.exe", headless: true, defaultViewport: { width: 1400, height: 1000 } });
  const errors = [];
  try {
    const page = await browser.newPage();
    page.on("pageerror", (e) => errors.push(e.message));
    await page.goto(`${BASE}/login`, { waitUntil: "networkidle2" });
    await page.type("#email", "admin@test.local");
    await page.type("#password", PW);
    await click(page, '//button[normalize-space(.)="Đăng nhập"]');
    await page.waitForFunction(() => location.pathname !== "/login", { timeout: 10000 }).catch(() => {});
    await page.goto(`${BASE}/admin/catalog`, { waitUntil: "networkidle2" });

    // Add on the screen: the dialog shows the frame it will create.
    const uiName = `Xe cổ ${stamp}`;
    await page.waitForSelector("#catalogTable [data-item]", { visible: true, timeout: 10000 });
    await page.click("#addCatalogItem");
    await dialogShown(page);
    await page.type("#catalogName", uiName);
    await page.click("#catalogCategory");
    await click(page, '//li[@role="option"][normalize-space(.)="Vận chuyển"]');
    await page.waitForFunction(() => !document.querySelector('li[role="option"]'), { timeout: 5000 }).catch(() => {});
    await page.type("#catalogUnit", "Chiếc");
    await page.type("#catalogPrice", "2000000");
    await page.waitForFunction(() => document.querySelector("#catalogPrice")?.value === "2.000.000", { timeout: 5000 }).catch(() => {});
    check("UI: the add dialog shows the frame it will create", await waitText(page, `Khung giá tự tạo (±20%): ${money(1600000)} – ${money(2400000)}`));
    await page.click("#catalogSave");
    check("UI: the new service is saved", await dialogGone(page));
    const uiItem = (await api(admin, "catalog")).body.find((c) => c.name === uiName);
    const row = `[data-item="${uiItem?.id}"]`;
    await page.goto(`${BASE}/admin/catalog?q=${encodeURIComponent(uiName)}`, { waitUntil: "networkidle2" });
    await page.waitForSelector(`${row} [data-frame]`, { visible: true, timeout: 10000 }).catch(() => {});
    check("UI: the catalog row shows its frame", (await page.$eval(`${row} [data-frame]`, (e) => e.innerText).catch(() => "")) === `${money(1600000)} – ${money(2400000)}`);

    // Edit above the ceiling: a confirmation shows the change before saving.
    await page.click(`${row} button:first-child`);
    await dialogShown(page);
    check("UI: the edit dialog shows the frame in force", await waitText(page, `Khung giá: ${money(1600000)} – ${money(2400000)}`));
    await typeInto(page, "#catalogPrice", "3000000");
    await page.click("#catalogSave");
    check("UI: a price above the ceiling asks for confirmation", await waitText(page, `thành ${money(1600000)} – ${money(3000000)}`)
      && !!(await page.$("#frameChangeConfirm")));
    check("UI: nothing is saved before the confirmation", (await api(admin, "catalog")).body.find((c) => c.id === uiItem.id)?.basePrice === 2000000);
    await click(page, '//button[normalize-space(.)="Đồng ý lưu"]');
    check("UI: confirming saves the price", await dialogGone(page));
    check("UI: the row shows the widened frame", await page.waitForFunction((sel, t) => document.querySelector(sel)?.innerText === t, { timeout: 8000 },
      `${row} [data-frame]`, `${money(1600000)} – ${money(3000000)}`).then(() => true).catch(() => false));

    // Price frame screen: the default price is shown and a frame without it is refused before calling the API.
    await page.goto(`${BASE}/admin/price-frames`, { waitUntil: "networkidle2" });
    await (await page.waitForSelector(`[data-frame-item="${uiItem.id}"] button:last-child`, { visible: true, timeout: 10000 })).click();
    await dialogShown(page);
    check("UI: the frame dialog shows the default price", (await page.$eval("#frameDefaultPrice", (e) => e.innerText).catch(() => "")).includes(money(3000000)));
    await typeInto(page, "#minPrice", "3500000");
    await typeInto(page, "#maxPrice", "4000000");
    await click(page, '//button[normalize-space(.)="Lưu khung giá"]');
    check("UI: a floor above the default price is refused", await waitText(page, `Giá sàn không được cao hơn giá mặc định ${money(3000000)}.`));
    check("UI: the refused frame is not saved", (await api(admin, "price-frames")).body.find((f) => f.catalogItemId === Number(uiItem.id))?.minPrice === 1600000);
    check("UI: no page errors", errors.length === 0, errors.join(" | "));
  } finally {
    await browser.close();
  }
  console.log(bad ? `${bad} failed` : "all passed");
  process.exit(bad ? 1 : 0);
})().catch((e) => { console.error(e); process.exit(1); });
