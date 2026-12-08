// Shared combos (A-21) and service categories (A-22). Runs against the React build served by an API with the development seed
// (admin@test.local / manager@test.local, password in TEST_PW), on a throwaway PostgreSQL database.
// Covers: seeded combos and the suggestion by hall size, Admin only, refusals; the Admin screens (copy a combo, add a category, a service in
// the new category); the Manager form (suggested combo first, any hall may take any combo, untick / tick again / add outside the combo,
// a new hall keeps the combo, sign and check the signed lines).
const puppeteer = require("puppeteer-core");
const BASE = process.env.REACT_BASE || "http://localhost:5300";
const PW = process.env.TEST_PW;
let bad = 0;
const check = (name, ok, detail = "") => { if (!ok) bad++; console.log(`${ok ? "PASS" : "FAIL"} ${name} ${ok ? "" : detail}`); };
const money = (v) => `${new Intl.NumberFormat("vi-VN").format(Number(v) || 0)} ₫`;
const isoIn = (days) => { const d = new Date(); d.setDate(d.getDate() + days); return d.toISOString().slice(0, 10); };
const stamp = Date.now().toString().slice(-6);
// Each run signs one slot: a different day inside the 15–90 day window keeps reruns on a free slot.
const signDay = isoIn(20 + (Number(stamp) % 65));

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
const pickOption = async (page, selector, text) => {
  await page.click(selector);
  await click(page, `//li[@role="option"][contains(normalize-space(.), "${text}")]`);
  await page.waitForFunction(() => !document.querySelector('li[role="option"]'), { timeout: 5000 }).catch(() => {});
};
const totalOf = async (page) => Number((await page.$eval("#contractValueTotal", (e) => e.innerText)).replace(/[^0-9]/g, ""));
async function signIn(browser, email, errors) {
  const ctx = await browser.createBrowserContext();
  const page = await ctx.newPage();
  page.on("pageerror", (e) => errors.push(e.message));
  await page.goto(`${BASE}/login`, { waitUntil: "networkidle2" });
  await page.type("#email", email);
  await page.type("#password", PW);
  await click(page, '//button[normalize-space(.)="Đăng nhập"]');
  await page.waitForFunction(() => location.pathname !== "/login", { timeout: 10000 }).catch(() => {});
  return { ctx, page };
}

(async () => {
  const admin = await token("admin@test.local");
  const manager = await token("manager@test.local");
  check("admin and manager sign in", !!admin && !!manager);

  // Permissions.
  check("API: a Manager cannot manage combos (403)", (await api(manager, "admin/packages")).status === 403
    && (await api(manager, "admin/packages", "POST", { name: "X", suggestedFromGuests: 0, sortOrder: 1, active: false, items: [] })).status === 403);
  check("API: a Manager cannot manage categories (403)", (await api(manager, "admin/service-categories", "POST", { code: "Xx", name: "X", sortOrder: 1 })).status === 403);

  // Seeded combos and the suggestion by hall size.
  const combos = (await api(admin, "admin/packages")).body ?? [];
  const byName = (n) => combos.find((c) => c.name === n);
  const [standard, premium, luxury] = ["Combo Tiêu chuẩn", "Combo Cao cấp", "Combo Thượng hạng"].map(byName);
  check("API: the three combos are seeded with thresholds 0 / 400 / 800",
    standard?.suggestedFromGuests === 0 && premium?.suggestedFromGuests === 400 && luxury?.suggestedFromGuests === 800
    && standard.items.length === 4 && premium.items.length === 9 && luxury.items.length === 11, JSON.stringify(combos.map((c) => [c.name, c.suggestedFromGuests, c.items.length])));
  const halls = (await api(manager, `halls?date=${signDay}`)).body ?? [];
  const suggestion = (name) => halls.find((h) => h.name === name)?.suggestedPackageId;
  check("API: bigger halls get higher combos (Vườn Ngọc → Tiêu chuẩn, Pha Lê / Kim Cương → Cao cấp, Hoàng Gia → Thượng hạng)",
    suggestion("Sảnh Vườn Ngọc") === standard?.packageId && suggestion("Sảnh Pha Lê") === premium?.packageId
    && suggestion("Sảnh Kim Cương") === premium?.packageId && suggestion("Sảnh Hoàng Gia") === luxury?.packageId,
    JSON.stringify(halls.map((h) => [h.name, h.suggestedPackageId])));
  check("API: Managers read the active combos", ((await api(manager, "packages")).body ?? []).length >= 3);

  const catalog = (await api(admin, "catalog")).body ?? [];
  const hallService = catalog.find((c) => c.category === "Sảnh");
  const rent = await api(admin, "admin/packages", "POST", { name: `Có sảnh ${stamp}`, suggestedFromGuests: 0, sortOrder: 9, active: true, items: [{ catalogItemId: Number(hallService?.id), quantity: 1, perTable: false }] });
  check("API: the hall rent cannot be a combo line (400)", rent.status === 400 && /tiền thuê sảnh/i.test(rent.text), rent.text);
  check("API: combo names are unique (400)", (await api(admin, "admin/packages", "POST", { name: "combo cao cấp", suggestedFromGuests: 0, sortOrder: 9, active: false, items: [] })).status === 400);
  // Saving a combo with the same lines again (lines are rebuilt: the UNIQUE (combo, service) index must not trip on PostgreSQL).
  const resave = await api(admin, `admin/packages/${premium.packageId}`, "PUT", { name: premium.name, description: premium.description, suggestedFromGuests: 400, sortOrder: premium.sortOrder,
    active: true, items: premium.items.map((i) => ({ catalogItemId: i.catalogItemId, quantity: i.quantity, perTable: i.perTable })) });
  check("API: a combo saved again with the same services keeps them", resave.status === 200 && resave.body.items.length === 9, resave.text);

  // Categories.
  const categories = (await api(admin, "service-categories")).body ?? [];
  check("API: the twelve categories come from the database, Sảnh first", categories.length >= 12 && categories[0]?.code === "Hall" && categories[0]?.isSystem, JSON.stringify(categories.slice(0, 2)));
  check("API: the Hall category cannot be renamed (400)", (await api(admin, "admin/service-categories/Hall", "PUT", { name: "Phòng tiệc", sortOrder: 1, active: true })).status === 400);
  const catering = await api(admin, "admin/service-categories/Catering", "PUT", { name: "Ẩm thực", sortOrder: 2, active: false });
  check("API: a category with active services cannot be turned off (400)", catering.status === 400 && /dịch vụ đang dùng/.test(catering.text), catering.text);
  const photo = await api(admin, `admin/service-categories/${encodeURIComponent("Photo/Video")}`, "PUT", { name: "Quay chụp", sortOrder: 6, active: true });
  check("API: a code with '/' is updated through the URL", photo.status === 200 && photo.body?.code === "Photo/Video", photo.text);

  const browser = await puppeteer.launch({ executablePath: "C:/Program Files/Google/Chrome/Application/chrome.exe", headless: true, defaultViewport: { width: 1440, height: 1100 } });
  const errors = [];
  try {
    // Admin: add a category, put a new service in it, copy a combo with that service.
    const catCode = `Flowers${stamp}`;
    const catName = `Hoa cưới ${stamp}`;
    {
      const { ctx, page } = await signIn(browser, "admin@test.local", errors);
      await page.goto(`${BASE}/admin/catalog`, { waitUntil: "networkidle2" });
      await (await page.waitForSelector("#manageCategories", { visible: true, timeout: 10000 })).click();
      await page.waitForSelector("#categoryTable [data-category]", { visible: true, timeout: 10000 });
      check("UI admin: 'Quản lý danh mục' opens the category list", page.url().endsWith("/admin/service-categories") && !!(await page.$('[data-category="Hall"]')));
      await page.click("#addCategory");
      await dialogShown(page);
      await page.type("#categoryCode", "Hoa cưới");
      await page.type("#categoryName", catName);
      await page.click("#categorySave");
      check("UI admin: a code with accents is refused on the form", await waitText(page, "Mã viết tiếng Anh không dấu"));
      await typeInto(page, "#categoryCode", catCode);
      await page.click("#categorySave");
      check("UI admin: the new category is saved", await dialogGone(page) && !!(await page.waitForSelector(`[data-category="${catCode}"]`, { timeout: 8000 }).catch(() => null)));

      await page.goto(`${BASE}/admin/catalog`, { waitUntil: "networkidle2" });
      await page.waitForSelector("#catalogTable [data-item]", { visible: true, timeout: 10000 });
      await page.click("#addCatalogItem");
      await dialogShown(page);
      await page.type("#catalogName", `Cổng hoa tươi ${stamp}`);
      await pickOption(page, "#catalogCategory", catName);
      await page.type("#catalogUnit", "Bộ");
      await page.type("#catalogPrice", "6000000");
      await page.click("#catalogSave");
      check("UI admin: a service is saved in the new category", await dialogGone(page));
      const flower = ((await api(admin, "catalog")).body ?? []).find((c) => c.name === `Cổng hoa tươi ${stamp}`);
      check("API: the service shows the new category name", flower?.category === catName, JSON.stringify(flower));

      await page.goto(`${BASE}/admin/packages`, { waitUntil: "networkidle2" });
      await page.waitForSelector('#packageTable [data-package="Combo Thượng hạng"]', { visible: true, timeout: 10000 });
      const luxuryRow = await page.$eval('[data-package="Combo Thượng hạng"]', (e) => e.innerText);
      check("UI admin: the combo list shows the price formula and the suggested hall", luxuryRow.includes("/bàn") && luxuryRow.includes("Sảnh Hoàng Gia"), luxuryRow);
      await page.click('[data-package="Combo Tiêu chuẩn"] [data-action="copy"]');
      await dialogShown(page);
      check("UI admin: copying opens the combo with its services", (await page.$$("#packageItems [data-package-item]")).length === 4
        && (await page.$eval("#packageName", (e) => e.value)) === "Combo Tiêu chuẩn (bản sao)");
      const copyName = `Combo thử ${stamp}`;
      await typeInto(page, "#packageName", copyName);
      await pickOption(page, "#packageServicePick", `Cổng hoa tươi ${stamp}`);
      await page.click("#packageServiceAdd");
      await page.click("#packageSave");
      check("UI admin: the copy is saved (turned off)", await dialogGone(page) && await waitText(page, copyName));
      const copied = ((await api(admin, "admin/packages")).body ?? []).find((c) => c.name === copyName);
      check("API: the copy has 5 services and is off", copied?.items.length === 5 && copied.active === false && copied.items.at(-1)?.name === `Cổng hoa tươi ${stamp}`, JSON.stringify(copied));
      await ctx.close();
    }

    // Accountant contract editor (payment flow step 2): Sảnh Pha Lê suggests Combo Cao cấp; choose Combo Thượng hạng, untick / tick / add,
    // change hall, save the draft.
    const { ctx, page } = await signIn(browser, "accountant@test.local", errors);
    await page.goto(`${BASE}/accountant/contracts/new`, { waitUntil: "networkidle2" });
    await page.waitForSelector("#customerPhone", { visible: true, timeout: 10000 });
    await page.type("#coupleName", "Khách Chọn Combo");
    await page.type("#customerEmail", `combo${stamp}@example.com`);
    await page.type("#customerPhone", "0912345678");
    await page.$eval("#eventDate", (el, value) => {
      Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, "value").set.call(el, value);
      el.dispatchEvent(new Event("input", { bubbles: true }));
    }, signDay);
    await page.waitForFunction(() => document.querySelector("#hallSelect") && !document.querySelector("#hallSelect").getAttribute("aria-disabled"), { timeout: 10000 }).catch(() => {});
    // The hall list reloads for the new date: choosing while it reloads can miss the option.
    await page.waitForNetworkIdle({ idleTime: 400, timeout: 10000 }).catch(() => {});
    const chooseHall = async (name) => {
      await (await page.waitForSelector("#hallSelect", { visible: true })).click();
      await click(page, `//li[@role="option"][starts-with(normalize-space(.), "${name} –")]`);
      await page.waitForFunction(() => !document.querySelector('[role="listbox"]'), { timeout: 8000 });
    };
    await chooseHall("Sảnh Pha Lê");
    await page.type("#tableCount", "35");
    await page.waitForSelector("#packageChoices [data-suggested]", { visible: true, timeout: 8000 }).catch(() => {});
    const first = await page.$eval("#packageChoices [data-package]", (e) => e.getAttribute("data-package")).catch(() => "");
    check("UI: the suggested combo of Sảnh Pha Lê (Cao cấp) comes first with its label", first === "Combo Cao cấp"
      && !!(await page.$('[data-package="Combo Cao cấp"] [data-suggested]')), first);
    check("UI: an inactive combo (the copy) is not offered", !(await page.$(`[data-package="Combo thử ${stamp}"]`)));

    await page.click('[data-package="Combo Thượng hạng"] button');
    const lux = ((await api(manager, "packages")).body ?? []).find((c) => c.name === "Combo Thượng hạng");
    await page.waitForFunction((n) => document.querySelectorAll("[data-line]").length === n, { timeout: 5000 }, lux.items.length).catch(() => {});
    check("UI: any hall may take any combo (Thượng hạng in Sảnh Pha Lê)", (await page.$$("[data-line]")).length === lux.items.length);
    const full = await totalOf(page);
    await page.click("#editPackageLines");
    const car = lux.items.find((i) => i.name === "Xe hoa cưới");
    await (await page.waitForSelector('[aria-label="Lấy Xe hoa cưới"]', { visible: true, timeout: 5000 })).click();
    check("UI: unticking drops the service from the total and keeps it struck through", await totalOf(page) === full - car.unitPrice
      && !!(await page.$(`[data-line="${car.catalogItemId}"][data-dropped]`)));
    await page.click('[aria-label="Lấy Xe hoa cưới"]');
    check("UI: ticking it again brings it back", await totalOf(page) === full && !(await page.$(`[data-line="${car.catalogItemId}"][data-dropped]`)));
    await page.click('[aria-label="Lấy Xe hoa cưới"]');
    const standardMenu = catalog.find((c) => c.name === "Thực đơn tiệc cưới");
    const picker = await page.evaluateHandle(() => [...document.querySelectorAll('[role="combobox"]')]
      .find((c) => document.getElementById(c.getAttribute("aria-labelledby"))?.innerText.trim() === "Thêm dịch vụ ngoài combo"));
    await picker.asElement().click();
    await click(page, '//li[@role="option"][contains(normalize-space(.), "Thực đơn tiệc cưới")]');
    await page.waitForFunction(() => !document.querySelector('li[role="option"]'), { timeout: 5000 }).catch(() => {});
    await page.click("#addServiceLine");
    check("UI: a service added outside the combo is labelled", !!(await page.waitForSelector(`[data-line="${standardMenu.id}"] [data-added]`, { timeout: 5000 }).catch(() => null)));
    check("UI: the status says what changed", (await page.$eval("#comboStatus", (e) => e.innerText)).includes("bỏ 1 dịch vụ · thêm 1 dịch vụ"));

    await chooseHall("Sảnh Vườn Ngọc");
    check("UI: a new hall keeps the combo and its changes", !!(await page.$(`[data-line="${car.catalogItemId}"][data-dropped]`))
      && (await page.$$("[data-line]")).length === lux.items.length + 1);
    check("UI: the suggestion follows the hall (Vườn Ngọc → Tiêu chuẩn)", !!(await page.$('[data-package="Combo Tiêu chuẩn"] [data-suggested]')));

    const slot = await page.waitForSelector('input[type="radio"]:not([disabled])', { timeout: 8000 }).catch(() => null);
    if (slot) await slot.click();
    await page.click("#draftManager");
    await click(page, '//li[@role="option"][contains(normalize-space(.), "manager@test.local")]');
    await page.waitForFunction(() => !document.querySelector('[role="listbox"]'), { timeout: 5000 }).catch(() => {});
    await page.click("#saveDraft");
    const saved = await page.waitForFunction(() => /\/accountant\/contracts\/\d+$/.test(location.pathname), { timeout: 15000 }).then(() => true).catch(() => false);
    if (!saved) console.log("form errors:", await page.$$eval(".Mui-error, [role=alert]", (els) => [...new Set(els.map((e) => e.innerText.trim()).filter(Boolean))].join(" | ")));
    check("UI: the contract draft is saved", saved);
    const draftId = saved ? await page.evaluate(() => location.pathname.split("/").pop()) : null;
    const draft = draftId ? (await api(admin, `admin/contract-drafts/${draftId}`)).body : null;
    const items = draft?.contract?.items ?? [];
    const ids = items.map((s) => s.catalogItemId);
    const menu = lux.items.find((i) => i.perTable && i.quantity === 1 && i.category === "Ẩm thực");
    check("API: the saved lines drop the car, add the standard menu, follow 35 tables", !ids.includes(car.catalogItemId) && ids.includes(Number(standardMenu.id))
      && items.find((s) => s.catalogItemId === menu.catalogItemId)?.quantity === 35 && draft?.contract?.packageId === lux.packageId && draft?.contract?.tableCount === 35,
      JSON.stringify(items.map((s) => [s.catalogItemId, s.quantity])));
    // Opening the draft again shows the combo with the same changes.
    await page.goto(`${BASE}/accountant/contracts/${draftId}/edit`, { waitUntil: "networkidle2" });
    await page.waitForSelector("#comboStatus", { visible: true, timeout: 10000 }).catch(() => {});
    check("UI: editing the draft shows the combo and the added service", !!(await page.$(`[data-line="${standardMenu.id}"] [data-added]`))
      && (await page.$eval("#comboStatus", (e) => e.innerText).catch(() => "")).includes("thêm 1 dịch vụ"));
    await ctx.close();
    check("UI: no page errors", errors.length === 0, errors.join(" | "));
  } finally {
    await browser.close();
  }
  console.log(bad ? `${bad} failed` : "all passed");
  process.exit(bad ? 1 : 0);
})().catch((e) => { console.error(e); process.exit(1); });
