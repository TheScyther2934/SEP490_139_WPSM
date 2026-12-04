import axiosClient from "../api/axiosClient";
import { ENDPOINTS } from "../api/endpoints";

export const managerService = {
  getDashboard: () => axiosClient.get(ENDPOINTS.manager.dashboard).then((r) => r.data),
  getOverdueAlerts: () => axiosClient.get(ENDPOINTS.manager.overdueAlerts).then((r) => r.data),
  // Contracts handed to this Manager whose deposit is still awaited (read only).
  getPendingContracts: () => axiosClient.get(ENDPOINTS.manager.pendingContracts).then((r) => r.data),
};
