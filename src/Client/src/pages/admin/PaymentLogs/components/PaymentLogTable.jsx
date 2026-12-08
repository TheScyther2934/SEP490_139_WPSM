import { useEffect, useRef, useState } from "react";
import { Link as RouterLink } from "react-router-dom";
import {
  Box, Button, Card, CardContent, Chip, Divider, Drawer, IconButton, InputAdornment, Link, MenuItem, Stack, Table, TableBody, TableCell,
  TableContainer, TableHead, TablePagination, TableRow, TextField, Typography,
} from "@mui/material";
import SearchIcon from "@mui/icons-material/Search";
import CloseIcon from "@mui/icons-material/Close";
import FilterAltOffIcon from "@mui/icons-material/FilterAltOff";
import DataState from "../../../../components/DataState";
import { useAsync } from "../../../../hooks/useAsync";
import { adminService } from "../../../../services/adminService";
import useOfficePaths from "../../../../hooks/useOfficePaths";
import { dateTimeVi, roleLabel } from "../../../../utils/format";
import { actionColor, actionText } from "./paymentLogLabels";

const EMPTY = { search: "", action: "", from: "", to: "" };

// Payment log: every step from creating a request to the SePay webhook (append-only). Search, action, date range, paging, details drawer.
export default function PaymentLogTable({ initial = {}, onFiltersChange }) {
  const paths = useOfficePaths();
  const [filters, setFilters] = useState({ ...EMPTY, ...initial });
  const [query, setQuery] = useState(filters.search);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);
  const [selected, setSelected] = useState(null);
  const timer = useRef(null);
  const invalidRange = filters.from && filters.to && filters.from > filters.to;
  const params = Object.fromEntries(Object.entries(filters).filter(([, v]) => v));

  const { data, loading, error, reload } = useAsync(
    () => (invalidRange ? Promise.resolve(null) : adminService.getPaymentLogs({ ...params, page, pageSize })),
    [JSON.stringify(params), page, pageSize]
  );
  useEffect(() => () => window.clearTimeout(timer.current), []);

  const change = (patch) => {
    const next = { ...filters, ...patch };
    setFilters(next);
    setPage(1);
    onFiltersChange?.(next);
  };
  // Local text state, pushed to the URL after a pause (L-18).
  const search = (text) => {
    setQuery(text);
    window.clearTimeout(timer.current);
    timer.current = window.setTimeout(() => change({ search: text.trim() }), 350);
  };
  const date = (key, text) => (
    <TextField type="date" size="small" label={text} value={filters[key]} onChange={(e) => change({ [key]: e.target.value })}
      error={!!invalidRange} helperText={invalidRange && key === "to" ? "Phải sau ngày bắt đầu" : ""} slotProps={{ inputLabel: { shrink: true } }} />
  );
  const hasFilters = Object.values(filters).some(Boolean);

  return (
    <>
      <Card sx={{ mb: 2 }}>
        <CardContent>
          <Stack direction={{ xs: "column", md: "row" }} spacing={2} useFlexGap flexWrap="wrap" alignItems={{ md: "center" }}>
            <TextField id="paymentLogSearch" size="small" label="Tìm theo mã phiếu, mã sự kiện, người thực hiện, nội dung" value={query}
              onChange={(e) => search(e.target.value)} sx={{ flex: 1, minWidth: 280 }}
              slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchIcon /></InputAdornment> } }} />
            <TextField id="paymentLogAction" select size="small" label="Hoạt động" value={filters.action} onChange={(e) => change({ action: e.target.value })}
              sx={{ minWidth: 200 }} slotProps={{ select: { displayEmpty: true }, inputLabel: { shrink: true } }}>
              <MenuItem value="">Tất cả hoạt động</MenuItem>
              {(data?.actions ?? []).map((a) => <MenuItem key={a} value={a}>{actionText(a)}</MenuItem>)}
            </TextField>
            {date("from", "Từ ngày")}
            {date("to", "Đến ngày")}
            <Button size="small" startIcon={<FilterAltOffIcon />} disabled={!hasFilters} onClick={() => { setQuery(""); change(EMPTY); }}>Xóa bộ lọc</Button>
          </Stack>
        </CardContent>
      </Card>

      <DataState loading={loading} error={error} onRetry={reload}>
        {data && (
          <Card>
            <TableContainer>
              <Table size="small" id="paymentLogTable">
                <TableHead>
                  <TableRow>
                    <TableCell>Thời gian</TableCell><TableCell>Người thực hiện</TableCell><TableCell>Hoạt động</TableCell>
                    <TableCell>Mã phiếu</TableCell><TableCell>Sự kiện</TableCell><TableCell>Nội dung</TableCell>
                  </TableRow>
                </TableHead>
                <TableBody>
                  {data.items.length === 0 ? (
                    <TableRow><TableCell colSpan={6} align="center" sx={{ py: 5 }}>Chưa có dòng nhật ký nào khớp bộ lọc.</TableCell></TableRow>
                  ) : data.items.map((r) => (
                    <TableRow key={r.paymentLogId} hover sx={{ cursor: "pointer" }} onClick={() => setSelected(r)} data-log={r.paymentLogId}>
                      <TableCell sx={{ whiteSpace: "nowrap" }}>{dateTimeVi(r.occurredAt)}</TableCell>
                      <TableCell>
                        <Typography variant="body2" fontWeight={600}>{r.actorName}</Typography>
                        <Typography variant="caption" color="text.secondary">{roleLabel(r.actorRole)}</Typography>
                      </TableCell>
                      <TableCell><Chip size="small" label={actionText(r.action)} color={actionColor(r.action)} /></TableCell>
                      <TableCell sx={{ fontFamily: "monospace", whiteSpace: "nowrap" }}>{r.paymentCode ?? "—"}</TableCell>
                      <TableCell onClick={(e) => e.stopPropagation()} sx={{ whiteSpace: "nowrap" }}>
                        {r.projectCode ? <Link component={RouterLink} to={paths.project(r.projectCode)}>{r.projectCode}</Link> : "—"}
                      </TableCell>
                      <TableCell sx={{ maxWidth: 460 }}><Typography variant="body2" noWrap title={r.message}>{r.message}</Typography></TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </TableContainer>
            <TablePagination component="div" count={data.total} page={data.page - 1} rowsPerPage={data.pageSize} rowsPerPageOptions={[25, 50, 100]}
              onPageChange={(_, next) => setPage(next + 1)} onRowsPerPageChange={(e) => { setPageSize(Number(e.target.value)); setPage(1); }}
              labelRowsPerPage="Số dòng" labelDisplayedRows={({ from, to, count }) => `${from}–${to} trên ${count} dòng`} />
          </Card>
        )}
      </DataState>

      <Drawer anchor="right" open={!!selected} onClose={() => setSelected(null)} slotProps={{ paper: { sx: { width: { xs: "100%", sm: 560 } } } }}>
        {selected && <LogDetail log={selected} onClose={() => setSelected(null)} />}
      </Drawer>
    </>
  );
}

function LogDetail({ log, onClose }) {
  let detail = log.detail;
  try { detail = log.detail ? JSON.stringify(JSON.parse(log.detail), null, 2) : null; } catch { /* shown as stored */ }
  const facts = [
    ["Thời gian", dateTimeVi(log.occurredAt)],
    ["Người thực hiện", `${log.actorName} (${roleLabel(log.actorRole)})`],
    ["Hoạt động", actionText(log.action)],
    ["Mã phiếu", log.paymentCode ?? "—"],
    ["Sự kiện", log.projectCode ?? "—"],
    ["Giao dịch ngân hàng", log.bankTransactionId ? `#${log.bankTransactionId}` : "—"],
    ["Vấn đề", log.paymentIssueId ? `#${log.paymentIssueId}` : "—"],
    ["Địa chỉ IP", log.ipAddress ?? "—"],
    ["Mã nhóm xử lý", log.correlationId ?? "—"],
  ];
  return (
    <Box sx={{ p: 3 }} id="paymentLogDetail">
      <Stack direction="row" justifyContent="space-between" alignItems="flex-start" spacing={2}>
        <Typography variant="h6">{log.message}</Typography>
        <IconButton onClick={onClose} aria-label="Đóng"><CloseIcon /></IconButton>
      </Stack>
      <Box sx={{ display: "grid", gridTemplateColumns: "150px 1fr", rowGap: 1, columnGap: 2, my: 2 }}>
        {facts.map(([k, v]) => [
          <Typography key={`${k}-k`} variant="body2" color="text.secondary">{k}</Typography>,
          <Typography key={`${k}-v`} variant="body2" sx={{ overflowWrap: "anywhere" }}>{v}</Typography>,
        ])}
      </Box>
      <Divider sx={{ mb: 2 }} />
      <Typography variant="subtitle1" fontWeight={600} gutterBottom>Dữ liệu chi tiết</Typography>
      {detail ? (
        <Box component="pre" sx={{ m: 0, p: 1.5, bgcolor: "grey.100", borderRadius: 1, fontSize: 12, overflowX: "auto", whiteSpace: "pre-wrap", overflowWrap: "anywhere" }}>
          {detail}
        </Box>
      ) : (
        <Typography variant="body2" color="text.secondary">Không có dữ liệu chi tiết.</Typography>
      )}
    </Box>
  );
}
