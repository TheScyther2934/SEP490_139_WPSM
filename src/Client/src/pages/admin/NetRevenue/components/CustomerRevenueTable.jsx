import { Fragment, useCallback, useEffect, useMemo, useReducer, useRef } from "react";
import { Link as RouterLink, useSearchParams } from "react-router-dom";
import {
  Box, Card, Checkbox, Collapse, FormControlLabel, IconButton, InputAdornment, Link, Stack, Table, TableBody, TableCell, TableContainer, TableFooter,
  TableHead, TablePagination, TableRow, TextField, Typography,
} from "@mui/material";
import KeyboardArrowDownIcon from "@mui/icons-material/KeyboardArrowDown";
import KeyboardArrowRightIcon from "@mui/icons-material/KeyboardArrowRight";
import SearchIcon from "@mui/icons-material/Search";
import DataState from "../../../../components/DataState";
import StatusChip from "../../../../components/StatusChip";
import { useAsync } from "../../../../hooks/useAsync";
import { adminService } from "../../../../services/adminService";
import useOfficePaths from "../../../../hooks/useOfficePaths";
import { dateVi, money, slotLabel } from "../../../../utils/format";

const METHOD = { Cash: "Tiền mặt", Bank: "Chuyển khoản" };
const MONEY_CELL = { fontVariantNumeric: "tabular-nums", whiteSpace: "nowrap" };

function tableReducer(state, action) {
  switch (action.type) {
    case "SET_QUERY":
      return { ...state, query: action.value, page: 0 };
    case "SET_PAGE":
      return { ...state, page: action.page };
    case "SET_ROWS_PER_PAGE":
      return { ...state, rowsPerPage: action.rowsPerPage, page: 0 };
    case "TOGGLE_ROW":
      return { ...state, open: { ...state.open, [action.id]: !state.open[action.id] } };
    case "RESET_PAGE":
      return { ...state, page: 0 };
    default:
      return state;
  }
}

// Customers whose wedding is in the range; "Đã thu" is everything paid for those events (also deposits paid earlier),
// so "Còn phải thu" is what each customer still owes. Largest debt first (sorted by the API).
export default function CustomerRevenueTable({ from, to }) {
  const { data, loading, error, reload } = useAsync(() => adminService.getRevenueByCustomer(from, to), [from, to]);
  // Filters live on the query string (F5 and shared links keep them); the search box keeps its own state while typing (L-18).
  const [params, setParams] = useSearchParams();
  const [state, dispatchTable] = useReducer(tableReducer, params.get("customer") ?? "", (initialQuery) => ({
    query: initialQuery,
    open: {},
    page: 0,
    rowsPerPage: 25,
  }));
  const timer = useRef(null);
  useEffect(() => () => window.clearTimeout(timer.current), []);

  const owingOnly = params.get("owing") === "1";
  const setParam = useCallback((key, value) => setParams((p) => {
    const next = new URLSearchParams(p);
    if (value) next.set(key, value); else next.delete(key);
    return next;
  }, { replace: true }), [setParams]);

  const setQuery = useCallback((value) => {
    dispatchTable({ type: "SET_QUERY", value });
    window.clearTimeout(timer.current);
    timer.current = window.setTimeout(() => setParam("customer", value.trim()), 300);
  }, [setParam]);

  const toggle = useCallback((id) => dispatchTable({ type: "TOGGLE_ROW", id }), []);

  const rows = useMemo(() => {
    const q = state.query.trim().toLowerCase();
    return (data ?? []).filter((c) => (!owingOnly || c.outstanding > 0)
      && (!q || c.customerName.toLowerCase().includes(q) || (c.phone ?? "").includes(q) || c.email.toLowerCase().includes(q)
        || c.events.some((e) => e.projectCode.toLowerCase().includes(q))));
  }, [data, owingOnly, state.query]);

  const totals = useMemo(() => rows.reduce((acc, r) => ({
    events: acc.events + r.events.length,
    contractValue: acc.contractValue + r.contractValue,
    addonValue: acc.addonValue + r.addonValue,
    received: acc.received + r.received,
    outstanding: acc.outstanding + r.outstanding,
  }), { events: 0, contractValue: 0, addonValue: 0, received: 0, outstanding: 0 }), [rows]);

  const safePage = Math.min(state.page, Math.max(0, Math.ceil(rows.length / state.rowsPerPage) - 1));
  const pagedRows = useMemo(() => {
    const start = safePage * state.rowsPerPage;
    return rows.slice(start, start + state.rowsPerPage);
  }, [rows, safePage, state.rowsPerPage]);

  return (
    <Card sx={{ mt: 3 }}>
      <Stack direction={{ xs: "column", md: "row" }} spacing={2} sx={{ p: 2, borderBottom: 1, borderColor: "divider", alignItems: { md: "center" } }}>
        <Box sx={{ flex: 1 }}>
          <Typography variant="h6">Chi tiết theo khách hàng</Typography>
          <Typography variant="body2" color="text.secondary">
            Khách có ngày cưới từ {dateVi(from)} đến {dateVi(to)}. "Đã thu" gồm mọi khoản khách đã trả cho tiệc, kể cả tiền cọc trả trước.
          </Typography>
        </Box>
        <TextField size="small" placeholder="Tên, SĐT, email, mã sự kiện" value={state.query} onChange={(e) => setQuery(e.target.value)} sx={{ width: { md: 280 } }}
          slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchIcon fontSize="small" /></InputAdornment> }, htmlInput: { id: "customerRevenueSearch", "aria-label": "Tìm khách hàng" } }} />
        <FormControlLabel control={<Checkbox id="customerRevenueOwing" checked={owingOnly} onChange={(e) => { dispatchTable({ type: "RESET_PAGE" }); setParam("owing", e.target.checked ? "1" : ""); }} />} label="Chỉ khách còn nợ" />
      </Stack>
      <DataState loading={loading} error={error} onRetry={reload}>
        <TableContainer>
          <Table id="customerRevenueTable" size="small">
            <TableHead>
              <TableRow>
                <TableCell sx={{ width: 48 }} />
                <TableCell>Khách hàng</TableCell><TableCell>Số điện thoại</TableCell><TableCell align="center">Số tiệc</TableCell>
                <TableCell align="right">Giá trị hợp đồng</TableCell><TableCell align="right">Phát sinh</TableCell>
                <TableCell align="right">Đã thu</TableCell><TableCell align="right">Còn phải thu</TableCell>
              </TableRow>
            </TableHead>
            <TableBody>
              {pagedRows.length === 0 ? (
                <TableRow><TableCell colSpan={8} align="center" sx={{ py: 4, color: "text.secondary" }}>Không có khách hàng phù hợp.</TableCell></TableRow>
              ) : pagedRows.map((c) => (
                <Fragment key={c.customerId}>
                  <TableRow hover data-customer={c.customerId} onClick={() => toggle(c.customerId)} sx={{ cursor: "pointer", "& > td": { borderBottom: state.open[c.customerId] ? 0 : undefined } }}>
                    <TableCell>
                      <IconButton size="small" aria-label={state.open[c.customerId] ? "Thu gọn" : "Xem chi tiết"} aria-expanded={!!state.open[c.customerId]}>
                        {state.open[c.customerId] ? <KeyboardArrowDownIcon /> : <KeyboardArrowRightIcon />}
                      </IconButton>
                    </TableCell>
                    <TableCell sx={{ fontWeight: 500 }}>
                      {c.customerName}
                      <Typography variant="caption" color="text.secondary" sx={{ display: "block" }}>{c.email}</Typography>
                    </TableCell>
                    <TableCell>{c.phone || "—"}</TableCell>
                    <TableCell align="center">{c.events.length}</TableCell>
                    <TableCell align="right" sx={MONEY_CELL}>{money(c.contractValue)}</TableCell>
                    <TableCell align="right" sx={MONEY_CELL}>{money(c.addonValue)}</TableCell>
                    <TableCell align="right" sx={MONEY_CELL}>{money(c.received)}</TableCell>
                    <TableCell align="right" sx={{ ...MONEY_CELL, fontWeight: 600, color: c.outstanding > 0 ? "error.main" : "success.main" }}>{money(c.outstanding)}</TableCell>
                  </TableRow>
                  <TableRow>
                    <TableCell colSpan={8} sx={{ py: 0, bgcolor: "action.hover" }}>
                      <Collapse in={!!state.open[c.customerId]} unmountOnExit>
                        <CustomerDetail customer={c} />
                      </Collapse>
                    </TableCell>
                  </TableRow>
                </Fragment>
              ))}
            </TableBody>
            {rows.length > 0 && (
              <TableFooter>
                <TableRow data-total sx={{ "& td": { fontWeight: 700, color: "text.primary", fontSize: 14 } }}>
                  <TableCell />
                  <TableCell>Tổng cộng ({rows.length} khách)</TableCell>
                  <TableCell />
                  <TableCell align="center">{totals.events}</TableCell>
                  <TableCell align="right" sx={MONEY_CELL}>{money(totals.contractValue)}</TableCell>
                  <TableCell align="right" sx={MONEY_CELL}>{money(totals.addonValue)}</TableCell>
                  <TableCell align="right" sx={MONEY_CELL}>{money(totals.received)}</TableCell>
                  <TableCell align="right" sx={MONEY_CELL}>{money(totals.outstanding)}</TableCell>
                </TableRow>
              </TableFooter>
            )}
          </Table>
        </TableContainer>
        {rows.length > 25 && (
          <TablePagination
            component="div"
            count={rows.length}
            page={safePage}
            rowsPerPage={state.rowsPerPage}
            rowsPerPageOptions={[25, 50, 100]}
            onPageChange={(_, next) => dispatchTable({ type: "SET_PAGE", page: next })}
            onRowsPerPageChange={(e) => dispatchTable({ type: "SET_ROWS_PER_PAGE", rowsPerPage: Number(e.target.value) })}
            labelRowsPerPage="Số khách/trang"
            labelDisplayedRows={({ from: f, to: t, count }) => `${f}–${t} trên ${count} khách`}
          />
        )}
      </DataState>
    </Card>
  );
}

// The events of one customer and every payment received for them.
function CustomerDetail({ customer }) {
  const paths = useOfficePaths();
  return (
    <Box data-customer-detail={customer.customerId} sx={{ py: 2, pl: 7, pr: 2, display: "grid", gap: 2.5, maxWidth: 1100 }}>
      <Box>
        <Typography variant="subtitle2" gutterBottom>Tiệc cưới</Typography>
        <Table size="small">
          <TableHead>
            <TableRow>
              <TableCell>Mã sự kiện</TableCell><TableCell>Sảnh · ca</TableCell><TableCell>Ngày cưới</TableCell><TableCell>Trạng thái</TableCell>
              <TableCell align="right">Hợp đồng</TableCell><TableCell align="right">Phát sinh</TableCell><TableCell align="right">Đã thu</TableCell><TableCell align="right">Còn phải thu</TableCell>
            </TableRow>
          </TableHead>
          <TableBody>
            {customer.events.map((e) => (
              <TableRow key={e.projectCode}>
                <TableCell sx={{ whiteSpace: "nowrap" }}><Link component={RouterLink} to={paths.project(e.projectCode)} onClick={(ev) => ev.stopPropagation()}>{e.projectCode}</Link></TableCell>
                <TableCell>{e.hall} · {slotLabel(e.slot)}</TableCell>
                <TableCell>{dateVi(e.eventDate)}</TableCell>
                <TableCell><StatusChip kind="project" status={e.status} /></TableCell>
                <TableCell align="right" sx={MONEY_CELL}>{money(e.contractValue)}</TableCell>
                <TableCell align="right" sx={MONEY_CELL}>{money(e.addonValue)}</TableCell>
                <TableCell align="right" sx={MONEY_CELL}>{money(e.received)}</TableCell>
                <TableCell align="right" sx={MONEY_CELL}>{money(e.outstanding)}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </Box>
      <Box>
        <Typography variant="subtitle2" gutterBottom>Khoản đã thu</Typography>
        {customer.payments.length === 0 ? (
          <Typography variant="body2" color="text.secondary">Chưa thu khoản nào.</Typography>
        ) : (
          <Table size="small">
            <TableHead>
              <TableRow><TableCell>Ngày thu</TableCell><TableCell>Khoản</TableCell><TableCell>Hình thức</TableCell><TableCell align="right">Số tiền</TableCell></TableRow>
            </TableHead>
            <TableBody>
              {customer.payments.map((p, i) => (
                <TableRow key={i} data-payment>
                  <TableCell>{dateVi(p.paidDate)}</TableCell>
                  <TableCell>
                    {p.type}
                    <Typography variant="caption" color="text.secondary" sx={{ display: "block" }}>
                      {customer.events.length > 1 ? `${p.projectCode} · ` : ""}{p.recordedBy ? `Ghi nhận: ${p.recordedBy}` : ""}
                    </Typography>
                  </TableCell>
                  <TableCell>{METHOD[p.method] ?? p.method ?? "—"}</TableCell>
                  <TableCell align="right" sx={MONEY_CELL}>{money(p.amount)}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        )}
      </Box>
    </Box>
  );
}
