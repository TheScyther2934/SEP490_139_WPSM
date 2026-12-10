// Flow 6 (khiếu nại, đánh giá sau tiệc) on PostgreSQL, pure API (this wpsm_verify build does not serve the React app),
// focused on data-error-prone edge cases: status gating (GBR-10, chỉ đánh giá sau tất toán; chỉ khiếu nại sau khi diễn ra),
// immutable ratings (MSG26), complaint state machine (Open -> Resolved | Escalated -> Resolved by Admin), text length bounds.
// Runs on a throwaway database with the development seed (admin@test.local, manager@test.local, accountant@test.local,
// password in TEST_PW; seed customers use Wedding2025!). Advances WPSM-DEMO-03 (Completed, 3 days past, deposit paid) to
// Settled via the settlement request's cash path (no SePay webhook needed) so ratings become allowed.
// Run beo-suppliers.js first on the same database (I-049): it freezes a coordination sheet on WPSM-DEMO-02,
// which this script's "foreign beoId" check (line ~80) needs to already exist.
const BASE = process.env.REACT_BASE || "http://localhost:5320";
const PW = process.env.TEST_PW;
const EVENT = "WPSM-DEMO-03";
const CUSTOMER = "khoaanh.wedding@gmail.com";
const CUSTOMER_PW = "Wedding2025!";
// A second event/customer still Locked (hasn't happened, not settled): for the "wrong status" edge cases.
const OTHER_EVENT = "WPSM-DEMO-02";
const OTHER_CUSTOMER = "thinhtran.cuoi@gmail.com";
let bad = 0;
const check = (name, ok, detail = "") => { if (!ok) bad++; console.log(`${ok ? "PASS" : "FAIL"} ${name} ${ok ? "" : detail}`); };

async function api(token, p, method = "GET", body) {
  const isForm = body instanceof FormData;
  const r = await fetch(`${BASE}/api/wpsm/${p}`, {
    method,
    headers: { ...(token ? { Authorization: `Bearer ${token}` } : {}), ...(body && !isForm ? { "Content-Type": "application/json" } : {}) },
    body: body ? (isForm ? body : JSON.stringify(body)) : undefined,
  });
  const text = await r.text();
  let json = null;
  try { json = JSON.parse(text); } catch { /* empty body */ }
  return { status: r.status, body: json, text };
}
const token = async (email, password = PW) => (await api(null, "auth/token", "POST", { email, password })).body?.accessToken;
const cashForm = (amount, note = "e2e cash") => { const f = new FormData(); f.append("amount", String(amount)); f.append("note", note); return f; };

(async () => {
  const admin = await token("admin@test.local");
  const manager = await token("manager@test.local");
  const accountant = await token("accountant@test.local");
  const customer = await token(CUSTOMER, CUSTOMER_PW);
  const otherCustomer = await token(OTHER_CUSTOMER, CUSTOMER_PW);
  check("setup: admin, manager, accountant and both customers sign in", !!admin && !!manager && !!accountant && !!customer && !!otherCustomer);

  // --- Edge cases that need the event NOT yet settled: wrong status for rating/complaint ---
  const otherSummary = (await api(otherCustomer, `customer/post-event?projectCode=${OTHER_EVENT}`)).body;
  check("setup: the other event is not settled/completed yet (Locked)", otherSummary?.projectStatus === "Locked" && otherSummary?.canRate === false, JSON.stringify(otherSummary?.projectStatus));
  const earlyRating = await api(otherCustomer, "customer/ratings", "POST",
    { projectCode: OTHER_EVENT, ratings: [{ module: "Hall", stars: 5 }, { module: "Menu", stars: 5 }, { module: "Decor", stars: 5 }, { module: "MC", stars: 5 }] });
  check("API: rating a Locked (not yet settled) event is refused (GBR-10)", earlyRating.status === 400, earlyRating.text.slice(0, 200));
  const earlyComplaint = await api(otherCustomer, "customer/complaints", "POST", { projectCode: OTHER_EVENT, description: "Sự kiện chưa diễn ra" });
  check("API: filing a complaint before the event took place is refused", earlyComplaint.status === 400, earlyComplaint.text.slice(0, 200));

  // --- Advance WPSM-DEMO-03 to Settled (cash path, no webhook needed) ---
  const account = (await api(admin, "admin/payment-accounts")).body?.active
    ?? (await api(admin, "admin/payment-account", "PUT", { bankBin: "970436", accountNumber: "9999000111", accountHolder: "Cong ty e2e" })).body?.active;
  check("setup: a receiving account exists", !!account, "admin/payment-account PUT failed");
  const before = (await api(manager, `projects/${EVENT}/payments`)).body;
  const due = before?.summary?.outstandingBalance;
  check("setup: the seeded event is held, deposit paid, money left to collect", before?.summary?.isEventCompleted && !before?.summary?.isSettled && due > 0, JSON.stringify(before?.summary));
  check("API: the Accountant cannot report the event operated (403)", (await api(accountant, `projects/${EVENT}/settlement/report-done`, "POST", {})).status === 403);
  const reported = await api(manager, `projects/${EVENT}/settlement/report-done`, "POST", { note: "e2e: đã điều hành xong" });
  check("API: the Manager reports the event operated", reported.status === 200, reported.text.slice(0, 200));
  const request = (await api(manager, `projects/${EVENT}/settlement/request`)).body;
  check("setup: a Draft settlement request exists for the full remainder", request?.status === "Draft" && request?.amount === due, JSON.stringify(request));
  const approved = await api(accountant, `admin/settlements/${request?.id}/approve`, "POST");
  check("API: the Accountant approves and sends it to the customer", approved.status === 200, approved.text.slice(0, 200));
  const wrongAmount = await api(accountant, `admin/settlements/${request?.id}/cash`, "POST", cashForm(due - 1000));
  check("API: cash for the wrong amount is refused", wrongAmount.status === 400, wrongAmount.text.slice(0, 200));
  const cash = await api(accountant, `admin/settlements/${request?.id}/cash`, "POST", cashForm(due));
  check("API: the exact cash amount settles the event", cash.status === 200, cash.text.slice(0, 200));
  const after = (await api(manager, `projects/${EVENT}/payments`)).body;
  check("setup: the event is now Settled", after?.summary?.isSettled === true, JSON.stringify(after?.summary));

  // --- Complaints: validation, then the Open -> Resolved and Open -> Escalated -> Resolved(Admin) state machines ---
  const managerFilesAsCustomer = await api(manager, "customer/complaints", "POST", { projectCode: EVENT, description: "x" });
  check("API: the Manager role cannot call the customer file-complaint endpoint (403)", managerFilesAsCustomer.status === 403, `status=${managerFilesAsCustomer.status}`);
  const emptyDesc = await api(customer, "customer/complaints", "POST", { projectCode: EVENT, description: "   " });
  check("API: an empty (whitespace-only) complaint description is refused (MSG25)", emptyDesc.status === 400, emptyDesc.text.slice(0, 200));
  const tooLongDesc = await api(customer, "customer/complaints", "POST", { projectCode: EVENT, description: "x".repeat(1001) });
  check("API: a complaint description over 1000 chars is refused", tooLongDesc.status === 400, tooLongDesc.text.slice(0, 200));
  const otherBeo = (await api(manager, `projects/${OTHER_EVENT}/beo`)).body;
  const foreignBeo = await api(customer, "customer/complaints", "POST", { projectCode: EVENT, beoId: otherBeo?.beoId, description: "BEO của sự kiện khác" });
  check("API: a beoId belonging to another event is refused", foreignBeo.status === 400, foreignBeo.text.slice(0, 200));

  const filed = await api(customer, "customer/complaints", "POST", { projectCode: EVENT, description: "Trang trí sân khấu không đúng như thoả thuận ban đầu" });
  check("API: a valid complaint is filed, Open", filed.status === 201 && filed.body?.status === "Open", filed.text.slice(0, 200));
  const code1 = filed.body?.complaintCode;
  check("API: the manager sees the new complaint", ((await api(manager, `manager/complaints?projectCode=${EVENT}`)).body ?? []).some((c) => c.complaintCode === code1));

  const emptyResolveNote = await api(manager, `manager/complaints/${code1}/action`, "POST", { action: "Resolve", note: "   " });
  check("API: resolving with a blank note is refused", emptyResolveNote.status === 400, emptyResolveNote.text.slice(0, 200));
  const badAction = await api(manager, `manager/complaints/${code1}/action`, "POST", { action: "Delete", note: "x" });
  check("API: an invalid action is refused", badAction.status === 400, badAction.text.slice(0, 200));
  const resolved = await api(manager, `manager/complaints/${code1}/action`, "POST", { action: "Resolve", note: "Đã làm lại trang trí sân khấu đúng mẫu đã thoả thuận" });
  check("API: the manager resolves the complaint", resolved.status === 200 && resolved.body?.status === "Resolved", resolved.text.slice(0, 200));
  const resolveAgain = await api(manager, `manager/complaints/${code1}/action`, "POST", { action: "Resolve", note: "lần nữa" });
  check("API: acting on an already-Resolved complaint is refused", resolveAgain.status === 400, resolveAgain.text.slice(0, 200));

  const filed2 = await api(customer, "customer/complaints", "POST", { projectCode: EVENT, description: "Món ăn không đúng thực đơn đã chốt, cần Admin xem lại" });
  const code2 = filed2.body?.complaintCode;
  check("API: a second complaint is filed", filed2.status === 201, filed2.text.slice(0, 200));
  const escalateTooLong = await api(manager, `manager/complaints/${code2}/action`, "POST", { action: "Escalate", note: "x".repeat(501) });
  check("API: an escalation note over 500 chars is refused", escalateTooLong.status === 400, escalateTooLong.text.slice(0, 200));
  const escalated = await api(manager, `manager/complaints/${code2}/action`, "POST", { action: "Escalate", note: "Vượt thẩm quyền, cần Admin quyết định bồi thường" });
  check("API: the manager escalates the complaint", escalated.status === 200 && escalated.body?.status === "Escalated", escalated.text.slice(0, 200));
  const actOnEscalated = await api(manager, `manager/complaints/${code2}/action`, "POST", { action: "Resolve", note: "x" });
  check("API: the manager cannot act on an already-Escalated complaint", actOnEscalated.status === 400, actOnEscalated.text.slice(0, 200));

  const escalatedList = (await api(admin, "admin/complaints")).body ?? [];
  const adminItem = escalatedList.find((c) => c.code === code2);
  check("API: the Admin sees the escalated complaint", !!adminItem, JSON.stringify(escalatedList.map((c) => c.code)));
  const emptyDecision = await api(admin, `admin/complaints/${adminItem?.complaintId}/resolve`, "POST", { decision: "  " });
  check("API: an empty Admin decision is refused", emptyDecision.status === 400, emptyDecision.text.slice(0, 200));
  const managerResolves = await api(manager, `admin/complaints/${adminItem?.complaintId}/resolve`, "POST", { decision: "x" });
  check("API: the Manager role cannot call the Admin resolve endpoint (403)", managerResolves.status === 403, `status=${managerResolves.status}`);
  const adminResolved = await api(admin, `admin/complaints/${adminItem?.complaintId}/resolve`, "POST", { decision: "Đồng ý giảm 5% giá trị hợp đồng phần thực đơn, đã thông báo quản lý và khách" });
  check("API: the Admin resolves the escalated complaint", adminResolved.status === 204, `status=${adminResolved.status}`);
  const afterAdmin = await api(customer, `customer/complaints/${code2}`);
  check("API: the customer sees it Resolved with the Admin's decision", afterAdmin.body?.status === "Resolved" && afterAdmin.body?.resolutionNote?.includes("5%"), JSON.stringify(afterAdmin.body));

  // --- Ratings: the 4-module shape, bounds, and immutability (MSG26) ---
  const missingModule = await api(customer, "customer/ratings", "POST",
    { projectCode: EVENT, ratings: [{ module: "Hall", stars: 5 }, { module: "Menu", stars: 4 }, { module: "Decor", stars: 4 }] });
  check("API: fewer than 4 modules is refused (MSG16)", missingModule.status === 400, missingModule.text.slice(0, 200));
  const badModuleName = await api(customer, "customer/ratings", "POST",
    { projectCode: EVENT, ratings: [{ module: "Hall", stars: 5 }, { module: "Menu", stars: 4 }, { module: "Decor", stars: 4 }, { module: "Catering", stars: 4 }] });
  check("API: an unknown module name is refused", badModuleName.status === 400, badModuleName.text.slice(0, 200));
  const starsOutOfRange = await api(customer, "customer/ratings", "POST",
    { projectCode: EVENT, ratings: [{ module: "Hall", stars: 0 }, { module: "Menu", stars: 4 }, { module: "Decor", stars: 4 }, { module: "MC", stars: 4 }] });
  check("API: stars = 0 is refused (must be 1-5)", starsOutOfRange.status === 400, starsOutOfRange.text.slice(0, 200));
  const starsTooHigh = await api(customer, "customer/ratings", "POST",
    { projectCode: EVENT, ratings: [{ module: "Hall", stars: 5 }, { module: "Menu", stars: 4 }, { module: "Decor", stars: 4 }, { module: "MC", stars: 6 }] });
  check("API: stars = 6 is refused", starsTooHigh.status === 400, starsTooHigh.text.slice(0, 200));
  const commentTooLong = await api(customer, "customer/ratings", "POST",
    { projectCode: EVENT, ratings: [{ module: "Hall", stars: 5, comment: "x".repeat(501) }, { module: "Menu", stars: 4 }, { module: "Decor", stars: 4 }, { module: "MC", stars: 4 }] });
  check("API: a rating comment over 500 chars is refused", commentTooLong.status === 400, commentTooLong.text.slice(0, 200));

  const goodRatings = await api(customer, "customer/ratings", "POST", { projectCode: EVENT, ratings: [
    { module: "Hall", stars: 5, comment: "Sảnh đẹp, rộng rãi" },
    { module: "Menu", stars: 4, comment: "Món ngon, hơi mặn 1 món" },
    { module: "Decor", stars: 5, comment: null },
    { module: "MC", stars: 4, comment: "" },
  ] });
  check("API: 4 valid ratings are submitted", goodRatings.status === 200 && goodRatings.body?.ratings?.length === 4, goodRatings.text.slice(0, 300));
  const resubmit = await api(customer, "customer/ratings", "POST", { projectCode: EVENT, ratings: [
    { module: "Hall", stars: 1 }, { module: "Menu", stars: 1 }, { module: "Decor", stars: 1 }, { module: "MC", stars: 1 },
  ] });
  check("API: resubmitting ratings is refused (GBR-10 / MSG26, immutable)", resubmit.status === 400, resubmit.text.slice(0, 200));
  const finalSummary = (await api(customer, `customer/post-event?projectCode=${EVENT}`)).body;
  check("API: the stored ratings are the first submission, not the rejected resubmit",
    finalSummary?.ratings?.find((r) => r.module === "Hall")?.stars === 5, JSON.stringify(finalSummary?.ratings));

  console.log(bad ? `${bad} check(s) failed` : "all checks passed");
})().catch((e) => { console.error(e); process.exit(1); });
