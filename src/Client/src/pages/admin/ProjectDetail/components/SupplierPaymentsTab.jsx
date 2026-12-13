import { useState } from "react";
import { Box, Button, Card, CardContent, Chip, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, Typography } from "@mui/material";
import DownloadIcon from "@mui/icons-material/Download";
import DataState from "../../../../components/DataState";
import SupplierPayDialog from "./SupplierPayDialog";
import { useAsync } from "../../../../hooks/useAsync";
import { useAction } from "../../../../hooks/useAction";
import { useIsAccountant } from "../../../../hooks/useOfficePaths";
import { supplierPaymentService } from "../../../../services/supplierService";
import { saveBlobAsFile } from "../../../../services/paymentService";
import { dateVi, errorMessage, money } from "../../../../utils/format";

const STATUS_LABEL = { Due: "Chưa chi", Paid: "Đã chi" };
const STATUS_COLOR = { Due: { bgcolor: "warning.light", color: "warning.dark" }, Paid: { bgcolor: "success.light", color: "success.main" } };
const METHOD_LABEL = { Cash: "Tiền mặt", Bank: "Chuyển khoản" };

// SUPPLIER-PAYMENT: chi phí trả nhà cung cấp theo dòng dịch vụ và lợi nhuận dự kiến của sự kiện (doanh thu - chi phí nhà cung cấp).
// Kế toán xác nhận đã chi (Manager chỉ ghi Due ở tab Nhà cung cấp của trang quản lý sự kiện); Admin chỉ xem — cùng
// khoản chi cũng xem được gộp trên mọi sự kiện ở trang riêng "Chi phí nhà cung cấp" (SUPPLIER-PAYMENT).
export default function SupplierPaymentsTab({ projectCode }) {
  const canPay = useIsAccountant();
  const payments = useAsync(() => supplierPaymentService.list(projectCode), [projectCode]);
  const profit = useAsync(() => supplierPaymentService.profit(projectCode), [projectCode]);
  const { busy, run } = useAction();
  const [paying, setPaying] = useState(null);

  const payCash = async (paymentId) => {
    try {
      const updated = await supplierPaymentService.payCash(projectCode, paymentId);
      payments.setData((items) => items.map((p) => (p.id === updated.id ? updated : p)));
      profit.reload({ silent: true });
      setPaying(null);
      return null;
    } catch (e) {
      return errorMessage(e);
    }
  };
  const payBank = async (paymentId, file) => {
    try {
      const updated = await supplierPaymentService.payBank(projectCode, paymentId, file);
      payments.setData((items) => items.map((p) => (p.id === updated.id ? updated : p)));
      profit.reload({ silent: true });
      setPaying(null);
      return null;
    } catch (e) {
      return errorMessage(e);
    }
  };
  const download = async (p) => {
    const blob = await run(() => supplierPaymentService.downloadReceipt(projectCode, p.id));
    if (blob instanceof Blob) saveBlobAsFile(blob, `Bien_nhan_NCC_${p.id}_${projectCode}.pdf`);
  };

  return (
    <Box sx={{ display: "grid", gap: 2 }}>
      <DataState loading={profit.loading} error={profit.error} onRetry={profit.reload}>
        {profit.data && (
          <Card>
            <CardContent>
              <Typography variant="h6">Lợi nhuận dự kiến</Typography>
              <Stack direction={{ xs: "column", sm: "row" }} spacing={{ xs: 0.5, sm: 3 }} sx={{ mt: 1, flexWrap: "wrap" }}>
                <Info label="Doanh thu" value={money(profit.data.revenue)} />
                <Info label="Chi phí NCC (tổng)" value={money(profit.data.supplierCostTotal)} />
                <Info label="— đã chi" value={money(profit.data.supplierCostPaid)} />
                <Info label="— còn phải chi" value={money(profit.data.supplierCostDue)} />
                <Info label="Lợi nhuận dự kiến" value={money(profit.data.expectedProfit)} emphasize />
              </Stack>
            </CardContent>
          </Card>
        )}
      </DataState>

      <Card>
        <CardContent sx={{ pb: 1 }}>
          <Typography variant="h6">Chi phí nhà cung cấp</Typography>
          <Typography variant="body2" color="text.secondary">
            {canPay ? "Manager ghi khoản cần trả (Due); xác nhận đã chi (Paid) ở đây." : "Manager ghi khoản cần trả (Due); Kế toán xác nhận đã chi (Paid)."}
          </Typography>
        </CardContent>
        <DataState loading={payments.loading} error={payments.error} onRetry={payments.reload}>
          {payments.data && (
            <TableContainer>
              <Table size="small" id="supplierPaymentsTable">
                <TableHead><TableRow>
                  <TableCell>Nhà cung cấp</TableCell><TableCell>Dòng dịch vụ</TableCell><TableCell>Nội dung</TableCell>
                  <TableCell align="right">Số tiền</TableCell><TableCell align="center">Trạng thái</TableCell>
                  <TableCell>Chi ngày</TableCell><TableCell align="right">Thao tác</TableCell>
                </TableRow></TableHead>
                <TableBody>
                  {payments.data.length === 0 ? (
                    <TableRow><TableCell colSpan={7} align="center" sx={{ py: 3, color: "text.secondary" }}>Chưa có khoản chi nào.</TableCell></TableRow>
                  ) : payments.data.map((p) => (
                    <TableRow key={p.id}>
                      <TableCell>{p.supplierName}</TableCell>
                      <TableCell>{p.lineLabel}</TableCell>
                      <TableCell>{p.description}</TableCell>
                      <TableCell align="right" sx={{ fontVariantNumeric: "tabular-nums" }}>{money(p.amount)}</TableCell>
                      <TableCell align="center">
                        <Chip size="small" label={STATUS_LABEL[p.status] ?? p.status} sx={STATUS_COLOR[p.status]} />
                        {p.status === "Paid" && <Typography variant="caption" color="text.secondary" display="block">{METHOD_LABEL[p.paymentMethod] ?? p.paymentMethod}</Typography>}
                      </TableCell>
                      <TableCell>{p.paidDate ? dateVi(p.paidDate) : "—"}</TableCell>
                      <TableCell align="right" sx={{ whiteSpace: "nowrap" }}>
                        {canPay && p.status === "Due" && <Button size="small" variant="contained" disabled={busy} onClick={() => setPaying(p)}>Xác nhận đã chi</Button>}
                        {p.status === "Paid" && p.paymentMethod === "Bank" && (
                          <Button size="small" startIcon={<DownloadIcon />} disabled={busy} onClick={() => download(p)}>Biên nhận</Button>
                        )}
                      </TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </TableContainer>
          )}
        </DataState>
      </Card>

      {canPay && <SupplierPayDialog payment={paying} busy={busy} onClose={() => setPaying(null)} onPayCash={payCash} onPayBank={payBank} />}
    </Box>
  );
}

function Info({ label, value, emphasize }) {
  return (
    <Box sx={{ minWidth: 0 }}>
      <Typography variant="caption" color="text.secondary">{label}</Typography>
      <Typography variant={emphasize ? "h6" : "body2"} fontWeight={600}>{value}</Typography>
    </Box>
  );
}
