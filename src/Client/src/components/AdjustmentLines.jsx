import { Chip, Table, TableBody, TableCell, TableHead, TableRow, Typography } from "@mui/material";
import { money } from "../utils/format";

// What a pending proposal changes (ServiceAdjustmentLineView.change): new, removed or changed lines stand out; unchanged ones are dimmed.
const CHANGE = {
  Added: { label: "Thêm", color: "success" },
  Removed: { label: "Bỏ", color: "error" },
  Changed: { label: "Sửa", color: "warning" },
};

export const ADJUSTMENT_STATUS = {
  Pending: { text: "Chờ khách xác nhận", color: "warning" },
  Confirmed: { text: "Khách đã xác nhận", color: "success" },
  Rejected: { text: "Khách từ chối", color: "error" },
  Withdrawn: { text: "Đã rút lại", color: "default" },
  Expired: { text: "Hết hiệu lực", color: "default" },
};

export const adjustmentStatus = (status) => ADJUSTMENT_STATUS[status] ?? { text: status, color: "default" };

export default function AdjustmentLines({ adjustment }) {
  return (
    <Table size="small" data-field="adjustmentLines">
      <TableHead>
        <TableRow><TableCell>Dịch vụ</TableCell><TableCell align="right">Số lượng</TableCell><TableCell align="right">Đơn giá</TableCell><TableCell align="right">Thành tiền</TableCell></TableRow>
      </TableHead>
      <TableBody>
        {adjustment.lines.map((l) => {
          const change = CHANGE[l.change];
          const was = l.change === "Changed" && (l.currentQuantity !== l.quantity || Number(l.currentUnitPrice) !== Number(l.unitPrice));
          return (
            <TableRow key={`${l.catalogItemId}-${l.change}`} sx={{ opacity: l.change === "Same" && adjustment.status === "Pending" ? 0.6 : 1 }} data-change={l.change}>
              <TableCell>
                {change && <Chip size="small" label={change.label} color={change.color} sx={{ mr: 1 }} />}
                <Typography component="span" sx={{ fontWeight: 600, textDecoration: l.change === "Removed" ? "line-through" : "none" }}>{l.name}</Typography>
                {l.description && l.description !== l.name && <Typography variant="caption" color="text.secondary" component="div">{l.description}</Typography>}
              </TableCell>
              <TableCell align="right">
                {l.change === "Removed" ? <s>{l.currentQuantity}</s> : l.quantity}
                {was && l.currentQuantity !== l.quantity && <Typography variant="caption" color="text.secondary" component="div">trước: {l.currentQuantity}</Typography>}
              </TableCell>
              <TableCell align="right">
                {money(l.unitPrice)}
                {was && Number(l.currentUnitPrice) !== Number(l.unitPrice) && <Typography variant="caption" color="text.secondary" component="div">trước: {money(l.currentUnitPrice)}</Typography>}
              </TableCell>
              <TableCell align="right">{l.change === "Removed" ? "—" : money(l.lineTotal)}</TableCell>
            </TableRow>
          );
        })}
        <TableRow>
          <TableCell colSpan={3} align="right"><b>Tổng giá trị</b></TableCell>
          <TableCell align="right" data-field="adjustmentTotal"><b>{money(adjustment.totalBefore)} → {money(adjustment.totalAfter)}</b></TableCell>
        </TableRow>
      </TableBody>
    </Table>
  );
}
