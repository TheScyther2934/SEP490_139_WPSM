import { Alert, Box, Card, CardContent, Stack, Typography } from "@mui/material";
import { dateTimeVi, dateVi, money } from "../../../../utils/format";

// The settlement request the Accountant sent: SePay QR, account and transfer content, or cash at the counter. Once paid it says so.
export default function SettlementTransferCard({ request }) {
  if (request.status === "Paid") {
    return (
      <Alert severity="success" sx={{ mb: 3 }} id="settlementPaid">
        Đã tất toán {money(request.amount)} ({request.paidMethod === "Cash" ? "tiền mặt" : "chuyển khoản"}) lúc {dateTimeVi(request.paidAt)}. Cảm ơn bạn!
      </Alert>
    );
  }
  return (
    <Card sx={{ mb: 3 }} id="settlementTransfer">
      <CardContent>
        <Typography variant="h6" component="h2" sx={{ fontWeight: 600, mb: 1 }}>Thanh toán tất toán</Typography>
        <Stack direction={{ xs: "column", sm: "row" }} spacing={3} sx={{ alignItems: { sm: "center" } }}>
          {request.qrUrl && (
            <Box component="img" src={request.qrUrl} alt={`Mã QR chuyển khoản ${request.code}`} data-field="settlementQr" sx={{ width: 220, height: 220, flexShrink: 0 }} />
          )}
          <Stack spacing={0.75}>
            <Typography variant="body1">Số tiền: <strong>{money(request.amount)}</strong>{request.dueDate ? `, hạn ${dateVi(request.dueDate)}` : ""}</Typography>
            <Typography variant="body2">Ngân hàng: {request.bankName} · Số tài khoản: <strong>{request.accountNumber}</strong></Typography>
            <Typography variant="body2">Chủ tài khoản: {request.accountHolder}</Typography>
            <Typography variant="body2">Nội dung chuyển khoản (bắt buộc, đúng từng ký tự): <strong data-field="settlementCode">{request.code}</strong></Typography>
            <Typography variant="caption" color="text.secondary">Quét mã QR bằng ứng dụng ngân hàng là đủ. Bạn cũng có thể trả tiền mặt tại quầy. Trang tự cập nhật khi tiền về.</Typography>
          </Stack>
        </Stack>
      </CardContent>
    </Card>
  );
}
