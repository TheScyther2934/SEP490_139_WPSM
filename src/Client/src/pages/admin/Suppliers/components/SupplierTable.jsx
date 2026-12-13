import { Button, Chip, Table, TableBody, TableCell, TableContainer, TableHead, TableRow } from "@mui/material";

const STATUS_LABEL = { Active: "Hoạt động", Inactive: "Ngừng hoạt động" };
const STATUS_COLOR = { Active: { bgcolor: "success.light", color: "success.main" }, Inactive: { bgcolor: "#eceff3", color: "text.secondary" } };

// SUPPLIER-PAYMENT Admin screen: CRUD danh mục nhà cung cấp dùng chung, cùng trạng thái Active/Inactive.
export default function SupplierTable({ items, busy, readOnly, onEdit, onStatus }) {
  return (
    <TableContainer>
      <Table id="supplierTable" size="small" sx={{ "& td, & th": { py: 1.25 } }}>
        <TableHead>
          <TableRow>
            <TableCell sx={{ width: 64 }}>Mã</TableCell><TableCell>Tên</TableCell><TableCell>SĐT</TableCell>
            <TableCell>Loại dịch vụ</TableCell><TableCell align="center">Trạng thái</TableCell>
            {!readOnly && <TableCell align="right">Thao tác</TableCell>}
          </TableRow>
        </TableHead>
        <TableBody>
          {items.length === 0 ? (
            <TableRow><TableCell colSpan={readOnly ? 5 : 6} align="center" sx={{ py: 4, color: "text.secondary" }}>Chưa có nhà cung cấp nào.</TableCell></TableRow>
          ) : items.map((s) => (
            <TableRow key={s.id} hover data-supplier={s.id}>
              <TableCell sx={{ color: "primary.main", fontWeight: 600 }}>{s.id}</TableCell>
              <TableCell sx={{ fontWeight: 500 }}>{s.name}</TableCell>
              <TableCell>{s.phone || "—"}</TableCell>
              <TableCell>{s.serviceType}</TableCell>
              <TableCell align="center"><Chip size="small" label={STATUS_LABEL[s.status] ?? s.status} sx={STATUS_COLOR[s.status]} /></TableCell>
              {!readOnly && (
                <TableCell align="right" sx={{ whiteSpace: "nowrap" }}>
                  <Button size="small" onClick={() => onEdit(s)}>Sửa</Button>
                  {s.status !== "Active" && <Button size="small" color="success" disabled={busy} onClick={() => onStatus(s, "Active")}>Dùng lại</Button>}
                  {s.status !== "Inactive" && <Button size="small" color="error" disabled={busy} onClick={() => onStatus(s, "Inactive")}>Ngừng</Button>}
                </TableCell>
              )}
            </TableRow>
          ))}
        </TableBody>
      </Table>
    </TableContainer>
  );
}
