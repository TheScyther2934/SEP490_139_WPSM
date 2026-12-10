// API paths for the supplier catalog (Admin) and per-event supplier cost tracking (SupplierPayment, profit).
const seg = encodeURIComponent;
const project = (code) => `/projects/${seg(code)}`;

export const SUPPLIER = {
  list: (status) => `/admin/suppliers${status ? `?status=${seg(status)}` : ""}`,
  create: "/admin/suppliers",
  update: (id) => `/admin/suppliers/${id}`,
  status: (id) => `/admin/suppliers/${id}/status`,

  payments: (code) => `${project(code)}/supplier-payments`,
  payCash: (code, paymentId) => `${project(code)}/supplier-payments/${paymentId}/pay-cash`,
  payBank: (code, paymentId) => `${project(code)}/supplier-payments/${paymentId}/pay-bank`,
  receipt: (code, paymentId) => `${project(code)}/supplier-payments/${paymentId}/receipt`,
  profit: (code) => `${project(code)}/profit`,
};
