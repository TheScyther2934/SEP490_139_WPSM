import { useState } from "react";
import { useParams, Link as RouterLink } from "react-router-dom";
import { useDispatch } from "react-redux";
import { Alert, Box, Button, Card, CardContent, Chip, Link, Stack, Table, TableBody, TableCell, TableHead, TableRow, Typography } from "@mui/material";
import CheckIcon from "@mui/icons-material/Check";
import UndoIcon from "@mui/icons-material/Undo";
import PaymentsIcon from "@mui/icons-material/Payments";
import PageHeader from "../../../components/PageHeader";
import DataState from "../../../components/DataState";
import TextDialog from "../../../components/TextDialog";
import { useAsync } from "../../../hooks/useAsync";
import { usePaymentEvents } from "../../../hooks/usePaymentEvents";
import useOfficePaths, { useIsAccountant } from "../../../hooks/useOfficePaths";
import { adminService } from "../../../services/adminService";
import { notify } from "../../../store/notifySlice";
import { dateTimeVi, dateVi, errorMessage, money } from "../../../utils/format";
import { settlementStatus } from "../Settlements/components/settlementLabels";
import CashDialog from "./components/CashDialog";

const Line = ({ label, value, strong }) => (
  <Stack direction="row" sx={{ justifyContent: "space-between", py: 0.5 }}>
    <Typography variant="body2" color="text.secondary">{label}</Typography>
    <Typography variant="body2" sx={{ fontWeight: strong ? 700 : 500 }}>{value}</Typography>
  </Stack>
);

// One settlement request: what the Manager reported, the money to check, then approve (sent to the customer with the SePay QR) or return,
// and cash collected by the Accountant. Paid transfers arrive by SePay (pushed, no polling). The Admin only reads.
export default function SettlementDetail() {
  const { id } = useParams();
  const dispatch = useDispatch();
  const paths = useOfficePaths();
  const canAct = useIsAccountant();
  const { data, loading, error, reload, setData } = useAsync(() => adminService.getSettlement(id), [id]);
  usePaymentEvents(() => reload({ silent: true }));
  const [dialog, setDialog] = useState(null);
  const [busy, setBusy] = useState(false);

  const run = async (action) => {
    setBusy(true);
    try {
      const result = await action();
      dispatch(notify({ message: result.message, severity: "success" }));
      if (result.detail) setData(result.detail); else reload();
      setDialog(null);
    } catch (err) {
      dispatch(notify({ message: errorMessage(err), severity: "error" }));
    } finally {
      setBusy(false);
    }
  };

  const s = data?.summary;
  const st = s ? settlementStatus(s.status) : null;
  return (
    <>
      <PageHeader title={s ? `Phiếu tất toán ${s.code}` : "Phiếu tất toán"}
        subtitle={s ? `${s.customerName} · ${s.hallName} · ${dateVi(s.eventDate)}` : undefined}
        actions={canAct && s?.status === "Draft" && (
          <Stack direction="row" spacing={1}>
            <Button id="returnSettlement" variant="outlined" color="warning" startIcon={<UndoIcon />} disabled={busy} onClick={() => setDialog("return")}>Trả lại</Button>
            <Button id="approveSettlement" variant="contained" startIcon={<CheckIcon />} disabled={busy} onClick={() => setDialog("approve")}>Duyệt và gửi khách</Button>
          </Stack>
        ) || (canAct && s?.status === "Issued" && (
          <Button id="collectSettlementCash" variant="contained" startIcon={<PaymentsIcon />} disabled={busy} onClick={() => setDialog("cash")}>Thu tiền mặt</Button>
        ))} />
      <DataState loading={loading} error={error} onRetry={reload}>
        {s && (
          <Box sx={{ display: "grid", gridTemplateColumns: { xs: "1fr", md: "2fr 1fr" }, gap: 2 }}>
            <Stack spacing={2}>
              <Card>
                <CardContent>
                  <Stack direction="row" spacing={1} sx={{ alignItems: "center", mb: 1 }}>
                    <Chip label={st.text} color={st.color} data-field="settlementStatus" data-status={s.status} />
                    <Link component={RouterLink} to={paths.project(s.projectCode)}>{s.projectCode}</Link>
                  </Stack>
                  <Typography variant="body2">
                    {data.reportedByName} (quản lý {s.managerName === data.reportedByName ? "phụ trách" : s.managerName}) báo đã điều hành xong lúc {dateTimeVi(s.createdAt)}.
                  </Typography>
                  {data.note && <Alert severity="info" sx={{ mt: 1 }}>Ghi chú của quản lý: {data.note}</Alert>}
                  {s.status === "Cancelled" && <Alert severity="warning" sx={{ mt: 1 }}>{s.cancelReason}</Alert>}
                  {s.status === "Paid" && (
                    <Alert severity="success" sx={{ mt: 1 }} id="settlementPaid">
                      Đã thanh toán {money(data.receivedAmount ?? s.amount)} ({s.paidMethod === "Cash" ? "tiền mặt" : "chuyển khoản"}) lúc {dateTimeVi(s.paidAt)}.
                      {s.projectStatus === "Settled" ? " Sự kiện đã tất toán." : " Sự kiện chưa chuyển sang Đã tất toán, xem nhật ký thanh toán."}
                    </Alert>
                  )}
                  {data.approvedByName && <Typography variant="body2" color="text.secondary" sx={{ mt: 1 }}>Duyệt bởi {data.approvedByName} lúc {dateTimeVi(s.approvedAt)}{s.dueDate ? `, hạn thanh toán ${dateVi(s.dueDate)}` : ""}.</Typography>}
                </CardContent>
              </Card>
              <Card>
                <CardContent>
                  <Typography variant="h6" sx={{ mb: 1 }}>Số tiền</Typography>
                  <Line label="Hợp đồng sau điều chỉnh" value={money(data.contractTotal)} />
                  <Line label="Hợp đồng phát sinh đã xác nhận" value={money(data.addonTotal)} />
                  <Line label="Đã thanh toán trước (đặt cọc)" value={`− ${money(data.paidBefore)}`} />
                  <Line label="Tất toán" value={money(s.amount)} strong />
                  {s.status === "Draft" && <Typography variant="caption" color="text.secondary">Số tiền được tính lại lúc duyệt.</Typography>}
                </CardContent>
              </Card>
              <Card>
                <CardContent>
                  <Typography variant="h6" sx={{ mb: 1 }}>Nhật ký</Typography>
                  <Table size="small" id="settlementLog">
                    <TableHead><TableRow><TableCell>Lúc</TableCell><TableCell>Nội dung</TableCell><TableCell>Người làm</TableCell></TableRow></TableHead>
                    <TableBody>
                      {data.logs.map((l, i) => (
                        <TableRow key={i}>
                          <TableCell sx={{ whiteSpace: "nowrap" }}>{dateTimeVi(l.occurredAt)}</TableCell>
                          <TableCell>{l.message}</TableCell>
                          <TableCell>{l.actorName}</TableCell>
                        </TableRow>
                      ))}
                    </TableBody>
                  </Table>
                </CardContent>
              </Card>
            </Stack>
            <Card sx={{ alignSelf: "start" }}>
              <CardContent>
                <Typography variant="h6" sx={{ mb: 1 }}>Chuyển khoản</Typography>
                {data.qrUrl ? (
                  <Stack spacing={1} sx={{ alignItems: "center" }}>
                    <Box component="img" src={data.qrUrl} alt={`Mã QR chuyển khoản ${s.code}`} data-field="settlementQr" sx={{ width: 240, height: 240 }} />
                    <Typography variant="body2">{data.bankName} · {data.accountNumber}</Typography>
                    <Typography variant="body2">{data.accountHolder}</Typography>
                    <Typography variant="body2">Nội dung: <strong>{s.code}</strong></Typography>
                  </Stack>
                ) : (
                  <Typography variant="body2" color="text.secondary">
                    {s.status === "Draft" ? "Mã QR có sau khi kế toán duyệt phiếu." : s.status === "Paid" ? "Phiếu đã thanh toán." : "Phiếu không còn chờ thanh toán."}
                  </Typography>
                )}
              </CardContent>
            </Card>
          </Box>
        )}
      </DataState>
      <TextDialog open={dialog === "approve"} busy={busy} title="Duyệt và gửi phiếu tất toán"
        description={`Gửi khách phiếu ${s?.code} (số tiền tính lại lúc duyệt, hiện là ${money(s?.amount)}) kèm mã QR chuyển khoản. Khách nhận thông báo và email.`}
        confirmText="Duyệt và gửi" onClose={() => setDialog(null)} onConfirm={() => run(() => adminService.approveSettlement(id))} />
      <TextDialog open={dialog === "return"} busy={busy} title="Trả lại phiếu cho quản lý" color="warning" required label="Lý do trả lại"
        description="Quản lý nhận lý do, sửa xong thì báo điều hành xong lại." confirmText="Trả lại" onClose={() => setDialog(null)}
        onConfirm={(reason) => run(() => adminService.returnSettlement(id, reason))} />
      <CashDialog open={dialog === "cash"} busy={busy} amount={s?.amount} code={s?.code} onClose={() => setDialog(null)}
        onConfirm={(form) => run(() => adminService.collectSettlementCash(id, form))} />
    </>
  );
}
