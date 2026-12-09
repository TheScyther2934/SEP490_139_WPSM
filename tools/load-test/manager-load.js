import http from 'k6/http';
import { check, group, sleep } from 'k6';

const BASE_URL = __ENV.BASE_URL || 'http://localhost:5128';
const EMAIL = __ENV.TEST_EMAIL || 'manager@load.local';
const PASSWORD = __ENV.TEST_PASSWORD || 'LoadTestPassword123!';

export const options = {
  stages: [
    { duration: '30s', target: 10 },  // Warm-up: 10 VUs
    { duration: '1m',  target: 30 },  // Tải vừa: 30 VUs
    { duration: '1m',  target: 60 },  // Tải cao: 60 VUs
    { duration: '1m',  target: 100 }, // Đỉnh tải: 100 VUs
    { duration: '30s', target: 0 },   // Hạ tải
  ],
  thresholds: {
    http_req_failed: ['rate<0.01'],     // Tỷ lệ lỗi < 1%
    http_req_duration: ['p(95)<500'],   // 95% request < 500ms
  },
};

// Đăng nhập 1 lần để lấy JWT token (tránh chạm Rate Limit 5 lần/phút của /auth/token)
export function setup() {
  const res = http.post(
    `${BASE_URL}/api/wpsm/auth/token`,
    JSON.stringify({ email: EMAIL, password: PASSWORD }),
    { headers: { 'Content-Type': 'application/json' } }
  );

  const ok = check(res, {
    'login status 200': (r) => r.status === 200,
    'has accessToken': (r) => Boolean(r.json('accessToken')),
  });

  if (!ok) {
    throw new Error(`Login thất bại (${res.status}): ${res.body}`);
  }

  return { token: res.json('accessToken') };
}

export default function (data) {
  const params = {
    headers: {
      Authorization: `Bearer ${data.token}`,
    },
  };

  group('Manager Portal Read Flow', () => {
    const bootstrap = http.get(`${BASE_URL}/api/wpsm/bootstrap`, params);
    check(bootstrap, { 'bootstrap 200': (r) => r.status === 200 });

    const dashboard = http.get(`${BASE_URL}/api/wpsm/manager/dashboard`, params);
    check(dashboard, { 'dashboard 200': (r) => r.status === 200 });

    const projects = http.get(`${BASE_URL}/api/wpsm/projects`, params);
    check(projects, { 'projects 200': (r) => r.status === 200 });

    const halls = http.get(`${BASE_URL}/api/wpsm/halls`, params);
    check(halls, { 'halls 200': (r) => r.status === 200 });

    const packages = http.get(`${BASE_URL}/api/wpsm/packages`, params);
    check(packages, { 'packages 200': (r) => r.status === 200 });

    const profile = http.get(`${BASE_URL}/api/wpsm/profile`, params);
    check(profile, { 'profile 200': (r) => r.status === 200 });
  });

  sleep(1);
}
