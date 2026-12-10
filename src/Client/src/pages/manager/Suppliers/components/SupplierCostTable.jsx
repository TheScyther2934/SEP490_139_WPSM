import { Chip, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, Typography } from "@mui/material";
import { dateVi, money } from "../../../../utils/format";

const STATUS_LABEL = { Due: "Chưa chi", Paid: "Đã chi" };
const STATUS_COLOR = { Due: { bgcolor: "warning.light", color: "warning.dark" }, Paid: { bgcolor: "success.light", color: "success.main" } };
const METHOD_LABEL = { Cash: "Tiền mặt", Bank: "Chuyển khoản" };

// SUPPLIER-PAYMENT: chi phí trả nhà cung cấp đã ghi cho sự kiện này. Manager chỉ xem; Kế toán/Admin xác nhận đã chi ở trang quản lý.
export default function SupplierCostTable({ items }) {
  return (
    <TableContainer>
      <Table id="supplierCostTable" size="small" sx={{ "& td, & th": { py: 1 } }}>
        <TableHead>
          <TableRow>
            <TableCell>Nhà cung cấp</TableCell><TableCell>Dòng dịch vụ</TableCell><TableCell>Nội dung</TableCell>
            <TableCell align="right">Số tiền</TableCell><TableCell align="center">Trạng thái</TableCell><TableCell>Chi ngày</TableCell>
          </TableRow>
        </TableHead>
        <TableBody>
          {items.length === 0 ? (
            <TableRow><TableCell colSpan={6} align="center" sx={{ py: 3, color: "text.secondary" }}>Chưa có khoản chi nào cho nhà cung cấp.</TableCell></TableRow>
          ) : items.map((p) => (
            <TableRow key={p.id}>
              <TableCell>{p.supplierName}<Typography variant="caption" color="text.secondary" display="block">{p.serviceType}</Typography></TableCell>
              <TableCell>{p.lineLabel}</TableCell>
              <TableCell>{p.description}</TableCell>
              <TableCell align="right" sx={{ fontVariantNumeric: "tabular-nums" }}>{money(p.amount)}</TableCell>
              <TableCell align="center">
                <Chip size="small" label={STATUS_LABEL[p.status] ?? p.status} sx={STATUS_COLOR[p.status]} />
                {p.status === "Paid" && <Typography variant="caption" color="text.secondary" display="block">{METHOD_LABEL[p.paymentMethod] ?? p.paymentMethod}</Typography>}
              </TableCell>
              <TableCell>{p.paidDate ? dateVi(p.paidDate) : "—"}</TableCell>
            </TableRow>
          ))}
        </TableBody>
      </Table>
    </TableContainer>
  );
}
