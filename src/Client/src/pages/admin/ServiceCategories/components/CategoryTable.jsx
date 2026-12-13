import { Button, Chip, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, Typography } from "@mui/material";

// A-22 rows: order, name, stored code, number of services (active / all), status.
export default function CategoryTable({ items, readOnly, onEdit }) {
  return (
    <TableContainer>
      <Table id="categoryTable" size="small" sx={{ "& td, & th": { py: 1.25 } }}>
        <TableHead>
          <TableRow>
            <TableCell sx={{ width: 80 }}>Thứ tự</TableCell><TableCell>Tên danh mục</TableCell><TableCell>Mã lưu trữ</TableCell>
            <TableCell align="center">Dịch vụ đang dùng / tổng</TableCell><TableCell align="center">Trạng thái</TableCell>
            {!readOnly && <TableCell align="right">Thao tác</TableCell>}
          </TableRow>
        </TableHead>
        <TableBody>
          {items.map((c) => (
            <TableRow key={c.code} hover data-category={c.code}>
              <TableCell>{c.sortOrder}</TableCell>
              <TableCell sx={{ fontWeight: 600 }}>
                {c.name}
                {c.isSystem && <Chip size="small" variant="outlined" label="Hệ thống" sx={{ ml: 1, height: 20, fontSize: 11 }} />}
              </TableCell>
              <TableCell><Typography variant="body2" color="text.secondary" sx={{ fontFamily: "monospace" }}>{c.code}</Typography></TableCell>
              <TableCell align="center">{c.activeServices} / {c.services}</TableCell>
              <TableCell align="center">
                <Chip size="small" data-status label={c.active ? "Đang dùng" : "Ngừng dùng"}
                  sx={c.active ? { bgcolor: "success.light", color: "success.main" } : { bgcolor: "#eceff3", color: "text.secondary" }} />
              </TableCell>
              {!readOnly && <TableCell align="right"><Button size="small" onClick={() => onEdit(c)}>Sửa</Button></TableCell>}
            </TableRow>
          ))}
        </TableBody>
      </Table>
    </TableContainer>
  );
}
