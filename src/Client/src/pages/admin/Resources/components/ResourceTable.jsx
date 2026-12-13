import { Button, Chip, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, Typography } from "@mui/material";

const STATUS_LABEL = { Active: "Đang dùng", Maintenance: "Đang bảo trì", Retired: "Đã loại bỏ" };
const STATUS_COLOR = { Active: { bgcolor: "success.light", color: "success.main" }, Maintenance: { bgcolor: "warning.light", color: "warning.dark" }, Retired: { bgcolor: "#eceff3", color: "text.secondary" } };

// RESOURCE-STATUS Admin screen: CRUD of the shared equipment pool, plus the three statuses.
export default function ResourceTable({ items, busy, readOnly, onEdit, onStatus }) {
  return (
    <TableContainer>
      <Table id="resourceTable" size="small" sx={{ "& td, & th": { py: 1.25 } }}>
        <TableHead>
          <TableRow>
            <TableCell sx={{ width: 64 }}>Mã</TableCell><TableCell>Tên</TableCell><TableCell>Loại</TableCell>
            <TableCell align="right">Tổng số lượng</TableCell><TableCell align="center">Trạng thái</TableCell>
            {!readOnly && <TableCell align="right">Thao tác</TableCell>}
          </TableRow>
        </TableHead>
        <TableBody>
          {items.length === 0 ? (
            <TableRow><TableCell colSpan={readOnly ? 5 : 6} align="center" sx={{ py: 4, color: "text.secondary" }}>Chưa có tài nguyên nào.</TableCell></TableRow>
          ) : items.map((r) => (
            <TableRow key={r.resourceId} hover data-resource={r.resourceId}>
              <TableCell sx={{ color: "primary.main", fontWeight: 600 }}>{r.resourceId}</TableCell>
              <TableCell sx={{ fontWeight: 500 }}>{r.name}</TableCell>
              <TableCell>{r.type}</TableCell>
              <TableCell align="right" sx={{ fontVariantNumeric: "tabular-nums" }}>{r.totalQuantity}</TableCell>
              <TableCell align="center">
                <Chip size="small" label={STATUS_LABEL[r.status] ?? r.status} sx={STATUS_COLOR[r.status]} />
                {r.statusNote && <Typography variant="caption" color="text.secondary" sx={{ display: "block", mt: 0.5 }}>{r.statusNote}</Typography>}
              </TableCell>
              {!readOnly && (
                <TableCell align="right" sx={{ whiteSpace: "nowrap" }}>
                  <Button size="small" onClick={() => onEdit(r)}>Sửa</Button>
                  {r.status !== "Maintenance" && <Button size="small" color="warning" disabled={busy} onClick={() => onStatus(r, "Maintenance")}>Bảo trì</Button>}
                  {r.status !== "Active" && <Button size="small" color="success" disabled={busy} onClick={() => onStatus(r, "Active")}>Dùng lại</Button>}
                  {r.status !== "Retired" && <Button size="small" color="error" disabled={busy} onClick={() => onStatus(r, "Retired")}>Loại bỏ</Button>}
                </TableCell>
              )}
            </TableRow>
          ))}
        </TableBody>
      </Table>
    </TableContainer>
  );
}
