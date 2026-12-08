// Signing an event the way it works since step 2 of the payment flow: the Accountant saves a contract draft, issues the deposit
// request (hall held 3 days) and confirms the cash deposit with a photo of the signed contract; only then the event exists.
// Used by the suites that need an event (they used to call POST /projects as the Manager, which is gone).
//
//   const { bookEvent, accountantToken } = require("./lib/book");
//   const { status, projectCode, body } = await bookEvent(BASE, await accountantToken(BASE), contract, { managerEmail: "manager@test.local" });
//
// Only the Accountant writes contracts (the Admin reads them): accountantToken signs in accountant@test.local (seeded by
// Wpsm__Seed__Accountant__Email, password TEST_PW) once per base URL.
//
// `contract` is the former POST /projects body (coupleName, customerEmail, customerPhone, hall, slot, eventDate, depositAmount, items,
// packageId, tableCount). On a refusal the status and message of the failing step are returned, so the suites can still check rules.

// 1x1 PNG: the signed contract photo of the tests.
const PNG = Buffer.from("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=", "base64");

async function call(base, token, path, method = "GET", body) {
  const isForm = body instanceof FormData;
  const r = await fetch(`${base}/api/wpsm/${path}`, {
    method,
    headers: { Authorization: `Bearer ${token}`, ...(body && !isForm ? { "Content-Type": "application/json" } : {}) },
    body: body ? (isForm ? body : JSON.stringify(body)) : undefined,
  });
  const text = await r.text();
  let json = null;
  try { json = JSON.parse(text); } catch { /* empty body */ }
  return { status: r.status, body: json, text };
}

async function managerId(base, accountant, email) {
  const list = (await call(base, accountant, "admin/contract-drafts/managers")).body ?? [];
  return (list.find((m) => m.email === email) ?? list[0])?.id;
}

/** Draft only (holds nothing). Returns { status, body, text, id }. */
async function saveDraft(base, accountant, contract, { managerEmail = "manager@test.local", note = null } = {}) {
  const res = await call(base, accountant, "admin/contract-drafts", "POST",
    { contract, managerId: await managerId(base, accountant, managerEmail), note });
  return { ...res, id: res.body?.summary?.id };
}

async function confirmCash(base, accountant, draftId, note = "e2e") {
  const form = new FormData();
  form.append("method", "Cash");
  form.append("note", note);
  form.append("signedContract", new Blob([PNG], { type: "image/png" }), "hop-dong-da-ky.png");
  return call(base, accountant, `admin/contract-drafts/${draftId}/confirm`, "POST", form);
}

/** The Manager accepts the event they were given (step 5: nothing can be changed before). Signs in with TEST_PW; returns the HTTP status. */
async function acceptAssignment(base, projectCode, managerEmail = "manager@test.local", password = process.env.TEST_PW) {
  const r = await fetch(`${base}/api/wpsm/auth/token`, { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ email: managerEmail, password }) });
  const token = (await r.json().catch(() => null))?.accessToken;
  return (await call(base, token, `projects/${encodeURIComponent(projectCode)}/assignment/accept`, "POST")).status;
}

/**
 * Draft → deposit request → cash deposit confirmed → the Manager accepts the event (skip with { accept: false }).
 * Returns { status, body, text, projectCode, draftId, step }.
 */
async function bookEvent(base, accountant, contract, options = {}) {
  const draft = await saveDraft(base, accountant, contract, options);
  if (draft.status !== 201) return { ...draft, step: "draft" };
  const issued = await call(base, accountant, `admin/contract-drafts/${draft.id}/issue`, "POST");
  if (issued.status !== 200) return { ...issued, step: "issue", draftId: draft.id };
  const confirmed = await confirmCash(base, accountant, draft.id);
  const projectCode = confirmed.body?.projectCode;
  if (projectCode && options.accept !== false) await acceptAssignment(base, projectCode, options.managerEmail);
  return { ...confirmed, step: "confirm", draftId: draft.id, projectCode };
}

const tokens = new Map();
async function accountantToken(base, email = process.env.ACCOUNTANT_EMAIL || "accountant@test.local", password = process.env.TEST_PW) {
  if (!tokens.has(base)) {
    const r = await fetch(`${base}/api/wpsm/auth/token`, { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ email, password }) });
    tokens.set(base, (await r.json().catch(() => null))?.accessToken ?? null);
  }
  return tokens.get(base);
}

module.exports = { bookEvent, saveDraft, confirmCash, acceptAssignment, accountantToken, call, PNG };
