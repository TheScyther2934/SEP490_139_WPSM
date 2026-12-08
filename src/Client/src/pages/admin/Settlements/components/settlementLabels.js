// Statuses of a settlement request (PaymentRequestStatus): a returned draft is stored as Cancelled.
export const SETTLEMENT_STATUS = {
  Draft: { text: "Chờ duyệt", color: "warning" },
  Issued: { text: "Đã gửi khách", color: "info" },
  Paid: { text: "Đã thanh toán", color: "success" },
  Cancelled: { text: "Đã trả lại", color: "default" },
};

export const settlementStatus = (status) => SETTLEMENT_STATUS[status] ?? { text: status, color: "default" };
