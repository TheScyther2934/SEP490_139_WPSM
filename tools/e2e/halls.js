// A-20 hall management (Admin). Runs against the React build served by an API with the development seed
// (manager@test.local / admin@test.local, password in TEST_PW), on a throwaway PostgreSQL database.
// Covers the happy path in Chrome (add, edit price, turn off), the refusals (name taken, booked slot, hall with an event to come)
// and the permission (a Manager cannot manage halls).
const puppeteer = require("puppeteer-core");
const { bookEvent, saveDraft, accountantToken } = require("./lib/book");
const BASE = process.env.REACT_BASE || "http://localhost:5300";
const PW = process.env.TEST_PW;
let bad = 0;
const check = (name, ok, detail = "") => { if (!ok) bad++; console.log(`${ok ? "PASS" : "FAIL"} ${name} ${ok ? "" : detail}`); };
const money = (v) => `${new Intl.NumberFormat("vi-VN").format(Number(v) || 0)} ₫`;
const isoIn = (days) => { const d = new Date(); d.setDate(d.getDate() + days); return d.toISOString().slice(0, 10); };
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
  return { status: r.status, body: json };
}
const token = async (email) => (await api(null, "auth/token", "POST", { email, password: PW })).body?.accessToken;
const waitText = (page, text, timeout = 10000) =>
  page.waitForFunction((t) => document.body.innerText.includes(t), { timeout }, text).then(() => true).catch(() => false);
const click = async (page, xpath) => (await page.waitForSelector(`::-p-xpath(${xpath})`, { visible: true, timeout: 10000 })).click();
const dialogShown = (page) => page.waitForFunction(() => {
  const d = document.querySelector('[role="dialog"]');
  return d && getComputedStyle(d.closest(".MuiDialog-container") ?? d).opacity === "1";
}, { timeout: 8000 }).then(() => new Promise((r) => setTimeout(r, 300)));
const dialogGone = (page) => page.waitForFunction(() => !document.querySelector('[role="dialog"]'), { timeout: 8000 }).catch(() => {});
const typeInto = async (page, selector, value) => {
  await page.click(selector, { clickCount: 3 });
  await page.keyboard.press("Backspace");
  await page.type(selector, value);
};
const rowText = (page, name) => page.$eval(`[data-hall="${name}"]`, (e) => e.innerText).catch(() => "");

(async () => {
  const admin = await token("admin@test.local");
  const manager = await token("manager@test.local");
  check("admin and manager sign in", !!admin && !!manager);

  // Permission: hall management is Admin only; Managers keep reading active halls.
  check("API: a Manager cannot list halls to manage (403)", (await api(manager, "admin/halls")).status === 403);
  check("API: a Manager cannot add a hall (403)", (await api(manager, "admin/halls", "POST", { name: "X", minCapacity: 1, maxCapacity: 2, basePrice: 0, slots: ["Lunch"] })).status === 403);

  const newName = `Sảnh Kiểm Thử ${stamp}`;
  const emptyName = `Sảnh Trống ${stamp}`;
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

    // List from the menu.
    await click(page, '//a[normalize-space(.)="Sảnh tiệc"]');
    await page.waitForFunction(() => location.pathname === "/admin/halls", { timeout: 8000 }).catch(() => {});
    check("UI: the Sảnh tiệc menu opens /admin/halls", page.url().endsWith("/admin/halls"), page.url());
    check("UI: seeded halls are listed with price and slots", await waitText(page, "Sảnh Hoàng Gia") && (await rowText(page, "Sảnh Hoàng Gia")).includes("Trưa 11:00–14:00"));

    // Add: client validation first, then a real save.
    await page.click("#addHall");
    await dialogShown(page);
    await page.click("#saveHall");
    check("UI: an empty form is refused", await waitText(page, "Trường Tên sảnh là bắt buộc."));
    await page.type("#hallName", newName);
    await page.type("#hallMinCapacity", "150");
    await page.type("#hallMaxCapacity", "300");
    await page.type("#hallBasePrice", "42000000");
    await page.click("#hallSlotEvening"); // only the lunch slot
    await page.click("#saveHall");
    await dialogGone(page);
    const added = await rowText(page, newName);
    check("UI: the new hall appears with its price and only the lunch slot", added.includes(money(42000000)) && added.includes("Trưa") && !added.includes("Tối"), added);

    const halls = (await api(admin, "admin/halls")).body ?? [];
    const hall = halls.find((h) => h.name === newName);
    check("API: the hall is saved active with the standard lunch time", hall?.active && hall.slots.length === 1 && hall.slots[0].startTime.startsWith("11:00"), JSON.stringify(hall));
    const forManager = ((await api(manager, `halls?date=${isoIn(40)}`)).body ?? []).find((h) => h.name === newName);
    check("API: the Manager sees the new hall when signing", !!forManager && forManager.slots.length === 1);

    // Refusals.
    const dup = await api(admin, "admin/halls", "POST", { name: newName.toUpperCase(), minCapacity: 10, maxCapacity: 20, basePrice: 0, slots: ["Lunch"] });
    check("API: a taken name is refused (case ignored)", dup.status === 400 && /đã tồn tại/.test(dup.body?.message ?? ""), JSON.stringify(dup.body));
    const badCap = await api(admin, "admin/halls", "POST", { name: `${newName} B`, minCapacity: 300, maxCapacity: 100, basePrice: 0, slots: ["Lunch"] });
    check("API: max below min is refused", badCap.status === 400);
    const noSlot = await api(admin, "admin/halls", "POST", { name: `${newName} C`, minCapacity: 10, maxCapacity: 20, basePrice: 0, slots: [] });
    check("API: a hall without slots is refused", noSlot.status === 400);

    // Edit price in the UI; contracts signed afterwards use it.
    await click(page, `//tr[@data-hall="${newName}"]//button[normalize-space(.)="Sửa"]`);
    await dialogShown(page);
    await typeInto(page, "#hallBasePrice", "47000000");
    check("UI: the dialog says a new price only applies to later contracts", await waitText(page, "chỉ áp dụng cho hợp đồng ký sau"));
    await page.click("#saveHall");
    await dialogGone(page);
    check("UI: the row shows the new price", (await rowText(page, newName)).includes(money(47000000)));

    const catalog = (await api(manager, "catalog")).body ?? [];
    const service = catalog.find((c) => c.active && c.category !== "Sảnh");
    const frames = (await api(manager, "price-frames")).body ?? [];
    const frame = frames.find((f) => f.catalogItemId === Number(service?.id));
    // Signed through the accountant flow (payment flow step 2): draft, deposit request, cash deposit.
    const booked = await bookEvent(BASE, await accountantToken(BASE), {
      coupleName: "Khách Sảnh Mới", customerEmail: `hall${stamp}@example.com`, customerPhone: "0912345678", hall: newName, slot: "Lunch",
      eventDate: isoIn(40), baseValue: 0, depositAmount: 0,
      items: [{ catalogItemId: Number(service?.id), description: "", quantity: 1, unitPrice: frame ? frame.minPrice : service?.basePrice }],
    });
    const signed = { status: booked.status, body: { project: { id: booked.projectCode } } };
    check("API: a contract is signed in the new hall", booked.status === 200 && !!booked.projectCode, `${booked.step} ${booked.text?.slice(0, 300)}`);
    const hallLine = (await api(manager, `projects/${booked.projectCode}`)).body?.specification?.find((s) => s.description === `Thuê ${newName}`);
    check("API: its hall line uses the edited price", Number(hallLine?.unitPrice) === 47000000, JSON.stringify(hallLine));

    // A booked slot cannot be removed; a hall with an event to come cannot be turned off.
    const dropLunch = await api(admin, `admin/halls/${hall?.id}`, "PUT", { name: newName, minCapacity: 150, maxCapacity: 300, basePrice: 47000000, slots: ["Evening"] });
    check("API: removing a booked slot is refused", dropLunch.status === 400 && /ca Trưa/.test(dropLunch.body?.message ?? ""), JSON.stringify(dropLunch.body));
    const offBooked = await api(admin, `admin/halls/${hall?.id}/status`, "PUT", { active: false });
    check("API: a hall with an event to come cannot be turned off", offBooked.status === 400 && offBooked.body?.message?.includes(signed.body?.project?.id), JSON.stringify(offBooked.body));
    await page.reload({ waitUntil: "networkidle2" });
    await page.waitForSelector(`[data-hall="${newName}"]`, { timeout: 10000 });
    await page.click(`[data-hall="${newName}"] button:last-child`);
    await dialogShown(page);
    check("UI: the dialog explains the hall still has an event to come", await waitText(page, "1 sự kiện sắp diễn ra") && !(await page.$("#confirmHallStatus")));
    await click(page, '//div[@role="dialog"]//button[normalize-space(.)="Đóng"]');
    await dialogGone(page);

    // A hall with no event is turned off in the UI and disappears from new contracts.
    const empty = await api(admin, "admin/halls", "POST", { name: emptyName, minCapacity: 50, maxCapacity: 100, basePrice: 10000000, slots: ["Tối"] });
    check("API: a second hall is added", empty.status === 201, JSON.stringify(empty.body));
    await page.reload({ waitUntil: "networkidle2" });
    await page.waitForSelector(`[data-hall="${emptyName}"]`, { timeout: 10000 });
    await page.click(`[data-hall="${emptyName}"] button:last-child`);
    await dialogShown(page);
    await page.click("#confirmHallStatus");
    await dialogGone(page);
    await page.waitForFunction((n) => document.querySelector(`[data-hall="${n}"]`)?.innerText.includes("Ngừng hoạt động") &&
      document.querySelector(`[data-hall="${n}"] button:last-child`)?.innerText.includes("Mở lại"), { timeout: 8000 }, emptyName).catch(() => {});
    check("UI: the hall shows Ngừng hoạt động", (await rowText(page, emptyName)).includes("Mở lại"));
    const offered = ((await api(manager, `halls?date=${isoIn(40)}`)).body ?? []).some((h) => h.name === emptyName);
    check("API: a hall turned off is not offered for new contracts", !offered);
    const on = await api(admin, `admin/halls/${empty.body?.id}/status`, "PUT", { active: true });
    check("API: the hall can be turned on again", on.status === 200 && on.body?.active === true);
  } catch (e) {
    check("suite ran to the end", false, e.stack);
  } finally {
    check("no page errors", errors.length === 0, errors.join(" | "));
    await browser.close();
  }
  console.log(`${bad === 0 ? "all" : "some"} hall management checks passed (${bad} failed)`);
  process.exit(bad ? 1 : 0);
})();
