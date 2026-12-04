import { Alert, Box, Button, Card, CardContent, Chip, Divider, Link, Stack, Table, TableBody, TableCell, TableHead, TableRow, Typography } from "@mui/material";
import { Link as RouterLink } from "react-router-dom";
import { PATHS } from "../../../../routes/paths";
import { dateTimeVi, dateVi, money } from "../../../../utils/format";

const STATUS = {
  Issued: { text: "Chờ chuyển khoản cọc", color: "warning" },
  Converted: { text: "Đã cọc, sự kiện đã tạo", color: "success" },
  Cancelled: { text: "Đã hủy", color: "error" },
};

// One contract made for the customer before the event exists: what was signed, the deposit to transfer (QR, code, account, deadline),
// or why it was cancelled and whom to call.
export default function PendingContractCard({ contract: c, onOpenFile }) {
  const s = STATUS[c.status] ?? { text: c.status, color: "default" };
  const d = c.deposit;
  const waiting = c.status === "Issued" && d?.status === "Issued";
  const paidWaitingEvent = c.status === "Issued" && d?.status === "Paid";
  const signed = c.evidence.find((e) => e.kind === "SignedContract");
  return (
    <Card data-contract={c.id}>
      <CardContent>
        <Stack direction={{ xs: "column", md: "row" }} spacing={1} alignItems={{ md: "center" }} sx={{ mb: 2 }}>
          <Typography variant="h6" sx={{ flex: 1 }}>{c.hallName} · {c.slotName} · {dateVi(c.eventDate)}</Typography>
          <Chip label={s.text} color={s.color} data-field="contractStatus" />
        </Stack>

        {waiting && (
          <Stack direction={{ xs: "column", md: "row" }} spacing={3} alignItems={{ md: "flex-start" }} id="customerDeposit">
            <Box sx={{ flex: 1, display: "grid", gridTemplateColumns: "160px 1fr", rowGap: 1, columnGap: 2 }}>
              <Typography variant="body2" color="text.secondary">Số tiền cọc</Typography>
              <Typography variant="body2" fontWeight={700} data-field="depositAmount">{money(d.amount)}</Typography>
              <Typography variant="body2" color="text.secondary">Nội dung chuyển khoản</Typography>
              <Typography variant="body2" sx={{ fontFamily: "monospace", fontWeight: 700 }} data-field="paymentCode">{d.code}</Typography>
              <Typography variant="body2" color="text.secondary">Tài khoản nhận</Typography>
              <Typography variant="body2">{d.bankName} · {d.accountNumber} · {d.accountHolder}</Typography>
              <Typography variant="body2" color="text.secondary">Hạn chuyển khoản</Typography>
              <Typography variant="body2" color="warning.main" fontWeight={600} data-field="holdUntil">{dateTimeVi(d.holdUntil)}</Typography>
            </Box>
            {d.qrUrl && (
              <Stack alignItems="center" spacing={1}>
                <Box component="img" src={d.qrUrl} alt={`Mã QR chuyển khoản ${d.code}`} data-field="customerQr"
                  sx={{ width: 220, height: 220, objectFit: "contain", border: 1, borderColor: "divider", borderRadius: 1, bgcolor: "#fff" }} />
                <Typography variant="caption" color="text.secondary" align="center">Quét bằng ứng dụng ngân hàng: đúng số tiền và nội dung</Typography>
              </Stack>
            )}
          </Stack>
        )}
        {waiting && (
          <Alert severity="info" sx={{ mt: 2 }}>
            Sảnh được giữ cho bạn đến hạn trên. Khi tiền về, trang này tự cập nhật và sự kiện của bạn được tạo. Quá hạn mà chưa nhận được tiền, hợp đồng sẽ tự hủy.
          </Alert>
        )}
        {paidWaitingEvent && <Alert severity="success" sx={{ mt: 1 }}>Trung tâm đã nhận tiền cọc. Sự kiện đang được tạo, vui lòng tải lại trang sau ít phút.</Alert>}
        {c.status === "Converted" && c.projectCode && (
          <Alert severity="success" action={<Button component={RouterLink} to={PATHS.customer.overview} color="inherit" size="small">Mở sự kiện</Button>}>
            Đã nhận tiền cọc. Sự kiện <strong>{c.projectCode}</strong> đã được tạo.
          </Alert>
        )}
        {c.status === "Cancelled" && (
          <Alert severity="error" id="contractCancelled">
            Hợp đồng đã hủy{c.cancelledAt ? ` lúc ${dateTimeVi(c.cancelledAt)}` : ""}: {c.cancelReason}
            <br />Nếu bạn vẫn muốn tổ chức (thanh toán muộn, mở lại hợp đồng) hoặc đã chuyển tiền, hãy liên hệ trung tâm qua hotline <strong>{c.hotline}</strong>.
          </Alert>
        )}

        <Divider sx={{ my: 2 }} />
        <Typography variant="subtitle1" fontWeight={600}>Dịch vụ trong hợp đồng</Typography>
        <Typography variant="body2" color="text.secondary" gutterBottom>
          {c.tableCount ? `${c.tableCount} bàn · ` : ""}Giá trị hợp đồng {money(c.contractValue)} (đã gồm tiền sảnh) · quản lý điều hành: {c.managerName}
        </Typography>
        <Table size="small">
          <TableHead><TableRow><TableCell>Dịch vụ</TableCell><TableCell align="right">Số lượng</TableCell><TableCell align="right">Đơn giá</TableCell></TableRow></TableHead>
          <TableBody>
            {c.items.map((l, i) => (
              <TableRow key={`${l.catalogItemId}-${i}`}><TableCell>{l.description}</TableCell><TableCell align="right">{l.quantity}</TableCell><TableCell align="right">{money(l.unitPrice)}</TableCell></TableRow>
            ))}
          </TableBody>
        </Table>
        {signed && (
          <Typography variant="body2" sx={{ mt: 2 }}>
            Hợp đồng đã ký: <Link component="button" variant="body2" onClick={() => onOpenFile(signed.fileId)} id="openSignedContract">{signed.fileName}</Link>
          </Typography>
        )}
      </CardContent>
    </Card>
  );
}
