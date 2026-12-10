import { useEffect, useState } from "react";
import { Alert, Box, Button, Dialog, DialogActions, DialogContent, DialogTitle, IconButton, TextField } from "@mui/material";
import CloseIcon from "@mui/icons-material/Close";

const EMPTY = { name: "", phone: "", serviceType: "" };

function validate(form) {
  const errors = {};
  if (!form.name.trim()) errors.name = "Trường Tên nhà cung cấp là bắt buộc.";
  if (!form.serviceType.trim()) errors.serviceType = "Trường Loại dịch vụ là bắt buộc.";
  if (form.phone && !/^[0-9]{8,15}$/.test(form.phone.trim())) errors.phone = "Số điện thoại chỉ gồm 8-15 chữ số.";
  return errors;
}

// SUPPLIER-PAYMENT Admin screen: thêm hoặc sửa một nhà cung cấp (tên, SĐT, loại dịch vụ). Trạng thái đổi riêng.
export default function SupplierDialog({ open, initial, onClose, onSave }) {
  const [form, setForm] = useState(EMPTY);
  const [errors, setErrors] = useState({});
  const [serverError, setServerError] = useState("");
  const [saving, setSaving] = useState(false);
  useEffect(() => {
    if (!open) return;
    setForm(initial ? { name: initial.name, phone: initial.phone ?? "", serviceType: initial.serviceType } : EMPTY);
    setErrors({});
    setServerError("");
  }, [open, initial]);

  const set = (key) => (e) => setForm((v) => ({ ...v, [key]: e.target.value }));
  const save = async () => {
    const next = validate(form);
    setErrors(next);
    if (Object.keys(next).length) return;
    setSaving(true);
    const message = await onSave({ name: form.name.trim(), phone: form.phone.trim() || null, serviceType: form.serviceType.trim() });
    setSaving(false);
    setServerError(message ?? "");
  };

  return (
    <Dialog open={open} onClose={saving ? undefined : onClose} fullWidth maxWidth="sm">
      <DialogTitle sx={{ pr: 6 }}>
        {initial ? `Sửa nhà cung cấp #${initial.id}` : "Thêm nhà cung cấp"}
        <IconButton aria-label="Đóng" onClick={onClose} disabled={saving} sx={{ position: "absolute", right: 8, top: 8 }}><CloseIcon /></IconButton>
      </DialogTitle>
      <DialogContent>
        {serverError && <Alert severity="error" sx={{ mb: 2 }}>{serverError}</Alert>}
        <Box sx={{ display: "grid", gap: 2.5, pt: 1 }}>
          <TextField id="supplierName" label="Tên nhà cung cấp" required placeholder="Hoa tươi Lan Anh, In ấn Thành Công…" value={form.name}
            onChange={set("name")} error={!!errors.name} helperText={errors.name ?? " "} />
          <TextField id="supplierPhone" label="Số điện thoại" value={form.phone} onChange={set("phone")}
            error={!!errors.phone} helperText={errors.phone ?? "Không bắt buộc."} slotProps={{ htmlInput: { inputMode: "numeric" } }} />
          <TextField id="supplierServiceType" label="Loại dịch vụ" required placeholder="Hoa tươi, In ấn, Âm thanh…" value={form.serviceType}
            onChange={set("serviceType")} error={!!errors.serviceType} helperText={errors.serviceType ?? " "} />
        </Box>
      </DialogContent>
      <DialogActions>
        <Button variant="outlined" color="inherit" onClick={onClose} disabled={saving} sx={{ minWidth: 100 }}>Hủy</Button>
        <Button id="supplierSave" variant="contained" onClick={save} disabled={saving} sx={{ minWidth: 100 }}>{saving ? "Đang lưu…" : "Lưu"}</Button>
      </DialogActions>
    </Dialog>
  );
}
