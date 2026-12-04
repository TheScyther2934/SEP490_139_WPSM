// Signing an event the way it works since step 2 of the payment flow: the accountant (Admin) saves a contract draft, issues the deposit
// request (hall held 3 days) and confirms the cash deposit with a photo of the signed contract; only then the event exists.
// Used by the suites that need an event (they used to call POST /projects as the Manager, which is gone).
//
//   const { bookEvent } = require("./lib/book");
//   const { status, projectCode, body } = await bookEvent(BASE, adminToken, contract, { managerEmail: "manager@test.local" });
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

async function managerId(base, adminToken, email) {
  const list = (await call(base, adminToken, "admin/contract-drafts/managers")).body ?? [];
  return (list.find((m) => m.email === email) ?? list[0])?.id;
}

/** Draft only (holds nothing). Returns { status, body, text, id }. */
async function saveDraft(base, adminToken, contract, { managerEmail = "manager@test.local", note = null } = {}) {
  const res = await call(base, adminToken, "admin/contract-drafts", "POST",
    { contract, managerId: await managerId(base, adminToken, managerEmail), note });
  return { ...res, id: res.body?.summary?.id };
}

async function confirmCash(base, adminToken, draftId, note = "e2e") {
  const form = new FormData();
  form.append("method", "Cash");
  form.append("note", note);
  form.append("signedContract", new Blob([PNG], { type: "image/png" }), "hop-dong-da-ky.png");
  return call(base, adminToken, `admin/contract-drafts/${draftId}/confirm`, "POST", form);
}

/** Draft → deposit request → cash deposit confirmed. Returns { status, body, text, projectCode, draftId, step }. */
async function bookEvent(base, adminToken, contract, options = {}) {
  const draft = await saveDraft(base, adminToken, contract, options);
  if (draft.status !== 201) return { ...draft, step: "draft" };
  const issued = await call(base, adminToken, `admin/contract-drafts/${draft.id}/issue`, "POST");
  if (issued.status !== 200) return { ...issued, step: "issue", draftId: draft.id };
  const confirmed = await confirmCash(base, adminToken, draft.id);
  return { ...confirmed, step: "confirm", draftId: draft.id, projectCode: confirmed.body?.projectCode };
}

module.exports = { bookEvent, saveDraft, confirmCash, call, PNG };
