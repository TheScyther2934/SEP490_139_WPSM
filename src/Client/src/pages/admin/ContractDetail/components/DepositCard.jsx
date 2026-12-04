import { Alert, Box, Button, Card, CardContent, Chip, Stack, Typography } from "@mui/material";
import PrintIcon from "@mui/icons-material/Print";
import OpenInNewIcon from "@mui/icons-material/OpenInNew";
import { dateTimeVi, money } from "../../../../utils/format";
import { requestStatus } from "../../Contracts/components/contractLabels";

// The deposit request: transfer content, amount, the receiving account copied at issue, the hall hold, how it was paid.
export default function DepositCard({ deposit, option }) {
  const s = requestStatus(deposit.status);
  const expired = deposit.status === "Issued" && deposit.holdUntil && new Date(deposit.holdUntil) < new Date();
  const facts = [
    ["Nội dung chuyển khoản", <Typography key="c" sx={{ fontFamily: "monospace", fontWeight: 700 }} data-field="paymentCode">{deposit.code}</Typography>],
    ["Số tiền", <strong key="a">{money(deposit.amount)}</strong>],
    ["Tài khoản nhận", deposit.accountNumber ? `${deposit.bankName} · ${deposit.accountNumber} · ${deposit.accountHolder}` : "—"],
    ["Giữ sảnh đến", deposit.holdUntil ? dateTimeVi(deposit.holdUntil) : "—"],
    ["Tạo phiếu lúc", deposit.issuedAt ? dateTimeVi(deposit.issuedAt) : "—"],
  ];
  if (deposit.paidAt) {
    facts.push(["Thanh toán lúc", dateTimeVi(deposit.paidAt)]);
    facts.push(["Hình thức", deposit.paidMethod === "Cash" ? `Tiền mặt · người thu ${deposit.collectedByName ?? "—"}` : `Chuyển khoản · xác nhận bởi ${deposit.collectedByName ?? "—"}`]);
  }
  if (deposit.cancelReason) facts.push(["Lý do hủy", deposit.cancelReason]);
  return (
    <Card id="depositCard">
      <CardContent>
        <Stack direction="row" spacing={1} alignItems="center" sx={{ mb: 2 }}>
          <Typography variant="h6">Phiếu đề nghị thanh toán cọc</Typography>
          <Chip size="small" label={s.text} color={s.color} />
          {deposit.paidMethod === "Bank" && (
            <Chip size="small" variant="outlined" label={deposit.bankVerification === "Verified" ? "Đã khớp SePay" : "Chờ đối chiếu SePay"}
              color={deposit.bankVerification === "Verified" ? "success" : "warning"} />
          )}
        </Stack>
        {deposit.status === "Paid" && deposit.bankVerification === "Verified" && deposit.paidMethod === "Bank" && (
          <Alert severity="success" sx={{ mb: 2 }} id="sepayPaid">
            {option === "LaterTransfer" ? "SePay đã xác nhận tiền về." : "SePay đã xác nhận tiền về. Tải ảnh hợp đồng đã ký để tạo sự kiện (nếu chưa)."}
          </Alert>
        )}
        {expired && <Alert severity="error" sx={{ mb: 2 }}>Đã quá hạn giữ sảnh. Phiếu sẽ tự hủy sau 2 giờ ân hạn nếu chưa xác nhận.</Alert>}
        <Stack direction={{ xs: "column", md: "row" }} spacing={3} alignItems={{ md: "flex-start" }}>
          <Box sx={{ display: "grid", gridTemplateColumns: "180px 1fr", rowGap: 1, columnGap: 2, flex: 1 }}>
            {facts.map(([k, v]) => [
              <Typography key={`${k}-k`} variant="body2" color="text.secondary">{k}</Typography>,
              <Typography key={`${k}-v`} variant="body2" component="div">{v}</Typography>,
            ])}
          </Box>
          {deposit.qrUrl && (
            // The SePay VietQR image: account, amount and transfer content already filled in for the bank app.
            <Stack alignItems="center" spacing={1} id="depositQr">
              <Box component="img" src={deposit.qrUrl} alt={`Mã QR chuyển khoản ${deposit.code}`} data-field="depositQr"
                sx={{ width: 240, height: 240, objectFit: "contain", border: 1, borderColor: "divider", borderRadius: 1, bgcolor: "#fff" }} />
              <Typography variant="caption" color="text.secondary" align="center">Quét bằng app ngân hàng: đúng số tiền và nội dung</Typography>
              <Stack direction="row" spacing={1}>
                <Button size="small" startIcon={<OpenInNewIcon />} href={deposit.qrUrl} target="_blank" rel="noopener">Mở ảnh QR</Button>
                <Button size="small" startIcon={<PrintIcon />} onClick={() => window.print()}>In phiếu</Button>
              </Stack>
            </Stack>
          )}
        </Stack>
        {deposit.status === "Issued" && (
          <Alert severity="info" sx={{ mt: 2 }} id="depositHint">
            {option === "Cash" && <>Thu tiền mặt rồi bấm "Xác nhận đã nhận cọc" và tải ảnh hợp đồng đã ký.</>}
            {option === "CounterTransfer" && <>Khách quét mã QR đúng số tiền với nội dung <strong>{deposit.code}</strong>. SePay báo tiền về thì màn hình tự cập nhật; sau đó tải ảnh hợp đồng đã ký để tạo sự kiện.</>}
            {option === "LaterTransfer" && <>Khách đã có tài khoản và mã QR trên ứng dụng. Khi SePay báo tiền về, sự kiện được tạo tự động. Khách không chuyển đúng hạn thì phiếu tự hủy và nhả sảnh.</>}
            {!option && <>Khách quét mã QR hoặc chuyển khoản đúng số tiền với nội dung <strong>{deposit.code}</strong>.</>}
          </Alert>
        )}
      </CardContent>
    </Card>
  );
}
