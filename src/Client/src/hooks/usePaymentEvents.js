import { useEffect, useRef } from "react";
import { HubConnectionBuilder, LogLevel } from "@microsoft/signalr";
import { store } from "../store";
import { PAYMENT_HUB } from "../api/endpoints";

// Payment events pushed by the API (SignalR): a deposit paid by SePay, a transfer matched, a payment problem. No polling: the screens
// reload what they show when an event arrives, and once after a reconnect (events may have been missed while offline).
// One connection for the whole app, started by the first screen that listens; the access token is read at each (re)connect.
let connection = null;
let starting = null;
let connectedUser = null;
const listeners = new Set();

// The hub puts a connection in the groups of its user (accountants, the customer, the Manager) when it connects: another user signing in
// on the same tab needs a new connection.
function currentUser() {
  const user = store.getState().auth.user;
  return user ? `${user.role}:${user.id ?? user.userId ?? user.email}` : null;
}

function ensureConnected() {
  const user = currentUser();
  if (connection && connectedUser !== user) {
    const old = connection;
    connection = null;
    starting = null;
    old.stop().catch(() => { /* already closed */ });
  }
  connectedUser = user;
  if (!connection) {
    connection = new HubConnectionBuilder()
      .withUrl(PAYMENT_HUB, { accessTokenFactory: () => store.getState().auth.accessToken ?? "" })
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();
    connection.on("paymentChanged", (change) => listeners.forEach((listener) => listener(change)));
    connection.onreconnected(() => listeners.forEach((listener) => listener({ reconnected: true })));
  }
  if (connection.state === "Disconnected" && !starting) {
    starting = connection.start().catch(() => { /* retried by the next screen that listens */ }).finally(() => { starting = null; });
  }
}

/** Calls onChange({ contractDraftId, paymentCode, status, message }) for every payment event, or ({ reconnected: true }). */
export function usePaymentEvents(onChange) {
  const latest = useRef(onChange);
  latest.current = onChange;
  useEffect(() => {
    const listener = (change) => latest.current(change);
    listeners.add(listener);
    ensureConnected();
    return () => { listeners.delete(listener); };
  }, []);
}
