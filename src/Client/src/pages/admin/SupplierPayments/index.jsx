import { useEffect, useRef, useState } from "react";
import { useSearchParams } from "react-router-dom";
import {
  Button, Card, CardContent, Chip, InputAdornment, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, TextField, ToggleButton,
  ToggleButtonGroup, Typography,
} from "@mui/material";
import SearchIcon from "@mui/icons-material/Search";
import PageHeader from "../../../components/PageHeader";
import DataState from "../../../components/DataState";
import SupplierPayDialog from "../ProjectDetail/components/SupplierPayDialog";
import { useAsync } from "../../../hooks/useAsync";
import { usePaymentEvents } from "../../../hooks/usePaymentEvents";
import { useIsAccountant } from "../../../hooks/useOfficePaths";
import { supplierPaymentService } from "../../../services/supplierService";
import { dateVi, errorMessage, money } from "../../../utils/format";

const STATUS_LABEL = { Due: "Chưa chi", Paid: "Đã chi" };
const STATUS_COLOR = { Due: { bgcolor: "warning.light", color: "warning.dark" }, Paid: { bgcolor: "success.light", color: "success.main" } };
const METHOD_LABEL = { Cash: "Tiền mặt", Bank: "Chuyển khoản" };

// SUPPLIER-PAYMENT: chi phí trả nhà cung cấp trên mọi sự kiện, một trang cho cả Admin và Kế toán (trước đây chỉ xem
// được từng sự kiện một, ở tab Nhà cung cấp của trang quản lý sự kiện). Kế toán xác nhận đã chi; Admin chỉ xem
// (Manager vẫn ghi khoản cần trả — Due — ở tab Nhà cung cấp của sự kiện, không đổi). Filters stay on the URL.
export default function SupplierPayments() {
  const [params, setParams] = useSearchParams();
  const canPay = useIsAccountant();
  const status = params.get("status") ?? "";
  const search = params.get("search") ?? "";
  const [query, setQuery] = useState(search);
  const timer = useRef(null);
  useEffect(() => () => window.clearTimeout(timer.current), []);

  const { data, loading, error, reload, setData } = useAsync(
    () => supplierPaymentService.listAll({ status: status || undefined, search: search || undefined }), [status, search]);
  usePaymentEvents(() => reload({ silent: true }));
  const [paying, setPaying] = useState(null);
  const [busy, setBusy] = useState(false);

  const set = (patch) => setParams(Object.fromEntries(Object.entries({ status, search, ...patch }).filter(([, v]) => v)), { replace: true });
  // Local text state pushed to the URL after a pause (L-18).
  const type = (text) => {
    setQuery(text);
    window.clearTimeout(timer.current);
    timer.current = window.setTimeout(() => set({ search: text.trim() }), 350);
  };

  const applyPaid = (updated) => setData((items) => items.map((p) =>
    (p.id === updated.id ? { ...p, status: updated.status, paymentMethod: updated.paymentMethod, paidDate: updated.paidDate } : p)));

  const payCash = async (paymentId) => {
    setBusy(true);
    try {
      applyPaid(await supplierPaymentService.payCash(paying.projectCode, paymentId));
      setPaying(null);
      return null;
    } catch (e) {
      return errorMessage(e);
    } finally {
      setBusy(false);
    }
  };
  const payBank = async (paymentId, file) => {
    setBusy(true);
    try {
      applyPaid(await supplierPaymentService.payBank(paying.projectCode, paymentId, file));
      setPaying(null);
      return null;
    } catch (e) {
      return errorMessage(e);
    } finally {
      setBusy(false);
    }
  };

  return (
    <>
      <PageHeader code="SUPPLIER-PAYMENT" title="Chi phí nhà cung cấp"
        subtitle="Khoản cần trả (Due) do Quản lý ghi ở từng sự kiện. Kế toán xác nhận đã chi (Paid) tại đây; Admin chỉ xem." />
      <Card sx={{ mb: 2 }}>
        <CardContent>
          <Stack direction={{ xs: "column", md: "row" }} spacing={2} sx={{ alignItems: { md: "center" } }}>
            <TextField id="supplierPaymentSearch" size="small" label="Tìm theo mã sự kiện, tên khách, nhà cung cấp" value={query} sx={{ flex: 1 }}
              onChange={(e) => type(e.target.value)}
              slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchIcon /></InputAdornment> } }} />
            <ToggleButtonGroup size="small" exclusive value={status} onChange={(_, v) => set({ status: v ?? "" })}>
              <ToggleButton value="">Tất cả</ToggleButton>
              <ToggleButton value="Due">Chưa chi</ToggleButton>
              <ToggleButton value="Paid">Đã chi</ToggleButton>
            </ToggleButtonGroup>
          </Stack>
        </CardContent>
      </Card>
      <DataState loading={loading} error={error} onRetry={reload}>
        {data && (
          <Card>
            <TableContainer>
              <Table size="small" id="supplierPaymentsTable">
                <TableHead>
                  <TableRow>
                    <TableCell>Sự kiện</TableCell><TableCell>Nhà cung cấp</TableCell><TableCell>Dòng dịch vụ</TableCell>
                    <TableCell align="right">Số tiền</TableCell><TableCell align="center">Trạng thái</TableCell><TableCell>Chi ngày</TableCell>
                    {canPay && <TableCell align="right">Thao tác</TableCell>}
                  </TableRow>
                </TableHead>
                <TableBody>
                  {data.length === 0 ? (
                    <TableRow><TableCell colSpan={canPay ? 7 : 6} align="center" sx={{ py: 5 }}>Chưa có khoản chi nào khớp bộ lọc.</TableCell></TableRow>
                  ) : data.map((p) => (
                    <TableRow key={p.id} hover data-supplier-payment={p.id}>
                      <TableCell>
                        <Typography variant="body2" sx={{ fontWeight: 600 }}>{p.projectCode}</Typography>
                        <Typography variant="caption" color="text.secondary">{p.customerName}</Typography>
                      </TableCell>
                      <TableCell>
                        {p.supplierName}
                        <Typography variant="caption" color="text.secondary" display="block">{p.serviceType}</Typography>
                      </TableCell>
                      <TableCell>{p.lineLabel}</TableCell>
                      <TableCell align="right" sx={{ fontVariantNumeric: "tabular-nums", fontWeight: 600 }}>{money(p.amount)}</TableCell>
                      <TableCell align="center">
                        <Chip size="small" label={STATUS_LABEL[p.status] ?? p.status} sx={STATUS_COLOR[p.status]} />
                        {p.status === "Paid" && <Typography variant="caption" color="text.secondary" display="block">{METHOD_LABEL[p.paymentMethod] ?? p.paymentMethod}</Typography>}
                      </TableCell>
                      <TableCell sx={{ whiteSpace: "nowrap" }}>{p.paidDate ? dateVi(p.paidDate) : "—"}</TableCell>
                      {canPay && (
                        <TableCell align="right">
                          {p.status === "Due" && <Button size="small" variant="contained" disabled={busy} onClick={() => setPaying(p)}>Xác nhận đã chi</Button>}
                        </TableCell>
                      )}
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </TableContainer>
          </Card>
        )}
      </DataState>
      {canPay && <SupplierPayDialog payment={paying} busy={busy} onClose={() => setPaying(null)} onPayCash={payCash} onPayBank={payBank} />}
    </>
  );
}
