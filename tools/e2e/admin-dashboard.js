// I-031: on the Admin dashboard (A-01) the "upcoming events (30 days)" card could not be clicked. SRS 10.1: each KPI card opens its
// detail screen. The card now opens the event list filtered on events being prepared (Adjusting or Locked) from today to today + 30,
// and the list shows exactly as many events as the card counts.
// Runs against an API with the development seed on a throwaway database:
//   REACT_BASE=http://localhost:5400 ADMIN_EMAIL=... ADMIN_PW=... node tools/e2e/admin-dashboard.js
const puppeteer = require("puppeteer-core");
const BASE = process.env.REACT_BASE || "http://localhost:5400";
let bad = 0;
const check = (name, ok, detail = "") => { if (!ok) bad++; console.log(`${ok ? "PASS" : "FAIL"} ${name} ${ok ? "" : detail}`); };

(async () => {
  const browser = await puppeteer.launch({ executablePath: "C:/Program Files/Google/Chrome/Application/chrome.exe", headless: true, defaultViewport: { width: 1440, height: 1000 } });
  const errors = [];
  try {
    const page = await browser.newPage();
    page.on("pageerror", (e) => errors.push(e.message));
    await page.goto(`${BASE}/login`, { waitUntil: "networkidle2" });
    await page.type("#email", process.env.ADMIN_EMAIL);
    await page.type("#password", process.env.ADMIN_PW);
    await (await page.waitForSelector('::-p-xpath(//button[normalize-space(.)="Đăng nhập"])')).click();
    await page.waitForFunction(() => location.pathname.startsWith("/admin"), { timeout: 20000 });
    await page.goto(`${BASE}/admin/dashboard`, { waitUntil: "networkidle2" });
    await page.waitForSelector("#a01Kpis", { timeout: 20000 });

    // The card is a link now (real click, not $eval: L-14).
    const card = await page.waitForSelector('::-p-xpath(//div[@id="a01Kpis"]//a[contains(., "Sự kiện sắp tới")])', { timeout: 5000 }).catch(() => null);
    check("upcoming events card is a link", !!card);
    if (!card) return;
    const count = Number(await card.evaluate((a) => [...a.querySelectorAll("p")].pop().textContent.replace(/\D/g, "")));
    await card.click();
    await page.waitForFunction(() => location.pathname === "/admin/projects", { timeout: 10000 });
    const url = new URL(page.url());
    const iso = (d) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
    const today = new Date();
    const until = new Date(today.getFullYear(), today.getMonth(), today.getDate() + 30);
    check("opens the event list filtered on events being prepared in the next 30 days",
      url.searchParams.get("status") === "Active" && url.searchParams.get("from") === iso(today) && url.searchParams.get("to") === iso(until)
      && url.searchParams.get("sort") === "eventDate", url.search);

    await page.waitForFunction(() => /\d+ sự kiện khớp bộ lọc/.test(document.body.innerText), { timeout: 20000 });
    const body = await page.evaluate(() => document.body.innerText);
    const total = Number(body.match(/(\d+) sự kiện khớp bộ lọc/)[1]);
    check("list shows as many events as the card counts", total === count, `card ${count}, list ${total}`);
    check("status filter shows its label", body.includes("Đang chuẩn bị (điều chỉnh, đã chốt)"));
    check("no cancelled or closed event in the list", !/Đã hủy|Đã đóng/.test(body.split("khớp bộ lọc")[1] ?? ""));
    check("no page error", errors.length === 0, errors.join(" | "));
  } finally {
    await browser.close();
  }
  console.log(bad === 0 ? "ALL PASS" : `${bad} FAILED`);
  process.exit(bad === 0 ? 0 : 1);
})();
