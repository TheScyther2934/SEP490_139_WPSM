import axiosClient from "../api/axiosClient";
import { ENDPOINTS } from "../api/endpoints";

// Events (list, create, adjust services) and the shared portal snapshot.
export const projectService = {
  getProjects: () => axiosClient.get(ENDPOINTS.projects).then((r) => r.data),
  getProject: (code) => axiosClient.get(ENDPOINTS.project(code)).then((r) => r.data),
  createProject: (body) => axiosClient.post(ENDPOINTS.projects, body).then((r) => r.data),
  uploadDepositReceipt: (code, file) => {
    const form = new FormData();
    form.append("receipt", file);
    return axiosClient.post(ENDPOINTS.depositReceipt(code), form).then((r) => r.data);
  },
  resendCredentials: (code) => axiosClient.post(ENDPOINTS.resendCredentials(code)).then((r) => r.data),
  saveSpecification: (code, body) => axiosClient.put(ENDPOINTS.specification(code), body).then((r) => r.data),
  // Stage-2 proposals: applied only when the customer confirms; the operator can withdraw the pending one.
  getAdjustments: (code) => axiosClient.get(ENDPOINTS.adjustments(code)).then((r) => r.data),
  // Step 5: the Manager in charge accepts within 24 hours or refuses; hands over to another Manager; the Accountant reassigns before acceptance.
  getAssignment: (code) => axiosClient.get(ENDPOINTS.assignment(code)).then((r) => r.data),
  getAssignableManagers: (code) => axiosClient.get(`${ENDPOINTS.assignment(code)}/managers`).then((r) => r.data),
  acceptAssignment: (code) => axiosClient.post(`${ENDPOINTS.assignment(code)}/accept`).then((r) => r.data),
  refuseAssignment: (code, reason) => axiosClient.post(`${ENDPOINTS.assignment(code)}/refuse`, { reason }).then((r) => r.data),
  reassignManager: (code, managerId, note) => axiosClient.post(`${ENDPOINTS.assignment(code)}/reassign`, { managerId, note }).then((r) => r.data),
  requestHandover: (code, managerId, reason) => axiosClient.post(ENDPOINTS.handover(code), { managerId, reason }).then((r) => r.data),
  cancelHandover: (code) => axiosClient.post(`${ENDPOINTS.handover(code)}/cancel`).then((r) => r.data),
  getMyAssignments: () => axiosClient.get(ENDPOINTS.myAssignments).then((r) => r.data),
  withdrawAdjustment: (code) => axiosClient.post(`${ENDPOINTS.adjustments(code)}/withdraw`).then((r) => r.data),
  getHalls: (date) => axiosClient.get(ENDPOINTS.halls, { params: date ? { date } : {} }).then((r) => r.data),
  getSnapshot: (projectCode) => axiosClient.get(ENDPOINTS.bootstrap, { params: projectCode ? { projectCode } : {} }).then((r) => r.data),

  // M-10, M-11, M-12, JOB-03: BEO & Department Sheets
  getBeo: (code) => axiosClient.get(ENDPOINTS.beo(code)).then((r) => r.data),
  saveDraftBeo: (code, notes) => axiosClient.put(ENDPOINTS.beoDraft(code), { notes }).then((r) => r.data),
  freezeBeo: (code, notes) => axiosClient.post(ENDPOINTS.beoFreeze(code), { notes }).then((r) => r.data),
  generateDepartmentSheets: (code) => axiosClient.post(ENDPOINTS.beoDepartmentSheets(code)).then((r) => r.data),
  downloadDepartmentPdf: (code, department) =>
    axiosClient.get(ENDPOINTS.beoDepartmentPdf(code, department), { responseType: "blob" }).then((r) => r.data),

  // M-18, M-19, M-20: Manager Complaints
  getComplaints: (projectCode) =>
    axiosClient.get(ENDPOINTS.managerComplaints, { params: projectCode ? { projectCode } : {} }).then((r) => r.data),
  getComplaint: (complaintCode) => axiosClient.get(ENDPOINTS.managerComplaint(complaintCode)).then((r) => r.data),
  actOnComplaint: (complaintCode, action, note) =>
    axiosClient.post(ENDPOINTS.managerComplaintAction(complaintCode), { action, note }).then((r) => r.data),

  // Payments
  // Co-management (Primary Manager or Admin changes the list; every operator can read it).
  getProjectManagers: (code) => axiosClient.get(ENDPOINTS.projectManagers(code)).then((r) => r.data),
  getManagerCandidates: (code) => axiosClient.get(ENDPOINTS.projectManagerCandidates(code)).then((r) => r.data),
  addProjectManager: (code, managerId, reason) => axiosClient.post(ENDPOINTS.projectManagers(code), { managerId, reason }).then((r) => r.data),
  removeProjectManager: (code, id, reason) => axiosClient.post(ENDPOINTS.removeProjectManager(code, id), { reason }).then((r) => r.data),
  getManagerPayments: (code) => axiosClient.get(ENDPOINTS.managerPayments.getPayments(code)).then((r) => r.data),
  // Settlement request (MSKTT): the Manager in charge reports the event operated; the Accountant approves and collects.
  reportOperationsDone: (code, note) => axiosClient.post(ENDPOINTS.managerPayments.reportDone(code), { note }).then((r) => r.data),
  getSettlementRequest: (code) => axiosClient.get(ENDPOINTS.managerPayments.settlementRequest(code)).then((r) => r.data),
  generateReceipt: (code) => axiosClient.post(ENDPOINTS.managerPayments.generateReceipt(code)).then((r) => r.data),
  downloadSettlementReceipt: (code) => axiosClient.get(ENDPOINTS.managerPayments.getReceiptFile(code), { responseType: "blob" }).then((r) => r.data),
  downloadPaymentReceipt: (code, paymentType) => axiosClient.get(ENDPOINTS.managerPayments.downloadPaymentReceipt(code, paymentType), { responseType: "blob" }).then((r) => r.data),
};
