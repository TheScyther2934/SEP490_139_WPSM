import axiosClient from "../api/axiosClient";
import { ENDPOINTS } from "../api/endpoints";

// A-01, A-09..A-20
export const adminService = {
  getDashboard: () => axiosClient.get(ENDPOINTS.admin.dashboard).then((r) => r.data),
  getReport: (from, to) => axiosClient.get(ENDPOINTS.admin.reports, { params: { from, to } }).then((r) => r.data),
  // A-11 by customer (events held in the range, all their payments).
  getRevenueByCustomer: (from, to) => axiosClient.get(ENDPOINTS.admin.revenueByCustomer, { params: { from, to } }).then((r) => r.data),
  // Admin projects: server-side search, filters and paging.
  getProjects: (params) => axiosClient.get(ENDPOINTS.admin.projects, { params }).then((r) => r.data),
  getProjectFilters: () => axiosClient.get(ENDPOINTS.admin.projectFilters).then((r) => r.data),
  getProject: (code) => axiosClient.get(ENDPOINTS.admin.project(code)).then((r) => r.data),
  // Audit log (same filters for the list and the CSV export).
  getAuditLogs: (params) => axiosClient.get(ENDPOINTS.admin.auditLogs, { params }).then((r) => r.data),
  getAuditFilters: () => axiosClient.get(ENDPOINTS.admin.auditFilters).then((r) => r.data),
  exportAuditLogs: (params) => axiosClient.get(ENDPOINTS.admin.auditExport, { params, responseType: "blob" }).then((r) => r.data),
  getPhoto: (photoId) => axiosClient.get(ENDPOINTS.admin.photo(photoId)).then((r) => r.data),
  getOverdueAlerts: () => axiosClient.get(ENDPOINTS.admin.overdueAlerts).then((r) => r.data),
  getEscalatedComplaints: () => axiosClient.get(ENDPOINTS.admin.complaints).then((r) => r.data),
  resolveComplaint: (complaintId, decision) => axiosClient.post(ENDPOINTS.admin.resolveComplaint(complaintId), { decision }),
  getExceptionRequests: () => axiosClient.get(ENDPOINTS.admin.exceptionRequests).then((r) => r.data),
  decideException: (requestId, approve, note) => axiosClient.post(ENDPOINTS.admin.decideException(requestId), { approve, note }),
  // A-19 accounts
  getAccounts: () => axiosClient.get(ENDPOINTS.admin.accounts).then((r) => r.data),
  createAccount: (body) => axiosClient.post(ENDPOINTS.admin.accounts, body).then((r) => r.data),
  updateAccount: (id, body) => axiosClient.put(ENDPOINTS.admin.account(id), body).then((r) => r.data),
  setAccountStatus: (id, active) => axiosClient.post(ENDPOINTS.admin.accountStatus(id), { active }).then((r) => r.data),
  resetAccountPassword: (id) => axiosClient.post(ENDPOINTS.admin.accountResetPassword(id)).then((r) => r.data),
  // A-20 halls
  getHalls: () => axiosClient.get(ENDPOINTS.admin.halls).then((r) => r.data),
  createHall: (body) => axiosClient.post(ENDPOINTS.admin.halls, body).then((r) => r.data),
  updateHall: (id, body) => axiosClient.put(ENDPOINTS.admin.hall(id), body).then((r) => r.data),
  setHallStatus: (id, active) => axiosClient.put(ENDPOINTS.admin.hallStatus(id), { active }).then((r) => r.data),
  // A-21 combos (shared by every hall) and A-22 service categories.
  getPackages: () => axiosClient.get(ENDPOINTS.admin.packages).then((r) => r.data),
  createPackage: (body) => axiosClient.post(ENDPOINTS.admin.packages, body).then((r) => r.data),
  updatePackage: (id, body) => axiosClient.put(ENDPOINTS.admin.package(id), body).then((r) => r.data),
  getServiceCategories: () => axiosClient.get(ENDPOINTS.admin.serviceCategories).then((r) => r.data),
  createServiceCategory: (body) => axiosClient.post(ENDPOINTS.admin.serviceCategories, body).then((r) => r.data),
  updateServiceCategory: (code, body) => axiosClient.put(ENDPOINTS.admin.serviceCategory(code), body).then((r) => r.data),
};
