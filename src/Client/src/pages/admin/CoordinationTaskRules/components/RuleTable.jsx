import { Button, Chip, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, Typography } from "@mui/material";

const DEPARTMENT_LABEL = { Kitchen: "Bếp", Service: "Phục vụ", Decor: "Trang trí", "Tech-MC": "Kỹ thuật & MC" };

const timingLabel = (r) => r.minutesBeforeSlot != null
  ? `${r.minutesBeforeSlot} phút trước giờ bắt đầu`
  : `${-r.dayOffset} ngày trước, ${r.atTime}`;

// COORD-RULES rows: grouped by category (which generates how many tasks, in which order), the Admin's own configuration
// instead of a hard-coded list — so a service category added later is not silently skipped (the Discord bug this fixes).
export default function RuleTable({ items, onEdit, onDelete }) {
  return (
    <TableContainer>
      <Table id="ruleTable" size="small" sx={{ "& td, & th": { py: 1.25 } }}>
        <TableHead>
          <TableRow>
            <TableCell>Danh mục</TableCell><TableCell sx={{ width: 70 }}>Thứ tự</TableCell><TableCell>Tên nhiệm vụ</TableCell>
            <TableCell align="center">Theo dịch vụ</TableCell><TableCell>Bộ phận</TableCell><TableCell>Hạn</TableCell>
            <TableCell align="center">Minh chứng</TableCell><TableCell align="right">Thao tác</TableCell>
          </TableRow>
        </TableHead>
        <TableBody>
          {items.map((r) => (
            <TableRow key={r.ruleId} hover data-rule={r.ruleId}>
              <TableCell sx={{ fontWeight: 600 }}>{r.categoryName}</TableCell>
              <TableCell>{r.sortOrder}</TableCell>
              <TableCell><Typography variant="body2" sx={{ fontFamily: r.perItem ? "monospace" : "inherit" }}>{r.taskName}</Typography></TableCell>
              <TableCell align="center">{r.perItem ? <Chip size="small" label="Từng dòng" /> : <Chip size="small" variant="outlined" label="Chung danh mục" />}</TableCell>
              <TableCell>{DEPARTMENT_LABEL[r.department] ?? r.department}</TableCell>
              <TableCell><Typography variant="body2" color="text.secondary">{timingLabel(r)}</Typography></TableCell>
              <TableCell align="center">{r.proofRequired ? <Chip size="small" color="warning" label="Bắt buộc" /> : "—"}</TableCell>
              <TableCell align="right">
                <Button size="small" onClick={() => onEdit(r)}>Sửa</Button>
                <Button size="small" color="error" onClick={() => onDelete(r)}>Xóa</Button>
              </TableCell>
            </TableRow>
          ))}
          {items.length === 0 && (
            <TableRow><TableCell colSpan={8}><Typography color="text.secondary" sx={{ py: 2, textAlign: "center" }}>Chưa có quy tắc nào.</Typography></TableCell></TableRow>
          )}
        </TableBody>
      </Table>
    </TableContainer>
  );
}
