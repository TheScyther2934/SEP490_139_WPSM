import { Link as RouterLink } from "react-router-dom";
import { Button, Dialog, DialogActions, DialogContent, DialogTitle, Stack, Table, TableBody, TableCell, TableHead, TableRow, Typography } from "@mui/material";
import AddIcon from "@mui/icons-material/Add";
import StatusChip from "../../../../components/StatusChip";
import { PATHS } from "../../../../routes/paths";
import { dateVi, slotText, timeVi } from "../../../../utils/format";

// Click-through of one resource on one day: what is booked in each slot, by whom, and how much each slot still has; the
// Manager can jump straight into editing or releasing one of their own allocations from here.
export default function UsageDialog({ open, lane, date, onClose, onAllocate, onEdit, onRelease }) {
  if (!lane) return null;
  const usage = lane.usages.find((entry) => entry.date === date);
  const pending = usage?.pendingQuantity ?? 0;

  return (
    <Dialog open={open} onClose={onClose} fullWidth maxWidth="md">
      <DialogTitle>{lane.name} · {dateVi(date)}</DialogTitle>
      <DialogContent>
        <Stack direction="row" spacing={3} sx={{ mb: 1, flexWrap: "wrap", gap: 1 }}>
          <Typography variant="body2" color="text.secondary">Tổng công suất: <strong>{lane.totalQuantity}</strong></Typography>
          <Typography variant="body2" color="text.secondary">Cao nhất trong ngày: <strong>{usage?.peakQuantity ?? 0}</strong></Typography>
          <Typography variant="body2" color="text.secondary">Chờ Admin: <strong>{pending}</strong></Typography>
        </Stack>
        {(usage?.slots ?? []).length > 0 && (
          <Stack direction="row" spacing={2} sx={{ mb: 2, flexWrap: "wrap", gap: 1 }}>
            {(usage.slots ?? []).map((slot) => (
              <Typography key={slot.slotName} variant="body2" color="text.secondary">
                Ca {slotText(slot.slotName)}: <strong>{slot.peakQuantity}/{lane.totalQuantity}</strong>
                {" · còn "}{Math.max(0, lane.totalQuantity - slot.peakQuantity)}
              </Typography>
            ))}
          </Stack>
        )}
        {!usage || usage.allocations.length === 0 ? (
          <Typography color="text.secondary" sx={{ py: 2 }}>Chưa có phân bổ nào cho tài nguyên này trong ngày.</Typography>
        ) : (
          <Table size="small">
            <TableHead>
              <TableRow>
                <TableCell>Sự kiện</TableCell>
                <TableCell>Ca</TableCell>
                <TableCell>Khung giờ</TableCell>
                <TableCell align="center">Số lượng</TableCell>
                <TableCell align="center">Trạng thái</TableCell>
                <TableCell />
              </TableRow>
            </TableHead>
            <TableBody>
              {usage.allocations.map((allocation) => (
                <TableRow key={allocation.allocationId} hover>
                  <TableCell>
                    <Typography variant="body2" fontWeight={600} color="primary">{allocation.projectCode}</Typography>
                    <Typography variant="caption" color="text.secondary">{allocation.coupleName} · {allocation.hall}</Typography>
                  </TableCell>
                  <TableCell>{slotText(allocation.slotName)}</TableCell>
                  <TableCell>{timeVi(allocation.startTime)} – {timeVi(allocation.endTime)}</TableCell>
                  <TableCell align="center">{allocation.quantity}</TableCell>
                  <TableCell align="center">
                    <StatusChip kind="allocation" status={allocation.exceptionStatus === "Pending" ? "PendingException" : allocation.status} />
                    {allocation.exceptionStatus && allocation.exceptionStatus !== "Pending" && (
                      <Typography variant="caption" color="error" component="p">Ngoại lệ: {allocation.exceptionStatus}</Typography>
                    )}
                  </TableCell>
                  <TableCell align="right">
                    {allocation.mine && allocation.exceptionStatus && <Button size="small" component={RouterLink} to={PATHS.manager.conflict(allocation.allocationId)}>Xung đột</Button>}
                    {allocation.mine && !allocation.exceptionStatus && <Button size="small" onClick={() => onEdit(allocation)}>Đổi</Button>}
                    {allocation.mine && <Button size="small" color="error" onClick={() => onRelease(allocation)}>Giải phóng</Button>}
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        )}
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose}>Đóng</Button>
        <Button variant="contained" startIcon={<AddIcon />} onClick={onAllocate}>Phân bổ cho ngày này</Button>
      </DialogActions>
    </Dialog>
  );
}
