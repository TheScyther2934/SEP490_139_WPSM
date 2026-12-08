import { useState } from "react";
import { Link as RouterLink, useParams } from "react-router-dom";
import {
  Alert, Box, Button, Card, CardContent, Chip, Dialog, DialogActions, DialogContent, DialogTitle, Link, Stack, Table, TableBody, TableCell, TableHead,
  TableRow, TextField, Typography,
} from "@mui/material";
import PageHeader from "../../../components/PageHeader";
import DataState from "../../../components/DataState";
import { useAsync } from "../../../hooks/useAsync";
import { useAction } from "../../../hooks/useAction";
import { usePaymentEvents } from "../../../hooks/usePaymentEvents";
import { useDispatch } from "react-redux";
import { notify } from "../../../store/notifySlice";
import { adminService } from "../../../services/adminService";
import { fileService } from "../../../services/fileService";
import useOfficePaths, { useIsAccountant } from "../../../hooks/useOfficePaths";
import { dateTimeVi, dateVi, money } from "../../../utils/format";
import { depositOption, draftStatus, EVIDENCE_KIND } from "../Contracts/components/contractLabels";
import DepositCard from "./components/DepositCard";
import ConfirmDepositDialog from "./components/ConfirmDepositDialog";
import DepositOptionDialog from "./components/DepositOptionDialog";

// One contract of the accountant: summary, services, then the next step: issue the deposit request, confirm the deposit, or cancel.
export default function ContractDetail() {
  const { id } = useParams();
  const paths = useOfficePaths();
  // The Admin reads the contract; only the Accountant issues, changes, confirms or cancels.
  const canAct = useIsAccountant();
  const { data, loading, error, reload, setData } = useAsync(() => adminService.getContractDraft(id), [id]);
  const { busy, run } = useAction();
  const dispatch = useDispatch();
  // Money reported by SePay (or a payment problem) for this contract: shown at once, without polling.
  usePaymentEvents((change) => {
    if (change.reconnected) { reload({ silent: true }); return; }
    if (Number(change.contractDraftId) !== Number(id)) return;
    reload({ silent: true });
    dispatch(notify({ message: change.message, severity: change.status === "Issue" ? "warning" : "success" }));
  });
  const [confirmOpen, setConfirmOpen] = useState(false);
  // Chụp một lần lúc mở dialog: tránh dialog tự đổi nhãn thành "qua SePay" khi chính yêu cầu xác nhận
  // (tiền mặt hoặc chuyển khoản thủ công) vừa đổi data.deposit.status thành "Paid" trong lúc dialog đang đóng lại (I-039).
  const [bankPaidAtOpen, setBankPaidAtOpen] = useState(false);
  const [optionMode, setOptionMode] = useState(null); // "issue" | "change" | null
  const [cancelOpen, setCancelOpen] = useState(false);
  const [reason, setReason] = useState("");
  const [created, setCreated] = useState(null);

  const issue = (body) => run(async () => {
    const result = await adminService.issueDepositRequest(id, body);
    setData(result.draft);
    setCreated(result.newCustomerAccount || result.draft?.summary?.paymentOption === "LaterTransfer" ? { account: result } : null);
    setOptionMode(null);
    return result;
  }, "Đã tạo phiếu cọc.");
  const changeOption = (body) => run(async () => {
    const result = await adminService.changeDepositOption(id, body);
    setData(result.draft);
    if (result.draft?.summary?.paymentOption === "LaterTransfer") setCreated({ account: result });
    setOptionMode(null);
    return result;
  }, "Đã đổi cách đặt cọc.");
  const confirm = (body) => run(async () => {
    const result = await adminService.confirmDeposit(id, body);
    setData(result.draft);
    setCreated(result);
    setConfirmOpen(false);
    return result;
  }, "Đã xác nhận cọc và tạo sự kiện.");
  const cancel = () => run(async () => {
    const next = await adminService.cancelContractDraft(id, reason);
    setData(next);
    setCancelOpen(false);
    return next;
  }, "Đã hủy hợp đồng.");
  const openFile = (fileId) => run(async () => { const link = await fileService.getSignedUrl(fileId); window.open(link.url, "_blank", "noopener"); return link; });

  const summary = data?.summary;
  const s = summary ? draftStatus(summary.status) : null;
  const contract = data?.contract;

  return (
    <>
      <PageHeader title={summary ? `Hợp đồng · ${summary.coupleName}` : "Hợp đồng"}
        subtitle={summary ? `${summary.hallName} · ${summary.slotName} · ${dateVi(summary.eventDate)}` : ""}
        actions={<Button component={RouterLink} to={paths.contracts}>Danh sách hợp đồng</Button>} />
      <DataState loading={loading} error={error} onRetry={reload}>
        {data && (
          <Stack spacing={2}>
            {created?.account && (
              <Alert severity="info" id="customerAccountReady">
                Khách về nhà chuyển khoản: {created.account.newCustomerAccount ? "đã tạo tài khoản và gửi email đăng nhập kèm mã QR" : "khách dùng tài khoản đã có, email kèm mã QR đã gửi"}.
                {created.account.temporaryPassword && <> Mật khẩu tạm (chỉ hiện khi chưa cấu hình email): <strong>{created.account.temporaryPassword}</strong></>}
                {" "}Tiền về thì sự kiện tự được tạo.
              </Alert>
            )}
            {created?.projectCode && (
              <Alert severity="success" id="depositConfirmed">
                Đã tạo sự kiện <strong>{created.projectCode}</strong> và giao cho {summary.managerName}.
                {created.newCustomerAccount ? " Khách nhận email tài khoản đăng nhập." : " Khách đã có tài khoản."}
                {created.temporaryPassword && <> Mật khẩu tạm (chỉ hiện khi chưa cấu hình email): <strong>{created.temporaryPassword}</strong></>}
              </Alert>
            )}
            <Card>
              <CardContent>
                <Stack direction={{ xs: "column", md: "row" }} spacing={2} alignItems={{ md: "center" }}>
                  <Chip label={s.text} color={s.color} id="draftStatus" />
                  <Box sx={{ flex: 1 }}>
                    <Typography variant="h6">{money(summary.contractValue)} · cọc {money(summary.depositAmount)}</Typography>
                    <Typography variant="body2" color="text.secondary">
                      {summary.customerEmail}{summary.customerPhone ? ` · ${summary.customerPhone}` : ""} · Quản lý điều hành: {summary.managerName}
                    </Typography>
                    <Typography variant="body2" color="text.secondary">Lập bởi {summary.createdByName} lúc {dateTimeVi(summary.createdAt)}</Typography>
                    {summary.paymentOption && (
                      <Typography variant="body2" color="text.secondary" id="paymentOption">
                        Cách đặt cọc: <strong data-field="paymentOption">{depositOption(summary.paymentOption).text}</strong>
                        {summary.customerAccountEmail ? ` · tài khoản khách: ${summary.customerAccountEmail}` : ""}
                      </Typography>
                    )}
                  </Box>
                  <Stack direction="row" spacing={1} alignItems="center" sx={{ flexWrap: "wrap", gap: 1 }}>
                    {canAct && summary.status === "Draft" && (
                      <>
                        <Button component={RouterLink} to={paths.contractEdit(id)} disabled={busy}>Sửa</Button>
                        <Button id="issueDeposit" variant="contained" onClick={() => setOptionMode("issue")} disabled={busy}>Tạo phiếu cọc</Button>
                      </>
                    )}
                    {canAct && summary.status === "Issued" && data.deposit?.status === "Issued" && (
                      <Button id="changeOption" onClick={() => setOptionMode("change")} disabled={busy}>Đổi cách đặt cọc</Button>
                    )}
                    {canAct && summary.status === "Issued" && (
                      <Button id="confirmDeposit" variant="contained" color="success"
                        onClick={() => { setBankPaidAtOpen(data.deposit?.status === "Paid"); setConfirmOpen(true); }} disabled={busy}>
                        {data.deposit?.status === "Paid" ? "Tải ảnh hợp đồng & tạo sự kiện" : "Xác nhận đã nhận cọc"}
                      </Button>
                    )}
                    {canAct && (summary.status === "Draft" || summary.status === "Issued") && <Button id="cancelDraft" color="error" onClick={() => setCancelOpen(true)} disabled={busy}>Hủy</Button>}
                    {summary.projectCode && <Button component={RouterLink} to={paths.project(summary.projectCode)} variant="outlined">Xem sự kiện {summary.projectCode}</Button>}
                  </Stack>
                </Stack>
                {data.note && <Alert severity="info" icon={false} sx={{ mt: 2 }}>Ghi chú: {data.note}</Alert>}
                {data.cancelReason && <Alert severity="error" sx={{ mt: 2 }}>Đã hủy lúc {dateTimeVi(data.cancelledAt)}: {data.cancelReason}</Alert>}
              </CardContent>
            </Card>

            {data.deposit && <DepositCard deposit={data.deposit} option={summary.paymentOption} />}

            <Card>
              <CardContent sx={{ pb: 0 }}>
                <Typography variant="h6">Dịch vụ trong hợp đồng</Typography>
                <Typography variant="body2" color="text.secondary">
                  {contract.tableCount ? `${contract.tableCount} bàn · ` : ""}Dòng tiền sảnh được thêm tự động theo giá sảnh. {data.priceDay && `Giá chốt theo ngày ${dateVi(data.priceDay)}.`}
                </Typography>
              </CardContent>
              <Table size="small" id="draftLines">
                <TableHead><TableRow><TableCell>Dịch vụ</TableCell><TableCell align="right">Số lượng</TableCell><TableCell align="right">Đơn giá</TableCell><TableCell align="right">Thành tiền</TableCell></TableRow></TableHead>
                <TableBody>
                  {(contract.items ?? []).map((l, i) => (
                    <TableRow key={`${l.catalogItemId}-${i}`}>
                      <TableCell>{l.description}</TableCell><TableCell align="right">{l.quantity}</TableCell>
                      <TableCell align="right">{money(l.unitPrice)}</TableCell><TableCell align="right">{money(l.quantity * l.unitPrice)}</TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </Card>

            {data.evidence.length > 0 && (
              <Card id="evidenceCard">
                <CardContent>
                  <Typography variant="h6" gutterBottom>Chứng từ</Typography>
                  <Stack spacing={1}>
                    {data.evidence.map((e) => (
                      <Stack key={e.id} direction="row" spacing={1} alignItems="center">
                        <Chip size="small" label={EVIDENCE_KIND[e.kind] ?? e.kind} />
                        <Link component="button" variant="body2" onClick={() => openFile(e.fileId)}>{e.fileName}</Link>
                        <Typography variant="caption" color="text.secondary">{e.uploaderName} · {dateTimeVi(e.uploadedAt)}</Typography>
                      </Stack>
                    ))}
                  </Stack>
                </CardContent>
              </Card>
            )}
          </Stack>
        )}
      </DataState>

      {data?.deposit && (
        <ConfirmDepositDialog open={confirmOpen} amount={data.deposit.amount} code={data.deposit.code} busy={busy} onClose={() => setConfirmOpen(false)} onConfirm={confirm}
          bankPaid={bankPaidAtOpen} hasSignedContract={data.evidence.some((e) => e.kind === "SignedContract")}
          defaultMethod={summary?.paymentOption === "Cash" ? "Cash" : "Bank"} key={`${data.deposit.id}-${summary?.paymentOption}`} />
      )}
      {data && (
        <DepositOptionDialog open={!!optionMode} mode={optionMode} amount={summary.depositAmount} transferDays={data.transferDays}
          current={optionMode === "change" ? summary.paymentOption : null} hasSignedContract={data.evidence.some((e) => e.kind === "SignedContract")}
          busy={busy} onClose={() => setOptionMode(null)} onSubmit={optionMode === "change" ? changeOption : issue} />
      )}
      <Dialog open={cancelOpen} onClose={() => !busy && setCancelOpen(false)} maxWidth="xs" fullWidth>
        <DialogTitle>Hủy hợp đồng</DialogTitle>
        <DialogContent>
          <Typography variant="body2" gutterBottom>{summary?.status === "Issued" ? "Phiếu cọc bị hủy và sảnh được nhả." : "Hợp đồng nháp bị hủy."} Không xóa được, chỉ hủy.</Typography>
          <TextField id="cancelReason" autoFocus fullWidth multiline minRows={2} label="Lý do hủy" value={reason} onChange={(e) => setReason(e.target.value)}
            helperText="5 đến 500 ký tự" sx={{ mt: 1 }} />
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setCancelOpen(false)} disabled={busy}>Đóng</Button>
          <Button id="cancelDraftConfirm" color="error" variant="contained" disabled={busy || reason.trim().length < 5} onClick={cancel}>Hủy hợp đồng</Button>
        </DialogActions>
      </Dialog>
    </>
  );
}
