import { useEffect, useState } from "react";
import { Button, Dialog, DialogActions, DialogContent, DialogContentText, DialogTitle, MenuItem, Stack, TextField } from "@mui/material";
import { projectService } from "../services/projectService";

// Choose a Manager and write why: the Manager in charge hands the event over, or the Accountant gives it to someone else before anyone accepted.
export default function HandoverDialog({ open, busy, projectCode, excludeId, title, description, reasonLabel, reasonRequired, confirmText, onClose, onConfirm }) {
  const [managers, setManagers] = useState([]);
  const [managerId, setManagerId] = useState("");
  const [reason, setReason] = useState("");
  useEffect(() => {
    if (!open) return;
    setManagerId("");
    setReason("");
    projectService.getAssignableManagers(projectCode).then(setManagers).catch(() => setManagers([]));
  }, [open, projectCode]);
  const options = managers.filter((m) => Number(m.id) !== Number(excludeId));
  const valid = managerId && (!reasonRequired || reason.trim().length >= 5);

  return (
    <Dialog open={open} onClose={busy ? undefined : onClose} fullWidth maxWidth="sm">
      <DialogTitle>{title}</DialogTitle>
      <DialogContent>
        <DialogContentText sx={{ mb: 2 }}>{description}</DialogContentText>
        <Stack spacing={2}>
          <TextField id="handoverManager" select label="Quản lý" value={managerId} onChange={(e) => setManagerId(e.target.value)} required>
            {options.map((m) => <MenuItem key={m.id} value={m.id}>{m.name}{m.email ? ` · ${m.email}` : ""}</MenuItem>)}
          </TextField>
          <TextField id="handoverReason" label={reasonLabel} value={reason} onChange={(e) => setReason(e.target.value)} required={reasonRequired} multiline minRows={2}
            helperText={reasonRequired ? "Ít nhất 5 ký tự." : " "} slotProps={{ htmlInput: { maxLength: 500 } }} />
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={busy}>Hủy</Button>
        <Button id="handoverConfirm" variant="contained" disabled={busy || !valid} onClick={() => onConfirm(Number(managerId), reason.trim())}>{confirmText}</Button>
      </DialogActions>
    </Dialog>
  );
}
