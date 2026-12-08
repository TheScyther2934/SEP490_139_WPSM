import { useState } from "react";
import { useParams, Link as RouterLink } from "react-router-dom";
import { useDispatch } from "react-redux";
import { Alert, Box, Button, Card, CardContent, Chip, Link, Stack, Table, TableBody, TableCell, TableHead, TableRow, Typography } from "@mui/material";
import PanToolIcon from "@mui/icons-material/PanTool";
import AttachFileIcon from "@mui/icons-material/AttachFile";
import CheckIcon from "@mui/icons-material/Check";
import CallMergeIcon from "@mui/icons-material/CallMerge";
import UndoIcon from "@mui/icons-material/Undo";
import PageHeader from "../../../components/PageHeader";
import DataState from "../../../components/DataState";
import TextDialog from "../../../components/TextDialog";
import { useAsync } from "../../../hooks/useAsync";
import { usePaymentEvents } from "../../../hooks/usePaymentEvents";
import useOfficePaths, { useIsAccountant } from "../../../hooks/useOfficePaths";
import { adminService } from "../../../services/adminService";
import { fileService } from "../../../services/fileService";
import { notify } from "../../../store/notifySlice";
import { dateTimeVi, errorMessage, money } from "../../../utils/format";
import { EVIDENCE_KIND, REQUEST_STATUS, issueStatus, severityOf } from "../PaymentIssues/components/issueLabels";
import AssignDialog from "./components/AssignDialog";
import FileDialog from "./components/FileDialog";

const Line = ({ label, value, mono }) => (
  <Stack direction="row" spacing={2} sx={{ justifyContent: "space-between", py: 0.5 }}>
    <Typography variant="body2" color="text.secondary">{label}</Typography>
    <Typography variant="body2" sx={{ fontWeight: 500, fontFamily: mono ? "monospace" : undefined, textAlign: "right", wordBreak: "break-word" }}>{value}</Typography>
  </Stack>
);

// One payment issue: the bank transfer as reported, the request it is about, files and history. The Accountant takes it, adds files,
// assigns the money to a request (merging transfers), records a refund with proof, or closes it with a written resolution. The Admin reads.
export default function PaymentIssueDetail() {
  const { id } = useParams();
  const dispatch = useDispatch();
  const paths = useOfficePaths();
  const canAct = useIsAccountant();
  const { data, loading, error, reload, setData } = useAsync(() => adminService.getPaymentIssue(id), [id]);
  usePaymentEvents(() => reload({ silent: true }));
  const [dialog, setDialog] = useState(null);
  const [busy, setBusy] = useState(false);

  const run = async (action) => {
    setBusy(true);
    try {
      const result = await action();
      if (result?.message) dispatch(notify({ message: result.message, severity: "success" }));
      if (result?.detail) setData(result.detail); else reload({ silent: true });
      setDialog(null);
    } catch (err) {
      dispatch(notify({ message: errorMessage(err), severity: "error" }));
    } finally {
      setBusy(false);
    }
  };
  const openFile = async (fileId) => {
    try {
      const link = await fileService.getSignedUrl(fileId);
      window.open(link.url, "_blank", "noopener");
    } catch (err) {
      dispatch(notify({ message: errorMessage(err), severity: "error" }));
    }
  };

  const s = data?.summary;
  const st = s ? issueStatus(s.status) : null;
  const open = s && s.status !== "Resolved";
  const tx = data?.transfer;
  const req = data?.request;

  return (
    <>
      <PageHeader title={s ? `Vấn đề #${s.id}: ${s.title}` : "Vấn đề thanh toán"} subtitle={s ? `${s.kindLabel} · mở lúc ${dateTimeVi(s.openedAt)}` : undefined}
        actions={canAct && open && (
          <Stack direction="row" spacing={1} sx={{ flexWrap: "wrap" }}>
            {s.status === "Open" && <Button id="takeIssue" variant="outlined" startIcon={<PanToolIcon />} disabled={busy} onClick={() => run(() => adminService.takePaymentIssue(id))}>Nhận xử lý</Button>}
            <Button id="addEvidence" variant="outlined" startIcon={<AttachFileIcon />} disabled={busy} onClick={() => setDialog("evidence")}>Thêm chứng từ</Button>
            {data.canAssign && <Button id="assignIssue" variant="contained" startIcon={<CallMergeIcon />} disabled={busy} onClick={() => setDialog("assign")}>Gán vào phiếu</Button>}
            {data.refundOwed > 0 && <Button id="refundIssue" variant="contained" color="warning" startIcon={<UndoIcon />} disabled={busy} onClick={() => setDialog("refund")}>Đã hoàn tiền</Button>}
            <Button id="resolveIssue" variant="outlined" color="success" startIcon={<CheckIcon />} disabled={busy} onClick={() => setDialog("resolve")}>Đóng vấn đề</Button>
          </Stack>
        )} />
      <DataState loading={loading} error={error} onRetry={reload}>
        {s && (
          <Box sx={{ display: "grid", gridTemplateColumns: { xs: "1fr", md: "2fr 1fr" }, gap: 2 }}>
            <Stack spacing={2}>
              <Card>
                <CardContent>
                  <Stack direction="row" spacing={1} sx={{ alignItems: "center", mb: 1 }}>
                    <Chip label={st.text} color={st.color} data-field="issueStatus" data-status={s.status} />
                    {s.severity === "Critical" && <Chip label={severityOf(s.severity).text} color="error" />}
                    {s.projectCode && <Link component={RouterLink} to={paths.project(s.projectCode)}>{s.projectCode}</Link>}
                  </Stack>
                  <Typography variant="body2" sx={{ whiteSpace: "pre-line" }} data-field="issueDetail">{data.detail}</Typography>
                  <Typography variant="caption" color="text.secondary" component="div" sx={{ mt: 1 }}>
                    {s.openedByName ? `Mở bởi ${s.openedByName}` : "Hệ thống mở khi đối chiếu giao dịch"}
                    {s.assignedToName ? ` · đang xử lý: ${s.assignedToName}` : ""}
                    {s.amount != null ? ` · số tiền ${money(s.amount)}` : ""}
                  </Typography>
                  {s.status === "Resolved" && (
                    <Alert severity="success" sx={{ mt: 1 }} id="issueResolution">
                      Đã đóng bởi {data.resolvedByName} lúc {dateTimeVi(s.resolvedAt)}: {data.resolution}
                    </Alert>
                  )}
                  {open && data.refundOwed > 0 && (
                    <Alert severity="warning" sx={{ mt: 1 }} id="refundOwed">Cần hoàn cho khách {money(data.refundOwed)} (chuyển trả từ ngân hàng rồi ghi nhận kèm chứng từ).</Alert>
                  )}
                </CardContent>
              </Card>
              <Card>
                <CardContent>
                  <Typography variant="h6" sx={{ mb: 1 }}>Chứng từ</Typography>
                  {data.evidence.length === 0 ? (
                    <Typography variant="body2" color="text.secondary">Chưa có chứng từ.</Typography>
                  ) : (
                    <Table size="small" id="issueEvidence">
                      <TableBody>
                        {data.evidence.map((e) => (
                          <TableRow key={e.id}>
                            <TableCell>{EVIDENCE_KIND[e.kind] ?? e.kind}</TableCell>
                            <TableCell><Link component="button" type="button" onClick={() => openFile(e.fileId)}>{e.fileName}</Link>{e.note ? ` · ${e.note}` : ""}</TableCell>
                            <TableCell sx={{ whiteSpace: "nowrap" }}>{e.uploaderName} · {dateTimeVi(e.uploadedAt)}</TableCell>
                          </TableRow>
                        ))}
                      </TableBody>
                    </Table>
                  )}
                </CardContent>
              </Card>
              <Card>
                <CardContent>
                  <Typography variant="h6" sx={{ mb: 1 }}>Nhật ký</Typography>
                  <Table size="small" id="issueLog">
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
            <Stack spacing={2} sx={{ alignSelf: "start" }}>
              <Card>
                <CardContent>
                  <Typography variant="h6" sx={{ mb: 1 }}>Giao dịch ngân hàng</Typography>
                  {tx ? (
                    <div id="issueTransfer">
                      <Line label="Số tiền" value={`${tx.transferType === "in" ? "+" : "−"} ${money(tx.amount)}`} />
                      <Line label="Lúc" value={dateTimeVi(tx.transactionDate)} />
                      <Line label="Nội dung" value={tx.content ?? "—"} mono />
                      <Line label="Mã tham chiếu" value={tx.referenceCode ?? "—"} mono />
                      <Line label="Tài khoản" value={tx.accountNumber} mono />
                      {tx.matchNote && <Line label="Đối chiếu" value={tx.matchNote} />}
                    </div>
                  ) : (
                    <Typography variant="body2" color="text.secondary">Không gắn giao dịch nào (vấn đề mở tay).</Typography>
                  )}
                </CardContent>
              </Card>
              <Card>
                <CardContent>
                  <Typography variant="h6" sx={{ mb: 1 }}>Phiếu liên quan</Typography>
                  {req ? (
                    <div id="issueRequest">
                      <Line label="Mã phiếu" value={req.code} mono />
                      <Line label="Loại" value={req.kind === "Settlement" ? "Tất toán" : "Đặt cọc"} />
                      <Line label="Khách" value={req.customerName ?? "—"} />
                      <Line label="Số tiền" value={money(req.amount)} />
                      <Line label="Trạng thái" value={REQUEST_STATUS[req.status] ?? req.status} />
                      {req.receivedAmount != null && <Line label="Đã nhận" value={money(req.receivedAmount)} />}
                      {req.overpaidAmount > 0 && <Line label="Thừa" value={`${money(req.overpaidAmount)} (${req.refundStatus === "Refunded" ? "đã hoàn" : "chờ hoàn"})`} />}
                    </div>
                  ) : (
                    <Typography variant="body2" color="text.secondary">Chưa xác định được phiếu. Hỏi khách mã phiếu rồi gán tiền, hoặc hoàn tiền.</Typography>
                  )}
                </CardContent>
              </Card>
            </Stack>
          </Box>
        )}
      </DataState>
      {data && (
        <>
          <AssignDialog open={dialog === "assign"} busy={busy} transferAmount={tx?.amount} defaultCode={req?.code} candidates={data.mergeCandidates}
            onClose={() => setDialog(null)} onConfirm={(body) => run(() => adminService.assignPaymentIssue(id, body))} />
          <FileDialog open={dialog === "evidence"} busy={busy} onClose={() => setDialog(null)} onConfirm={(fields) => run(() => adminService.addPaymentIssueEvidence(id, fields))} />
          <FileDialog open={dialog === "refund"} busy={busy} refund owed={data.refundOwed} onClose={() => setDialog(null)}
            onConfirm={(fields) => run(() => adminService.refundPaymentIssue(id, fields))} />
          <TextDialog open={dialog === "resolve"} busy={busy} title="Đóng vấn đề" color="success" required label="Cách xử lý" maxLength={2000}
            description="Ghi rõ đã xử lý thế nào (ít nhất 10 ký tự) để người sau đọc hiểu. Vấn đề đã đóng không mở lại được."
            confirmText="Đóng vấn đề" onClose={() => setDialog(null)} onConfirm={(text) => run(() => adminService.resolvePaymentIssue(id, text))} />
        </>
      )}
    </>
  );
}
