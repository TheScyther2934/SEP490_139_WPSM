import { useEffect, useState } from "react";
import { Alert, Box, Button, Dialog, DialogActions, DialogContent, DialogTitle, IconButton, TextField } from "@mui/material";
import CloseIcon from "@mui/icons-material/Close";

const EMPTY = { name: "", type: "", totalQuantity: "" };

function validate(form) {
  const errors = {};
  if (!form.name.trim()) errors.name = "Trường Tên tài nguyên là bắt buộc.";
  if (!form.type.trim()) errors.type = "Trường Loại tài nguyên là bắt buộc.";
  const quantity = Number(form.totalQuantity);
  if (!Number.isInteger(quantity) || quantity <= 0) errors.totalQuantity = "Tổng số lượng phải là số nguyên dương.";
  return errors;
}

// RESOURCE-STATUS Admin screen: add or edit a type of shared equipment (name, type, total quantity). Status is changed separately.
export default function ResourceDialog({ open, initial, onClose, onSave }) {
  const [form, setForm] = useState(EMPTY);
  const [errors, setErrors] = useState({});
  const [serverError, setServerError] = useState("");
  const [saving, setSaving] = useState(false);
  useEffect(() => {
    if (!open) return;
    setForm(initial ? { name: initial.name, type: initial.type, totalQuantity: String(initial.totalQuantity) } : EMPTY);
    setErrors({});
    setServerError("");
  }, [open, initial]);

  const set = (key) => (e) => setForm((v) => ({ ...v, [key]: e.target.value }));
  const save = async () => {
    const next = validate(form);
    setErrors(next);
    if (Object.keys(next).length) return;
    setSaving(true);
    const message = await onSave({ name: form.name.trim(), type: form.type.trim(), totalQuantity: Number(form.totalQuantity) });
    setSaving(false);
    setServerError(message ?? "");
  };

  return (
    <Dialog open={open} onClose={saving ? undefined : onClose} fullWidth maxWidth="sm">
      <DialogTitle sx={{ pr: 6 }}>
        {initial ? `Sửa tài nguyên #${initial.resourceId}` : "Thêm tài nguyên"}
        <IconButton aria-label="Đóng" onClick={onClose} disabled={saving} sx={{ position: "absolute", right: 8, top: 8 }}><CloseIcon /></IconButton>
      </DialogTitle>
      <DialogContent>
        {serverError && <Alert severity="error" sx={{ mb: 2 }}>{serverError}</Alert>}
        <Box sx={{ display: "grid", gap: 2.5, pt: 1 }}>
          <TextField id="resourceName" label="Tên tài nguyên" required placeholder="Máy chiếu, Ghế tiệc, Loa di động…" value={form.name}
            onChange={set("name")} error={!!errors.name} helperText={errors.name ?? " "} />
          <TextField id="resourceType" label="Loại tài nguyên" required placeholder="Thiết bị âm thanh, Nội thất…" value={form.type}
            onChange={set("type")} error={!!errors.type} helperText={errors.type ?? " "} />
          <TextField id="resourceQuantity" label="Tổng số lượng" required value={form.totalQuantity} onChange={set("totalQuantity")}
            error={!!errors.totalQuantity} helperText={errors.totalQuantity ?? "Dùng chung cho mọi sảnh và mọi sự kiện."} slotProps={{ htmlInput: { inputMode: "numeric" } }} />
        </Box>
      </DialogContent>
      <DialogActions>
        <Button variant="outlined" color="inherit" onClick={onClose} disabled={saving} sx={{ minWidth: 100 }}>Hủy</Button>
        <Button id="resourceSave" variant="contained" onClick={save} disabled={saving} sx={{ minWidth: 100 }}>{saving ? "Đang lưu…" : "Lưu"}</Button>
      </DialogActions>
    </Dialog>
  );
}
