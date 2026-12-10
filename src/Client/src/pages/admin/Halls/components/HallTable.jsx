import { Button, Chip, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow } from "@mui/material";
import { money } from "../../../../utils/format";

const slotText = (s) => `${s.slotName === "Lunch" ? "Trưa" : "Tối"} ${s.startTime.slice(0, 5)}–${s.endTime.slice(0, 5)}`;

// A-20 rows. The on/off button stays last in the row so e2e can click `[data-hall] button:last-child`.
// The Accountant only reads this screen (same pattern as Catalog, ACC-CATALOG-ACCESS): no Thao tác column.
export default function HallTable({ items, busy, onEdit, onToggle, readOnly }) {
  return (
    <TableContainer>
      <Table id="hallTable" size="small" sx={{ "& td, & th": { py: 1.25 } }}>
        <TableHead>
          <TableRow>
            <TableCell>Tên sảnh</TableCell><TableCell>Sức chứa</TableCell><TableCell align="right">Giá sảnh</TableCell><TableCell>Ca tiệc</TableCell>
            <TableCell align="center">Trạng thái</TableCell>
            {!readOnly && <TableCell align="right">Thao tác</TableCell>}
          </TableRow>
        </TableHead>
        <TableBody>
          {items.length === 0 ? (
            <TableRow><TableCell colSpan={readOnly ? 5 : 6} align="center" sx={{ py: 4, color: "text.secondary" }}>Không có sảnh phù hợp.</TableCell></TableRow>
          ) : items.map((h) => (
            <TableRow key={h.id} hover data-hall={h.name}>
              <TableCell sx={{ fontWeight: 600 }}>{h.name}</TableCell>
              <TableCell sx={{ whiteSpace: "nowrap" }}>{h.minCapacity.toLocaleString("vi-VN")}–{h.maxCapacity.toLocaleString("vi-VN")} khách</TableCell>
              <TableCell align="right" sx={{ whiteSpace: "nowrap" }}>{money(h.basePrice)}</TableCell>
              <TableCell>
                <Stack direction="row" spacing={0.5} sx={{ flexWrap: "wrap" }}>
                  {h.slots.map((s) => <Chip key={s.id} size="small" variant="outlined" label={slotText(s)} />)}
                </Stack>
              </TableCell>
              <TableCell align="center">
                <Chip size="small" data-status label={h.active ? "Đang hoạt động" : "Ngừng hoạt động"}
                  sx={h.active ? { bgcolor: "success.light", color: "success.main" } : { bgcolor: "#eceff3", color: "text.secondary" }} />
              </TableCell>
              {!readOnly && (
                <TableCell align="right" sx={{ whiteSpace: "nowrap" }}>
                  <Button size="small" onClick={() => onEdit(h)}>Sửa</Button>
                  <Button size="small" color={h.active ? "error" : "success"} disabled={busy} onClick={() => onToggle(h)}>
                    {h.active ? "Ngừng hoạt động" : "Mở lại"}
                  </Button>
                </TableCell>
              )}
            </TableRow>
          ))}
        </TableBody>
      </Table>
    </TableContainer>
  );
}
