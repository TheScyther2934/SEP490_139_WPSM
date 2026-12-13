import axiosClient from "../api/axiosClient";
import { SUPPLIER } from "../api/supplierEndpoints";

const data = (r) => r.data;

// Danh mục nhà cung cấp dùng chung (Admin quản lý; Manager/Kế toán chỉ đọc).
export const supplierCatalogService = {
  list: (status) => axiosClient.get(SUPPLIER.list(status)).then(data),
  create: (body) => axiosClient.post(SUPPLIER.create, body).then(data),
  update: (id, body) => axiosClient.put(SUPPLIER.update(id), body).then(data),
  setStatus: (id, status) => axiosClient.post(SUPPLIER.status(id), { status }).then(data),
};

// Chi phí trả nhà cung cấp theo dòng dịch vụ của một sự kiện: Manager ghi Due, Kế toán xác nhận Paid (Admin chỉ đọc).
export const supplierPaymentService = {
  listAll: (params) => axiosClient.get(SUPPLIER.allPayments(params)).then(data),
  list: (code) => axiosClient.get(SUPPLIER.payments(code)).then(data),
  create: (code, body) => axiosClient.post(SUPPLIER.payments(code), body).then(data),
  payCash: (code, paymentId) => axiosClient.post(SUPPLIER.payCash(code, paymentId)).then(data),
  payBank: (code, paymentId, file) => {
    const form = new FormData();
    form.append("file", file);
    return axiosClient.post(SUPPLIER.payBank(code, paymentId), form).then(data);
  },
  downloadReceipt: (code, paymentId) => axiosClient.get(SUPPLIER.receipt(code, paymentId), { responseType: "blob" }).then(data),
  profit: (code) => axiosClient.get(SUPPLIER.profit(code)).then(data),
};
