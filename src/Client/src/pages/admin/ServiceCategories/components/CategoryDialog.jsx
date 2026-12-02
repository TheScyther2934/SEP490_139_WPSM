import { useEffect, useState } from "react";
import { Alert, Button, Dialog, DialogActions, DialogContent, DialogTitle, FormControlLabel, Stack, Switch, TextField, Typography } from "@mui/material";

const CODE = /^[A-Za-z][A-Za-z0-9 /&-]{1,29}$/;

// A-22 add / edit. The code is typed once (English, no accents) and never changes; the system category keeps its name and stays on.
export function validateCategory(form, adding) {
  const errors = {};
  if (adding && !CODE.test(form.code.trim())) errors.code = "Mã viết tiếng Anh không dấu, 2–30 ký tự, bắt đầu bằng chữ cái (ví dụ Flowers).";
  if (!form.name.trim()) errors.name = "Trường Tên danh mục là bắt buộc.";
  else if (form.name.trim().length > 50) errors.name = "Tên danh mục tối đa 50 ký tự.";
  const order = Number(form.sortOrder);
  if (!Number.isInteger(order) || order < 0 || order > 999) errors.sortOrder = "Thứ tự từ 0 đến 999.";
  return errors;
}

export default function CategoryDialog({ open, initial, nextOrder, onClose, onSave }) {
  const [form, setForm] = useState({ code: "", name: "", sortOrder: "", active: true });
  const [errors, setErrors] = useState({});
  const [serverError, setServerError] = useState("");
  const [saving, setSaving] = useState(false);
  useEffect(() => {
    if (!open) return;
    setForm(initial ? { code: initial.code, name: initial.name, sortOrder: String(initial.sortOrder), active: initial.active } : { code: "", name: "", sortOrder: String(nextOrder), active: true });
    setErrors({});
    setServerError("");
  }, [open, initial, nextOrder]);

  const set = (key) => (e) => setForm((f) => ({ ...f, [key]: key === "active" ? e.target.checked : e.target.value }));
  const save = async () => {
    const next = validateCategory(form, !initial);
    setErrors(next);
    if (Object.keys(next).length) return;
    setSaving(true);
    const message = await onSave({ code: form.code.trim(), name: form.name.trim(), sortOrder: Number(form.sortOrder), active: form.active });
    setSaving(false);
    setServerError(message ?? "");
  };
  const system = !!initial?.isSystem;

  return (
    <Dialog open={open} onClose={saving ? undefined : onClose} fullWidth maxWidth="xs">
      <DialogTitle>{initial ? `Sửa danh mục ${initial.name}` : "Thêm danh mục"}</DialogTitle>
      <DialogContent>
        {serverError && <Alert severity="error" sx={{ mb: 2 }}>{serverError}</Alert>}
        {system && <Alert severity="info" sx={{ mb: 2 }}>Danh mục Sảnh là danh mục hệ thống: tiền thuê sảnh dựa vào nó, chỉ đổi được thứ tự.</Alert>}
        <Stack spacing={2} sx={{ pt: 1 }}>
          <TextField id="categoryCode" label="Mã lưu trữ (tiếng Anh, không dấu)" value={form.code} onChange={set("code")} disabled={!!initial}
            error={!!errors.code} helperText={errors.code ?? (initial ? "Mã không đổi được: các dịch vụ lưu theo mã này." : "Ví dụ Flowers, Photo/Video.")} />
          <TextField id="categoryName" label="Tên danh mục" value={form.name} onChange={set("name")} disabled={system} error={!!errors.name} helperText={errors.name ?? " "} />
          <TextField id="categoryOrder" label="Thứ tự hiển thị" type="number" value={form.sortOrder} onChange={set("sortOrder")} error={!!errors.sortOrder} helperText={errors.sortOrder ?? " "} />
          {initial && (
            <>
              <FormControlLabel control={<Switch id="categoryActive" checked={form.active} onChange={set("active")} disabled={system} />} label={form.active ? "Đang dùng" : "Ngừng dùng"} />
              {initial.activeServices > 0 && (
                <Typography variant="body2" color="text.secondary">Còn {initial.activeServices} dịch vụ đang dùng: phải chuyển hoặc ngừng chúng trước khi ngừng danh mục.</Typography>
              )}
            </>
          )}
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={saving}>Hủy</Button>
        <Button id="categorySave" variant="contained" onClick={save} disabled={saving}>{saving ? "Đang lưu…" : "Lưu"}</Button>
      </DialogActions>
    </Dialog>
  );
}
