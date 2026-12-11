import http from 'k6/http';
import { check, group, sleep } from 'k6';
import { Trend } from 'k6/metrics';

const BASE_URL = __ENV.BASE_URL || 'http://localhost:5199';
const MANAGER_EMAIL = __ENV.MANAGER_EMAIL || 'manager@load.local';
const ADMIN_EMAIL = __ENV.ADMIN_EMAIL || 'admin@load.local';
const PASSWORD = __ENV.TEST_PASSWORD || 'LoadTestPassword123!';

// Tách Trend riêng cho từng API để đo chính xác độ trễ của mỗi endpoint
const tBootstrap = new Trend('perf_bootstrap', true);
const tManagerDashboard = new Trend('perf_manager_dashboard', true);
const tProjects = new Trend('perf_projects', true);
const tHalls = new Trend('perf_halls', true);
const tPackages = new Trend('perf_packages', true);
const tBeoPdf = new Trend('perf_beo_pdf', true);
const tAdminDashboard = new Trend('perf_admin_dashboard', true);
const tAdminReports = new Trend('perf_admin_reports', true);
const tAdminProjects = new Trend('perf_admin_projects', true);
const tAuditLogs = new Trend('perf_audit_logs', true);
const tAuditExport = new Trend('perf_audit_export', true);

export const options = {
  // Tải ổn định vừa phải (15 VUs) để đo hiệu năng sạch của từng API, không bị nghẽn ảo do quá tải
  stages: [
    { duration: '15s', target: 15 },
    { duration: '1m',  target: 15 },
    { duration: '15s', target: 0 },
  ],
  thresholds: {
    http_req_failed: ['rate<0.01'],
    perf_halls: ['p(95)<200'],
    perf_packages: ['p(95)<200'],
    perf_projects: ['p(95)<300'],
    perf_bootstrap: ['p(95)<500'],
    perf_manager_dashboard: ['p(95)<500'],
    perf_admin_dashboard: ['p(95)<500'],
    perf_admin_reports: ['p(95)<500'],
    perf_admin_projects: ['p(95)<400'],
    perf_audit_logs: ['p(95)<400'],
    perf_audit_export: ['p(95)<1000'],
    perf_beo_pdf: ['p(95)<1500'],
  },
};

function login(email, password) {
  const res = http.post(
    `${BASE_URL}/api/wpsm/auth/token`,
    JSON.stringify({ email, password }),
    { headers: { 'Content-Type': 'application/json' } }
  );
  const ok = check(res, {
    [`login ${email} 200`]: (r) => r.status === 200 && Boolean(r.json('accessToken')),
  });
  if (!ok) {
    throw new Error(`Login thất bại cho ${email} (${res.status}): ${res.body}`);
  }
  return res.json('accessToken');
}

export function setup() {
  const managerToken = login(MANAGER_EMAIL, PASSWORD);
  const adminToken = login(ADMIN_EMAIL, PASSWORD);

  // Lấy 1 mã sự kiện thực tế từ DB để test xuất PDF BEO
  const projectsRes = http.get(`${BASE_URL}/api/wpsm/projects`, {
    headers: { Authorization: `Bearer ${managerToken}` },
  });
  let sampleProjectCode = 'WPSM-2026-014';
  if (projectsRes.status === 200) {
    const list = projectsRes.json();
    if (Array.isArray(list) && list.length > 0 && list[0].id) {
      sampleProjectCode = list[0].id;
    }
  }

  return { managerToken, adminToken, sampleProjectCode };
}

export default function (data) {
  const mgrParams = { headers: { Authorization: `Bearer ${data.managerToken}` } };
  const admParams = { headers: { Authorization: `Bearer ${data.adminToken}` } };

  group('Manager APIs', () => {
    let r = http.get(`${BASE_URL}/api/wpsm/bootstrap`, mgrParams);
    tBootstrap.add(r.timings.duration);
    check(r, { 'bootstrap 200': (x) => x.status === 200 });

    r = http.get(`${BASE_URL}/api/wpsm/manager/dashboard`, mgrParams);
    tManagerDashboard.add(r.timings.duration);
    check(r, { 'manager dashboard 200': (x) => x.status === 200 });

    r = http.get(`${BASE_URL}/api/wpsm/projects`, mgrParams);
    tProjects.add(r.timings.duration);
    check(r, { 'projects 200': (x) => x.status === 200 });

    r = http.get(`${BASE_URL}/api/wpsm/halls`, mgrParams);
    tHalls.add(r.timings.duration);
    check(r, { 'halls 200': (x) => x.status === 200 });

    r = http.get(`${BASE_URL}/api/wpsm/packages`, mgrParams);
    tPackages.add(r.timings.duration);
    check(r, { 'packages 200': (x) => x.status === 200 });

    r = http.get(
      `${BASE_URL}/api/wpsm/projects/${encodeURIComponent(data.sampleProjectCode)}/beo/department-sheets/Kitchen/pdf`,
      mgrParams
    );
    tBeoPdf.add(r.timings.duration);
    check(r, { 'beo pdf 200': (x) => x.status === 200 });
  });

  group('Admin & Report APIs', () => {
    let r = http.get(`${BASE_URL}/api/wpsm/admin/dashboard`, admParams);
    tAdminDashboard.add(r.timings.duration);
    check(r, { 'admin dashboard 200': (x) => x.status === 200 });

    r = http.get(`${BASE_URL}/api/wpsm/admin/reports?from=2026-01-01&to=2027-12-31`, admParams);
    tAdminReports.add(r.timings.duration);
    check(r, { 'admin reports 200': (x) => x.status === 200 });

    r = http.get(`${BASE_URL}/api/wpsm/admin/projects?page=1&pageSize=20`, admParams);
    tAdminProjects.add(r.timings.duration);
    check(r, { 'admin projects 200': (x) => x.status === 200 });

    r = http.get(`${BASE_URL}/api/wpsm/admin/audit-logs?page=1&pageSize=25`, admParams);
    tAuditLogs.add(r.timings.duration);
    check(r, { 'audit logs 200': (x) => x.status === 200 });

    r = http.get(`${BASE_URL}/api/wpsm/admin/audit-logs/export`, admParams);
    tAuditExport.add(r.timings.duration);
    check(r, { 'audit export 200': (x) => x.status === 200 });
  });

  sleep(0.5);
}
