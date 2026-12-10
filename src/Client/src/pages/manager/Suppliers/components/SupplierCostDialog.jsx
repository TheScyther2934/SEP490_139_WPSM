import { useEffect, useState } from "react";
import { Alert, Button, Dialog, DialogActions, DialogContent, DialogTitle, MenuItem, Stack, TextField } from "@mui/material";

const EMPTY = { supplierId: "", specItemId: "", description: "", amount: "" };

function validate(form) {
  const errors = {};
  if (!form.supplierId) errors.supplierId = "Chọn nhà cung cấp.";
  if (!form.specItemId) errors.specItemId = "Chọn dòng dịch vụ.";
  if (!form.description.trim()) errors.description = "Trường Nội dung là bắt buộc.";
  const amount = Number(form.amount);
  if (!Number.isFinite(amount) || amount <= 0) errors.amount = "Số tiền phải lớn hơn 0.";
  return errors;
}

// SUPPLIER-PAYMENT: Manager ghi nhận một khoản cần trả nhà cung cấp (Due) cho một dòng dịch vụ đã khóa của sự kiện.
export default function SupplierCostDialog({ open, suppliers, lines, busy, onClose, onSave }) {
  const [form, setForm] = useState(EMPTY);
  const [errors, setErrors] = useState({});
  const [serverError, setServerError] = useState("");
  useEffect(() => { if (open) { setForm(EMPTY); setErrors({}); setServerError(""); } }, [open]);

  const set = (key) => (e) => setForm((v) => ({ ...v, [key]: e.target.value }));
  const save = async () => {
    const next = validate(form);
    setErrors(next);
    if (Object.keys(next).length) return;
    const message = await onSave({ supplierId: Number(form.supplierId), specItemId: Number(form.specItemId), description: form.description.trim(), amount: Number(form.amount) });
    setServerError(message ?? "");
  };

  return (
    <Dialog open={open} onClose={busy ? undefined : onClose} fullWidth maxWidth="sm">
      <DialogTitle>Ghi chi phí nhà cung cấp</DialogTitle>
      <DialogContent>
        {serverError && <Alert severity="error" sx={{ mb: 2 }}>{serverError}</Alert>}
        <Stack spacing={2.5} sx={{ mt: 1 }}>
          <TextField select label="Nhà cung cấp" required value={form.supplierId} onChange={set("supplierId")}
            error={!!errors.supplierId} helperText={errors.supplierId ?? "Chỉ hiện nhà cung cấp đang hoạt động."}>
            {suppliers.length === 0 && <MenuItem value="" disabled>Chưa có nhà cung cấp đang hoạt động</MenuItem>}
            {suppliers.map((s) => <MenuItem key={s.id} value={s.id}>{s.name} · {s.serviceType}</MenuItem>)}
          </TextField>
          <TextField select label="Dòng dịch vụ" required value={form.specItemId} onChange={set("specItemId")} error={!!errors.specItemId} helperText={errors.specItemId ?? " "}>
            {lines.map((l) => <MenuItem key={l.specItemId} value={l.specItemId}>{l.serviceName}</MenuItem>)}
          </TextField>
          <TextField label="Nội dung" required placeholder="Đặt cọc hoa cưới, in thiếp mời…" value={form.description}
            onChange={set("description")} error={!!errors.description} helperText={errors.description ?? " "} />
          <TextField label="Số tiền" required value={form.amount} onChange={set("amount")} error={!!errors.amount} helperText={errors.amount ?? " "}
            slotProps={{ htmlInput: { inputMode: "numeric" } }} />
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={busy}>Hủy</Button>
        <Button variant="contained" onClick={save} disabled={busy}>Lưu</Button>
      </DialogActions>
    </Dialog>
  );
}
