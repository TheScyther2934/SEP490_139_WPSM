// Contract draft statuses (ContractDraftStatus in the API) and deposit request statuses (PaymentRequestStatus).
export const DRAFT_STATUS = {
  Draft: { text: "Nháp", color: "default" },
  Issued: { text: "Chờ cọc", color: "warning" },
  Converted: { text: "Đã cọc", color: "success" },
  Cancelled: { text: "Đã hủy", color: "error" },
};

export const REQUEST_STATUS = {
  Draft: { text: "Nháp", color: "default" },
  Issued: { text: "Chờ thanh toán", color: "warning" },
  AwaitingApproval: { text: "Chờ kế toán duyệt", color: "info" },
  Paid: { text: "Đã thanh toán", color: "success" },
  Cancelled: { text: "Đã hủy", color: "error" },
};

export const EVIDENCE_KIND = {
  SignedContract: "Ảnh hợp đồng đã ký",
  TransferProof: "Ảnh xác nhận chuyển khoản",
  CashReceipt: "Phiếu thu tiền mặt",
  RefundProof: "Chứng từ hoàn tiền",
  IssueEvidence: "Bằng chứng",
};

// How the customer pays the deposit (DepositOptions in the API); hold: how long the hall is held.
export const DEPOSIT_OPTION = {
  Cash: { text: "Tiền mặt tại quầy", hold: "giữ sảnh đến hết hôm nay" },
  CounterTransfer: { text: "Chuyển khoản tại quầy", hold: "giữ sảnh đến hết hôm nay" },
  LaterTransfer: { text: "Về nhà chuyển khoản", hold: "giữ sảnh theo số ngày trong chính sách" },
};
export const depositOption = (o) => DEPOSIT_OPTION[o] ?? { text: "—", hold: "" };

export const draftStatus = (s) => DRAFT_STATUS[s] ?? { text: s, color: "default" };
export const requestStatus = (s) => REQUEST_STATUS[s] ?? { text: s, color: "default" };
