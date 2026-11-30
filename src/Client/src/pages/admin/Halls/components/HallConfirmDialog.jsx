import { Alert, Button, Dialog, DialogActions, DialogContent, DialogContentText, DialogTitle } from "@mui/material";

// Confirms turning a hall off or on. A hall with events still to come cannot be turned off: say so before the API refuses it.
export default function HallConfirmDialog({ hall, busy, onClose, onConfirm }) {
  const off = hall?.active;
  const blocked = off && hall.upcomingEvents > 0;
  return (
    <Dialog open={!!hall} onClose={busy ? undefined : onClose} maxWidth="xs" fullWidth>
      <DialogTitle>{off ? `Ngừng hoạt động ${hall?.name}?` : `Mở lại ${hall?.name}?`}</DialogTitle>
      <DialogContent>
        {blocked ? (
          <Alert severity="warning">
            Sảnh còn {hall.upcomingEvents} sự kiện sắp diễn ra nên chưa ngừng được. Chuyển các sự kiện này sang sảnh khác hoặc đợi chúng diễn ra xong.
          </Alert>
        ) : (
          <DialogContentText>
            {off
              ? "Sảnh sẽ không hiện khi tạo hợp đồng mới. Các sự kiện đã diễn ra vẫn giữ sảnh này trong hồ sơ và báo cáo."
              : "Sảnh sẽ hiện lại khi tạo hợp đồng mới, với giá và các ca hiện có."}
          </DialogContentText>
        )}
      </DialogContent>
      <DialogActions>
        <Button color="inherit" onClick={onClose} disabled={busy}>{blocked ? "Đóng" : "Hủy"}</Button>
        {!blocked && (
          <Button id="confirmHallStatus" variant="contained" color={off ? "error" : "primary"} onClick={onConfirm} disabled={busy}>Xác nhận</Button>
        )}
      </DialogActions>
    </Dialog>
  );
}
