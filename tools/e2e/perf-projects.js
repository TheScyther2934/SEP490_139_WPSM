// Performance regression guard for GET /projects and /bootstrap (I-040: ProjectReadModel.MapProjectsAsync used to load
// policies/assignments/tasks per event in a loop — N+1 — 9.2s for 50 events before the fix, 1.1s after). Seeds a batch of
// real events for the Manager (through the real contract-draft -> deposit -> cash pipeline, not raw SQL, so triggers/CHECKs
// stay honest) on a throwaway database, then times the list endpoints before and after. Fails if either endpoint grows
// much faster than linearly with the number of events, which is what an N+1 regression looks like.
const { bookEvent, call, accountantToken } = require("./lib/book");
const BASE = process.env.REACT_BASE || "http://localhost:5320";
const PW = process.env.TEST_PW;
const BATCH = Number(process.env.PERF_BATCH || 40);
let bad = 0;
const check = (name, ok, detail = "") => { if (!ok) bad++; console.log(`${ok ? "PASS" : "FAIL"} ${name} ${ok ? "" : detail}`); };
const token = async (email, password = PW) => {
  const r = await fetch(`${BASE}/api/wpsm/auth/token`, { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ email, password }) });
  return (await r.json().catch(() => null))?.accessToken;
};
const isoIn = (days) => { const d = new Date(); d.setDate(d.getDate() + days); return d.toISOString().slice(0, 10); };

async function timeIt(label, fn) {
  const t0 = Date.now();
  const result = await fn();
  const ms = Date.now() - t0;
  console.log(`TIME ${label}: ${ms}ms`);
  return { ms, result };
}

(async () => {
  const manager = await token("manager@test.local");
  const acct = await accountantToken(BASE);
  check("setup: manager and accountant sign in", !!manager && !!acct);

  const { ms: beforeProjectsMs, result: before } = await timeIt("GET /projects (before seeding)", () => call(BASE, manager, "projects"));
  const baseline = before.body?.length ?? 0;
  check("setup: GET /projects responds", before.status === 200, before.text?.slice(0, 200));

  console.log(`NOTE seeding ${BATCH} events for manager@test.local through the real draft -> deposit -> cash pipeline...`);
  const stamp = Date.now().toString().slice(-6);
  let seeded = 0;
  for (let i = 0; i < BATCH; i++) {
    const day = isoIn(15 + i); // one event per day, within the 90-day booking window: never collides with another seeded event on the same hall/slot
    const halls = (await call(BASE, acct, `halls?date=${day}`)).body ?? [];
    const hall = halls.filter((h) => h.slots.some((s) => s.available)).sort((a, b) => a.maxTables - b.maxTables)[0];
    if (!hall) continue;
    const slot = hall.slots.find((s) => s.available);
    const combo = ((await call(BASE, acct, "packages")).body ?? []).find((c) => c.packageId === hall.suggestedPackageId);
    const booked = await bookEvent(BASE, acct, {
      coupleName: `Khách Perf ${stamp}-${i}`, customerEmail: `perf${stamp}${i}@example.com`, customerPhone: "0912345678",
      hall: hall.name, slot: slot.slotName, eventDate: day, baseValue: 0, depositAmount: 0, packageId: combo?.packageId, tableCount: hall.minTables,
      items: (combo?.items ?? []).map((it) => ({ catalogItemId: it.catalogItemId, description: it.name, quantity: it.perTable ? it.quantity * hall.minTables : it.quantity, unitPrice: it.unitPrice })),
    }, { accept: false });
    if (booked.projectCode) seeded++;
    else { console.log(`NOTE event ${i} failed at step ${booked.step}: ${booked.text?.slice(0, 150)}`); break; }
  }
  check(`setup: seeded at least ${Math.floor(BATCH * 0.8)}/${BATCH} events`, seeded >= BATCH * 0.8, `seeded=${seeded}`);

  const { ms: afterProjectsMs, result: after } = await timeIt("GET /projects (after seeding)", () => call(BASE, manager, "projects"));
  const afterCount = after.body?.length ?? 0;
  check(`API: GET /projects now lists ~${baseline + seeded} events`, afterCount >= baseline + seeded - 1, `count=${afterCount}`);

  const { ms: bootstrapMs } = await timeIt("GET /bootstrap (after seeding)", () => call(BASE, manager, "bootstrap"));

  // N+1 looks like time-per-event staying roughly constant (dozens of ms) as count grows, instead of the whole call
  // staying flat (a handful of batched queries regardless of N). Guard both an absolute ceiling and a per-event ceiling.
  const msPerEvent = afterCount > 0 ? afterProjectsMs / afterCount : afterProjectsMs;
  check("PERF: GET /projects stays under 3s total even with the seeded batch", afterProjectsMs < 3000, `${afterProjectsMs}ms for ${afterCount} events`);
  check("PERF: GET /projects stays under ~40ms/event (I-040 regression guard)", msPerEvent < 40, `${msPerEvent.toFixed(1)}ms/event`);
  check("PERF: GET /bootstrap stays under 3s with the seeded batch", bootstrapMs < 3000, `${bootstrapMs}ms`);
  console.log(`NOTE baseline GET /projects was ${beforeProjectsMs}ms for ${baseline} events; now ${afterProjectsMs}ms for ${afterCount} events (${msPerEvent.toFixed(1)}ms/event)`);

  console.log(bad ? `${bad} check(s) failed` : "all checks passed");
})().catch((e) => { console.error(e); process.exit(1); });
