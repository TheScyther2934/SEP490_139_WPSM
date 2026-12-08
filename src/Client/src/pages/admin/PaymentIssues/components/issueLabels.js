// Payment issue labels (PaymentIssueStatus, PaymentIssueSeverity, PaymentIssueKinds in Domain/Rules/PaymentStatuses.cs).
export const ISSUE_STATUS = {
  Open: { text: "Mới", color: "warning" },
  InProgress: { text: "Đang xử lý", color: "info" },
  Resolved: { text: "Đã đóng", color: "success" },
};

export const issueStatus = (status) => ISSUE_STATUS[status] ?? { text: status, color: "default" };

export const SEVERITY = {
  Critical: { text: "Nghiêm trọng", color: "error" },
  Normal: { text: "Thường", color: "default" },
};

export const severityOf = (severity) => SEVERITY[severity] ?? SEVERITY.Normal;

// Kinds the Accountant may open by hand (PaymentIssuePolicy.ManualKinds); the others come from the SePay matching.
export const MANUAL_KINDS = [
  { value: "MissedWebhook", text: "Khách báo đã chuyển, chưa thấy tiền" },
  { value: "AmountMismatch", text: "Lệch số tiền" },
  { value: "Reversal", text: "Giao dịch bị hoàn/đảo" },
  { value: "ManualWithoutBank", text: "Xác nhận tay chưa thấy tiền" },
  { value: "UnmatchedTransfer", text: "Tiền vào chưa khớp phiếu" },
];

export const EVIDENCE_KIND = {
  IssueEvidence: "Chứng từ",
  RefundProof: "Chứng từ hoàn tiền",
  TransferProof: "Ảnh chuyển khoản",
  CashReceipt: "Phiếu thu",
  SignedContract: "Hợp đồng đã ký",
};

export const REQUEST_STATUS = {
  Draft: "Chờ duyệt",
  Issued: "Chờ thanh toán",
  Paid: "Đã thanh toán",
  Cancelled: "Đã hủy",
};
