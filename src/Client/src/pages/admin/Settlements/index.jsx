import { useEffect, useRef, useState } from "react";
import { useNavigate, useSearchParams } from "react-router-dom";
import {
  Card, CardContent, Chip, InputAdornment, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, TextField, ToggleButton,
  ToggleButtonGroup, Typography,
} from "@mui/material";
import SearchIcon from "@mui/icons-material/Search";
import PageHeader from "../../../components/PageHeader";
import DataState from "../../../components/DataState";
import { useAsync } from "../../../hooks/useAsync";
import { usePaymentEvents } from "../../../hooks/usePaymentEvents";
import { adminService } from "../../../services/adminService";
import useOfficePaths from "../../../hooks/useOfficePaths";
import { dateTimeVi, dateVi, money } from "../../../utils/format";
import { SETTLEMENT_STATUS, settlementStatus } from "./components/settlementLabels";

// Settlement requests (phiếu tất toán MSKTT, payment flow step 7): reported by the Manager once the event is operated, approved and sent by the
// Accountant, paid by transfer (SePay) or cash. Waiting for approval first. Filters stay on the URL.
export default function Settlements() {
  const [params, setParams] = useSearchParams();
  const navigate = useNavigate();
  const paths = useOfficePaths();
  const status = params.get("status") ?? "";
  const search = params.get("search") ?? "";
  const [query, setQuery] = useState(search);
  const timer = useRef(null);
  useEffect(() => () => window.clearTimeout(timer.current), []);

  const { data, loading, error, reload } = useAsync(() => adminService.getSettlements({ status: status || undefined, search: search || undefined }), [status, search]);
  usePaymentEvents(() => reload({ silent: true }));
  const set = (patch) => setParams(Object.fromEntries(Object.entries({ status, search, ...patch }).filter(([, v]) => v)), { replace: true });
  // Local text state pushed to the URL after a pause (L-18).
  const type = (text) => {
    setQuery(text);
    window.clearTimeout(timer.current);
    timer.current = window.setTimeout(() => set({ search: text.trim() }), 350);
  };

  return (
    <>
      <PageHeader title="Tất toán" subtitle="Quản lý báo đã điều hành xong thì hệ thống lập phiếu tất toán. Kế toán kiểm tra số tiền, duyệt để gửi khách (có mã QR) hoặc trả lại; khách chuyển khoản hoặc trả tiền mặt cho kế toán." />
      <Card sx={{ mb: 2 }}>
        <CardContent>
          <Stack direction={{ xs: "column", md: "row" }} spacing={2} sx={{ alignItems: { md: "center" } }}>
            <TextField id="settlementSearch" size="small" label="Tìm theo mã phiếu, mã sự kiện, tên khách" value={query} sx={{ flex: 1 }}
              onChange={(e) => type(e.target.value)}
              slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchIcon /></InputAdornment> } }} />
            <ToggleButtonGroup size="small" exclusive value={status} onChange={(_, v) => set({ status: v ?? "" })}>
              <ToggleButton value="">Tất cả</ToggleButton>
              {Object.entries(SETTLEMENT_STATUS).map(([value, s]) => <ToggleButton key={value} value={value}>{s.text}</ToggleButton>)}
            </ToggleButtonGroup>
          </Stack>
        </CardContent>
      </Card>
      <DataState loading={loading} error={error} onRetry={reload}>
        {data && (
          <Card>
            <TableContainer>
              <Table size="small" id="settlementTable">
                <TableHead>
                  <TableRow>
                    <TableCell>Phiếu</TableCell><TableCell>Sự kiện</TableCell><TableCell>Khách</TableCell><TableCell>Quản lý</TableCell>
                    <TableCell align="right">Số tiền</TableCell><TableCell>Báo xong lúc</TableCell><TableCell>Trạng thái</TableCell>
                  </TableRow>
                </TableHead>
                <TableBody>
                  {data.length === 0 ? (
                    <TableRow><TableCell colSpan={7} align="center" sx={{ py: 5 }}>Chưa có phiếu tất toán nào khớp bộ lọc.</TableCell></TableRow>
                  ) : data.map((r) => {
                    const s = settlementStatus(r.status);
                    return (
                      <TableRow key={r.id} hover sx={{ cursor: "pointer" }} onClick={() => navigate(paths.settlement(r.id))} data-settlement={r.id}>
                        <TableCell sx={{ fontFamily: "monospace", whiteSpace: "nowrap" }}>{r.code}</TableCell>
                        <TableCell>
                          <Typography variant="body2" sx={{ fontWeight: 600 }}>{r.projectCode}</Typography>
                          <Typography variant="caption" color="text.secondary">{r.hallName} · {dateVi(r.eventDate)}</Typography>
                        </TableCell>
                        <TableCell>{r.customerName}</TableCell>
                        <TableCell>{r.managerName}</TableCell>
                        <TableCell align="right" sx={{ whiteSpace: "nowrap", fontWeight: 600 }}>{money(r.amount)}</TableCell>
                        <TableCell sx={{ whiteSpace: "nowrap" }}>{dateTimeVi(r.createdAt)}</TableCell>
                        <TableCell><Chip size="small" label={s.text} color={s.color} /></TableCell>
                      </TableRow>
                    );
                  })}
                </TableBody>
              </Table>
            </TableContainer>
          </Card>
        )}
      </DataState>
    </>
  );
}
