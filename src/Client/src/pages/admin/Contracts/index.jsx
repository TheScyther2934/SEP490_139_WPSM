import { useEffect, useRef, useState } from "react";
import { Link as RouterLink, useNavigate, useSearchParams } from "react-router-dom";
import {
  Button, Card, CardContent, Chip, InputAdornment, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TablePagination, TableRow, TextField,
  ToggleButton, ToggleButtonGroup, Typography,
} from "@mui/material";
import AddIcon from "@mui/icons-material/Add";
import SearchIcon from "@mui/icons-material/Search";
import PageHeader from "../../../components/PageHeader";
import DataState from "../../../components/DataState";
import { useAsync } from "../../../hooks/useAsync";
import { usePaymentEvents } from "../../../hooks/usePaymentEvents";
import { adminService } from "../../../services/adminService";
import useOfficePaths, { useIsAccountant } from "../../../hooks/useOfficePaths";
import { dateTimeVi, dateVi, money } from "../../../utils/format";
import { DRAFT_STATUS, depositOption, draftStatus } from "./components/contractLabels";

// Accountant contracts: drafts, contracts waiting for the deposit (hall held), paid (event created), cancelled. Filters stay on the URL.
export default function Contracts() {
  const [params, setParams] = useSearchParams();
  const navigate = useNavigate();
  const paths = useOfficePaths();
  const canAct = useIsAccountant();
  const status = params.get("status") ?? "";
  const search = params.get("search") ?? "";
  const page = Number(params.get("page") ?? 1);
  const [query, setQuery] = useState(search);
  const timer = useRef(null);
  useEffect(() => () => window.clearTimeout(timer.current), []);

  const { data, loading, error, reload } = useAsync(() => adminService.getContractDrafts({ status: status || undefined, search: search || undefined, page }),
    [status, search, page]);
  // Statuses change when SePay reports money: refresh the list on each payment event (no polling).
  usePaymentEvents(() => reload({ silent: true }));
  const set = (patch) => {
    const next = Object.fromEntries(Object.entries({ status, search, page: 1, ...patch }).filter(([, v]) => v !== "" && v !== null && v !== undefined));
    if (next.page === 1) delete next.page;
    setParams(next, { replace: true });
  };
  // Local text state pushed to the URL after a pause (L-18).
  const type = (text) => {
    setQuery(text);
    window.clearTimeout(timer.current);
    timer.current = window.setTimeout(() => set({ search: text.trim() }), 350);
  };

  return (
    <>
      <PageHeader title="Hợp đồng" subtitle="Lập hợp đồng, tạo phiếu cọc theo cách khách trả (tiền mặt hoặc chuyển khoản tại quầy, hay về nhà chuyển khoản), xác nhận đã nhận cọc. Sự kiện chỉ được tạo khi đã cọc."
        actions={canAct && <Button id="newContract" variant="contained" startIcon={<AddIcon />} component={RouterLink} to={paths.contractNew}>Lập hợp đồng</Button>} />
      <Card sx={{ mb: 2 }}>
        <CardContent>
          <Stack direction={{ xs: "column", md: "row" }} spacing={2} alignItems={{ md: "center" }}>
            <TextField id="contractSearch" size="small" label="Tìm theo tên khách, email, số điện thoại, mã phiếu, mã sự kiện" value={query} sx={{ flex: 1 }}
              onChange={(e) => type(e.target.value)}
              slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchIcon /></InputAdornment> } }} />
            <ToggleButtonGroup size="small" exclusive value={status} onChange={(_, v) => set({ status: v ?? "" })}>
              <ToggleButton value="">Tất cả</ToggleButton>
              {Object.entries(DRAFT_STATUS).map(([value, s]) => <ToggleButton key={value} value={value}>{s.text}</ToggleButton>)}
              <ToggleButton value="AwaitingTransfer" id="filterAwaitingTransfer">Chờ khách chuyển khoản</ToggleButton>
            </ToggleButtonGroup>
          </Stack>
        </CardContent>
      </Card>
      <DataState loading={loading} error={error} onRetry={reload}>
        {data && (
          <Card>
            <TableContainer>
              <Table size="small" id="contractTable">
                <TableHead>
                  <TableRow>
                    <TableCell>Khách</TableCell><TableCell>Sảnh · ca · ngày cưới</TableCell><TableCell align="right">Giá trị</TableCell>
                    <TableCell align="right">Cọc</TableCell><TableCell>Quản lý điều hành</TableCell><TableCell>Phiếu cọc</TableCell><TableCell>Trạng thái</TableCell>
                  </TableRow>
                </TableHead>
                <TableBody>
                  {data.items.length === 0 ? (
                    <TableRow><TableCell colSpan={7} align="center" sx={{ py: 5 }}>Chưa có hợp đồng nào khớp bộ lọc.</TableCell></TableRow>
                  ) : data.items.map((d) => {
                    const s = draftStatus(d.status);
                    return (
                      <TableRow key={d.id} hover sx={{ cursor: "pointer" }} onClick={() => navigate(paths.contract(d.id))} data-draft={d.id}>
                        <TableCell>
                          <Typography variant="body2" fontWeight={600}>{d.coupleName}</Typography>
                          <Typography variant="caption" color="text.secondary">{d.customerEmail}</Typography>
                        </TableCell>
                        <TableCell>{d.hallName} · {d.slotName} · {dateVi(d.eventDate)}</TableCell>
                        <TableCell align="right" sx={{ whiteSpace: "nowrap" }}>{money(d.contractValue)}</TableCell>
                        <TableCell align="right" sx={{ whiteSpace: "nowrap" }}>{money(d.depositAmount)}</TableCell>
                        <TableCell>{d.managerName}</TableCell>
                        <TableCell sx={{ fontFamily: "monospace", whiteSpace: "nowrap" }}>
                          {d.paymentCode ?? "—"}
                          {d.paymentOption && <Typography variant="caption" color="text.secondary" sx={{ display: "block", fontFamily: "inherit" }} data-field="rowOption">{depositOption(d.paymentOption).text}</Typography>}
                          {d.status === "Issued" && d.holdUntil && <Typography variant="caption" color="warning.main" sx={{ display: "block", fontFamily: "inherit" }}>giữ đến {dateTimeVi(d.holdUntil)}</Typography>}
                        </TableCell>
                        <TableCell>
                          <Chip size="small" label={s.text} color={s.color} />
                          {d.projectCode && <Typography variant="caption" sx={{ display: "block", mt: 0.5, whiteSpace: "nowrap" }}>{d.projectCode}</Typography>}
                        </TableCell>
                      </TableRow>
                    );
                  })}
                </TableBody>
              </Table>
            </TableContainer>
            <TablePagination component="div" count={data.total} page={data.page - 1} rowsPerPage={data.pageSize} rowsPerPageOptions={[data.pageSize]}
              onPageChange={(_, next) => set({ page: next + 1 })} labelDisplayedRows={({ from, to, count }) => `${from}–${to} trên ${count} hợp đồng`} />
          </Card>
        )}
      </DataState>
    </>
  );
}
