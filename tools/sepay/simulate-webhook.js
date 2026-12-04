// Sends a SePay-style webhook to WPSM, signed exactly like SePay (HMAC-SHA256 over "{timestamp}.{raw body}", header sha256=hex).
// For testing without a real transfer. The secret must be the one saved in "Kết nối SePay" (never commit it).
//
//   SEPAY_WEBHOOK_SECRET=... node tools/sepay/simulate-webhook.js --code MSKDC00000002TAKB --amount 3600 [--id 123] [--base http://localhost:5128]
//   options: --account 888010603888  --content "custom content"  --out (money out)  --apikey (send Authorization: Apikey instead of HMAC)
const crypto = require("crypto");

const args = process.argv.slice(2);
const opt = (name, fallback) => { const i = args.indexOf(`--${name}`); return i >= 0 && args[i + 1] && !args[i + 1].startsWith("--") ? args[i + 1] : fallback; };
const flag = (name) => args.includes(`--${name}`);

async function sendWebhook({ base = "http://localhost:5128", secret, code, amount, id = Date.now(), account = "888010603888", content, out = false, apiKey = false, timestamp }) {
  const now = new Date(Date.now() + 7 * 3600 * 1000).toISOString().replace("T", " ").slice(0, 19); // Vietnam time, like SePay
  const body = JSON.stringify({
    gateway: "MBBank", transactionDate: now, accountNumber: account, subAccount: null, code: code ?? null,
    content: content ?? code ?? "", transferType: out ? "out" : "in", description: `BankAPINotify ${content ?? code ?? ""}`,
    transferAmount: Number(amount), referenceCode: `FT${id}`, accumulated: 0, id: Number(id),
  });
  const ts = String(timestamp ?? Math.floor(Date.now() / 1000));
  const headers = { "Content-Type": "application/json" };
  if (apiKey) headers.Authorization = `Apikey ${secret}`;
  else headers["X-SePay-Timestamp"] = ts, headers["X-SePay-Signature"] = `sha256=${crypto.createHmac("sha256", secret).update(`${ts}.${body}`).digest("hex")}`;
  const r = await fetch(`${base}/api/wpsm/webhooks/sepay`, { method: "POST", headers, body });
  return { status: r.status, body: await r.text() };
}

module.exports = { sendWebhook };

if (require.main === module) {
  const secret = process.env.SEPAY_WEBHOOK_SECRET;
  if (!secret) { console.error("Set SEPAY_WEBHOOK_SECRET"); process.exit(1); }
  sendWebhook({ base: opt("base"), secret, code: opt("code"), amount: opt("amount", "0"), id: opt("id"), account: opt("account"), content: opt("content"),
    out: flag("out"), apiKey: flag("apikey") })
    .then((r) => { console.log(r.status, r.body); process.exit(r.status === 200 ? 0 : 1); })
    .catch((e) => { console.error(e); process.exit(1); });
}
