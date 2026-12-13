// Captures real screenshots of the React client for Report 3 (SRS v9), replacing the old hand-drawn mockup
// pages in WPSM_Report3_Screens.drawio. Runs against a throwaway database (wpsm_verify, per I-027/L-26) with
// the development seed: admin@test.local / manager@test.local / accountant@test.local (password in TEST_PW),
// seed customers use the fixed sample password Wedding2025! (already in DevelopmentDatabaseSeeder.cs, not a
// secret this script introduces). Never prints any password.
//
// Usage:
//   REACT_BASE=http://localhost:5320 TEST_PW=... node tools/e2e/screenshots.js
//
// Env vars (all optional except TEST_PW):
//   REACT_BASE        base URL of the running client+API (default http://localhost:5320)
//   TEST_PW           shared password for admin/manager/accountant seed accounts
//   ADMIN_EMAIL       default admin@test.local
//   MANAGER_EMAIL     default manager@test.local
//   ACCOUNTANT_EMAIL  default accountant@test.local
//   CUSTOMER_EMAIL    default khoaanh.wedding@gmail.com (seed customer, password fixed to Wedding2025!)
//   PROJECT_CODE      a Manager-side project code to open for the per-event screens (default WPSM-DEMO-02)
//   OUT_DIR           default .tmp_scratch/screenshots

const fs = require("fs");
const path = require("path");
const puppeteer = require("puppeteer-core");

const BASE = process.env.REACT_BASE || "http://localhost:5320";
const PW = process.env.TEST_PW;
const CUSTOMER_PW = "Wedding2025!";
const ADMIN_EMAIL = process.env.ADMIN_EMAIL || "admin@test.local";
const MANAGER_EMAIL = process.env.MANAGER_EMAIL || "manager@test.local";
const ACCOUNTANT_EMAIL = process.env.ACCOUNTANT_EMAIL || "accountant@test.local";
const CUSTOMER_EMAIL = process.env.CUSTOMER_EMAIL || "khoaanh.wedding@gmail.com";
const PROJECT_CODE = process.env.PROJECT_CODE || "WPSM-DEMO-02";
const OUT_DIR = process.env.OUT_DIR || path.join(__dirname, "..", "..", ".tmp_scratch", "screenshots");

if (!PW) {
  console.error("TEST_PW not set — see usage comment at top of this file.");
  process.exit(1);
}

fs.mkdirSync(OUT_DIR, { recursive: true });

const encode = (s) => encodeURIComponent(s);
const project = (tab) => `/manager/projects/${encode(PROJECT_CODE)}${tab ? `?tab=${tab}` : ""}`;

// One entry per screen that still has a real route. Code is the filename (matches the Screen Flow pages built
// in WPSM_Report3_Diagrams.drawio and the A-xx/M-xx/C-xx/G-xx decisions in DRIFT-REPORT3-4.md §5.7/§5.8).
const SCREENS = {
  // Global, captured once under the Manager login (same components for every role).
  "G-01-login": { role: "manager", path: "/login", skipLogin: true },
  "G-02-profile": { role: "manager", path: "/profile" },
  "G-04-notifications": { role: "manager", path: "/notifications" },

  // Admin
  "A-01-dashboard": { role: "admin", path: "/admin/dashboard" },
  "A-02-03-catalog": { role: "admin", path: "/admin/catalog" },
  "A-04-05-price-frames": { role: "admin", path: "/admin/price-frames" },
  "A-06-08-policies": { role: "admin", path: "/admin/policies" },
  "A-09-reports": { role: "admin", path: "/admin/reports" },
  "A-10-hall-utilization": { role: "admin", path: "/admin/reports/hall-utilization" },
  "A-11-net-revenue": { role: "admin", path: "/admin/reports/net-revenue" },
  "A-14-photo": { role: "admin", path: "/admin/photos/1" },
  "A-15-overdue-alerts": { role: "admin", path: "/admin/overdue-alerts" },
  "A-16-17-complaints": { role: "admin", path: "/admin/complaints" },
  "A-18-exception-requests": { role: "admin", path: "/admin/exception-requests" },
  "A-19-accounts": { role: "admin", path: "/admin/accounts" },
  "A-20-halls": { role: "admin", path: "/admin/halls" },
  "A-21-packages": { role: "admin", path: "/admin/packages" },
  "A-22-service-categories": { role: "admin", path: "/admin/service-categories" },
  "A-23-coordination-task-rules": { role: "admin", path: "/admin/coordination-task-rules" },
  "A-24-audit-logs": { role: "admin", path: "/admin/audit-logs" },
  "A-25-sepay-connection": { role: "admin", path: "/admin/sepay-connection" },
  "A-26-contracts": { role: "admin", path: "/admin/contracts" },
  "A-27-settlements": { role: "admin", path: "/admin/settlements" },
  "A-28-assignments": { role: "admin", path: "/admin/assignments" },
  "A-29-payment-issues": { role: "admin", path: "/admin/payment-issues" },
  "A-30-payment-account": { role: "admin", path: "/admin/payment-account" },
  "A-31-payment-logs": { role: "admin", path: "/admin/payment-logs" },
  "A-32-suppliers": { role: "admin", path: "/admin/suppliers" },
  "A-33-supplier-payments": { role: "admin", path: "/admin/supplier-payments" },
  "A-34-resources": { role: "admin", path: "/admin/resources" },
  "A-projects": { role: "admin", path: "/admin/projects" },

  // Accountant (same office() screens, own root; dashboard = contracts)
  "ACC-contracts": { role: "accountant", path: "/accountant/contracts" },
  "ACC-settlements": { role: "accountant", path: "/accountant/settlements" },
  "ACC-assignments": { role: "accountant", path: "/accountant/assignments" },
  "ACC-payment-issues": { role: "accountant", path: "/accountant/payment-issues" },
  "ACC-catalog": { role: "accountant", path: "/accountant/catalog" },
  "ACC-halls": { role: "accountant", path: "/accountant/halls" },
  "ACC-policies": { role: "accountant", path: "/accountant/policies" },
  "ACC-suppliers": { role: "accountant", path: "/accountant/suppliers" },
  "ACC-reports": { role: "accountant", path: "/accountant/reports" },

  // Manager
  "M-01-dashboard": { role: "manager", path: "/manager/dashboard" },
  "M-02-projects": { role: "manager", path: "/manager/projects" },
  "M-03-new-project": { role: "manager", path: "/manager/projects/new" },
  "M-04-project-hub": { role: "manager", path: project() },
  "M-06-16-specification": { role: "manager", path: project("specification") },
  "M-addons": { role: "manager", path: project("addons") },
  "M-suppliers": { role: "manager", path: project("suppliers") },
  "M-10-12-beo": { role: "manager", path: project("beo") },
  "M-11-department-sheets": { role: "manager", path: project("beo/department-sheets") },
  "M-13-14-payments": { role: "manager", path: project("payments") },
  "M-15-settlement-receipt": { role: "manager", path: project("payments/settlement-receipt") },
  "M-16-17-day-of": { role: "manager", path: project("day-of") },
  "M-resources": { role: "manager", path: project("resources") },
  "M-18-complaints": { role: "manager", path: project("complaints") },
  "M-21-resource-calendar": { role: "manager", path: "/manager/resource-calendar" },
  "M-23-overdue-alerts": { role: "manager", path: "/manager/overdue-alerts" },

  // Customer
  "C-01-overview": { role: "customer", path: "/customer/overview" },
  "C-contracts": { role: "customer", path: "/customer/contracts" },
  "C-event": { role: "customer", path: "/customer/event" },
  "C-10-payments": { role: "customer", path: "/customer/payments" },
  "C-11-live-photos": { role: "customer", path: "/customer/live-photos" },
  "C-12-post-event": { role: "customer", path: "/customer/post-event" },
  "C-13-ratings": { role: "customer", path: "/customer/post-event/ratings" },
  "C-14-complaints": { role: "customer", path: "/customer/complaints" },
  "C-15-new-complaint": { role: "customer", path: "/customer/complaints/new" },
};

const CREDS = {
  admin: [ADMIN_EMAIL, PW],
  manager: [MANAGER_EMAIL, PW],
  accountant: [ACCOUNTANT_EMAIL, PW],
  customer: [CUSTOMER_EMAIL, CUSTOMER_PW],
};

async function login(page, email, password) {
  await page.goto(`${BASE}/login`, { waitUntil: "networkidle0" });
  await page.waitForSelector("#email", { timeout: 15000 });
  await page.type("#email", email);
  await page.type("#password", password);
  const btn = await page.waitForSelector('::-p-xpath(//button[normalize-space(.)="Đăng nhập"])', { timeout: 15000 });
  await btn.click();
  await page.waitForNavigation({ waitUntil: "networkidle0", timeout: 20000 }).catch(() => {});
}

(async () => {
  const browser = await puppeteer.launch({
    executablePath: "C:/Program Files/Google/Chrome/Application/chrome.exe",
    headless: true,
    defaultViewport: { width: 1440, height: 900 },
  });

  const results = [];
  let currentRole = null;
  let page = await browser.newPage();

  for (const [code, spec] of Object.entries(SCREENS)) {
    try {
      if (spec.skipLogin) {
        await page.goto(`${BASE}${spec.path}`, { waitUntil: "networkidle0", timeout: 20000 });
        currentRole = null; // force re-login for the next screen
      } else {
        if (currentRole !== spec.role) {
          const [email, password] = CREDS[spec.role];
          await login(page, email, password);
          currentRole = spec.role;
        }
        await page.goto(`${BASE}${spec.path}`, { waitUntil: "networkidle0", timeout: 20000 });
        await page.waitForTimeout(500); // let MUI finish mounting/animating
      }
      const file = path.join(OUT_DIR, `${code}.png`);
      await page.screenshot({ path: file, fullPage: true });
      results.push({ code, ok: true, file });
      console.log(`OK   ${code}`);
    } catch (err) {
      results.push({ code, ok: false, error: String(err && err.message || err) });
      console.log(`FAIL ${code} ${err && err.message || err}`);
    }
  }

  await browser.close();

  const failed = results.filter((r) => !r.ok);
  console.log(`\n${results.length - failed.length}/${results.length} screenshots saved to ${OUT_DIR}`);
  if (failed.length) {
    console.log("Failed:", failed.map((f) => f.code).join(", "));
    process.exitCode = 1;
  }
})();
