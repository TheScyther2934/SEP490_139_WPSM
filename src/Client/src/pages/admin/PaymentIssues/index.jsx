import { useEffect, useRef, useState } from "react";
import { useNavigate, useSearchParams } from "react-router-dom";
import { useDispatch } from "react-redux";
import {
  Button, Card, CardContent, Chip, InputAdornment, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, TextField, ToggleButton,
  ToggleButtonGroup, Typography,
} from "@mui/material";
import SearchIcon from "@mui/icons-material/Search";
import AddIcon from "@mui/icons-material/Add";
import PageHeader from "../../../components/PageHeader";
import DataState from "../../../components/DataState";
import { useAsync } from "../../../hooks/useAsync";
import { usePaymentEvents } from "../../../hooks/usePaymentEvents";
import useOfficePaths, { useIsAccountant } from "../../../hooks/useOfficePaths";
import { adminService } from "../../../services/adminService";
import { notify } from "../../../store/notifySlice";
import { dateTimeVi, errorMessage, money } from "../../../utils/format";
import { issueStatus, severityOf } from "./components/issueLabels";
import OpenIssueDialog from "./components/OpenIssueDialog";
import ReconcileBar from "./components/ReconcileBar";

// Payment issues (payment flow step 4): transfers that matched no request, over/under payments, money after a cancel, what the customer
// reports. Open ones first, critical first, oldest first. The Accountant handles them; the Admin reads. Filters stay on the URL.
export default function PaymentIssues() {
  const [params, setParams] = useSearchParams();
  const navigate = useNavigate();
  const dispatch = useDispatch();
  const paths = useOfficePaths();
  const canAct = useIsAccountant();
  const status = params.get("status") ?? "Open";
  const severity = params.get("severity") ?? "";
  const search = params.get("search") ?? "";
  const [query, setQuery] = useState(search);
  const [dialog, setDialog] = useState(false);
  const [busy, setBusy] = useState(false);
  const timer = useRef(null);
  useEffect(() => () => window.clearTimeout(timer.current), []);

  const { data, loading, error, reload } = useAsync(
    () => adminService.getPaymentIssues({ status, severity: severity || undefined, search: search || undefined }), [status, severity, search]);
  usePaymentEvents(() => reload({ silent: true }));
  const set = (patch) => setParams(Object.fromEntries(Object.entries({ status, severity, search, ...patch }).filter(([, v]) => v)), { replace: true });
  // Local text state pushed to the URL after a pause (L-18).
  const type = (text) => {
    setQuery(text);
    window.clearTimeout(timer.current);
    timer.current = window.setTimeout(() => set({ search: text.trim() }), 350);
  };

  const openIssue = async (fields) => {
    setBusy(true);
    try {
      const result = await adminService.openPaymentIssue(fields);
      dispatch(notify({ message: result.message, severity: "success" }));
      setDialog(false);
      navigate(paths.paymentIssue(result.id));
    } catch (err) {
      dispatch(notify({ message: errorMessage(err), severity: "error" }));
    } finally {
      setBusy(false);
    }
  };

  return (
    <>
      <PageHeader title="Vấn đề thanh toán"
        subtitle="Tiền vào không khớp phiếu, chuyển thiếu, chuyển thừa, chuyển sau khi phiếu đã hủy, hoặc khách báo đã chuyển mà chưa thấy tiền. Kế toán gán tiền vào phiếu, hoàn tiền có chứng từ, hoặc đóng kèm cách xử lý."
        actions={canAct && <Button id="openIssue" variant="contained" startIcon={<AddIcon />} onClick={() => setDialog(true)}>Mở vấn đề</Button>} />
      <ReconcileBar canAct={canAct} onDone={() => reload({ silent: true })} />
      <Card sx={{ mb: 2 }}>
        <CardContent>
          <Stack direction={{ xs: "column", md: "row" }} spacing={2} sx={{ alignItems: { md: "center" } }}>
            <TextField id="issueSearch" size="small" label="Tìm theo tiêu đề, mã phiếu, nội dung chuyển khoản, mã sự kiện" value={query} sx={{ flex: 1 }}
              onChange={(e) => type(e.target.value)}
              slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchIcon /></InputAdornment> } }} />
            <ToggleButtonGroup size="small" exclusive value={severity} onChange={(_, v) => set({ severity: v ?? "" })}>
              <ToggleButton value="">Mọi mức</ToggleButton>
              <ToggleButton value="Critical">Nghiêm trọng</ToggleButton>
            </ToggleButtonGroup>
            <ToggleButtonGroup size="small" exclusive value={status} onChange={(_, v) => v && set({ status: v })}>
              <ToggleButton value="Open">Chưa đóng</ToggleButton>
              <ToggleButton value="Resolved">Đã đóng</ToggleButton>
              <ToggleButton value="All">Tất cả</ToggleButton>
            </ToggleButtonGroup>
          </Stack>
        </CardContent>
      </Card>
      <DataState loading={loading} error={error} onRetry={reload}>
        {data && (
          <Card>
            <TableContainer>
              <Table size="small" id="issueTable">
                <TableHead>
                  <TableRow>
                    <TableCell>#</TableCell><TableCell>Vấn đề</TableCell><TableCell>Phiếu / sự kiện</TableCell><TableCell align="right">Số tiền</TableCell>
                    <TableCell>Mở lúc</TableCell><TableCell>Người xử lý</TableCell><TableCell>Trạng thái</TableCell>
                  </TableRow>
                </TableHead>
                <TableBody>
                  {data.length === 0 ? (
                    <TableRow><TableCell colSpan={7} align="center" sx={{ py: 5 }}>Không có vấn đề nào khớp bộ lọc.</TableCell></TableRow>
                  ) : data.map((r) => {
                    const s = issueStatus(r.status);
                    const sev = severityOf(r.severity);
                    return (
                      <TableRow key={r.id} hover sx={{ cursor: "pointer" }} onClick={() => navigate(paths.paymentIssue(r.id))} data-issue={r.id}>
                        <TableCell>{r.id}</TableCell>
                        <TableCell>
                          <Stack direction="row" spacing={1} sx={{ alignItems: "center" }}>
                            {r.severity === "Critical" && <Chip size="small" label={sev.text} color={sev.color} />}
                            <Typography variant="body2" sx={{ fontWeight: 600 }}>{r.title}</Typography>
                          </Stack>
                          <Typography variant="caption" color="text.secondary">{r.kindLabel}{r.openedByName ? ` · mở bởi ${r.openedByName}` : " · hệ thống mở"}</Typography>
                        </TableCell>
                        <TableCell>
                          {r.paymentCode && <Typography variant="body2" sx={{ fontFamily: "monospace" }}>{r.paymentCode}</Typography>}
                          {r.projectCode && <Typography variant="caption" color="text.secondary">{r.projectCode}</Typography>}
                          {!r.paymentCode && !r.projectCode && "—"}
                        </TableCell>
                        <TableCell align="right" sx={{ whiteSpace: "nowrap", fontWeight: 600 }}>{r.amount != null ? money(r.amount) : "—"}</TableCell>
                        <TableCell sx={{ whiteSpace: "nowrap" }}>{dateTimeVi(r.openedAt)}</TableCell>
                        <TableCell>{r.assignedToName ?? "—"}</TableCell>
                        <TableCell><Chip size="small" label={s.text} color={s.color} data-status={r.status} /></TableCell>
                      </TableRow>
                    );
                  })}
                </TableBody>
              </Table>
            </TableContainer>
          </Card>
        )}
      </DataState>
      <OpenIssueDialog open={dialog} busy={busy} onClose={() => setDialog(false)} onConfirm={openIssue} />
    </>
  );
}
