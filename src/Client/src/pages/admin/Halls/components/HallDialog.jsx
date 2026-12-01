import { useEffect, useState } from "react";
import {
  Alert, Box, Button, Checkbox, Dialog, DialogActions, DialogContent, DialogTitle, FormControlLabel, FormHelperText, IconButton,
  InputAdornment, TextField, Typography,
} from "@mui/material";
import CloseIcon from "@mui/icons-material/Close";
import { money, moneyInput } from "../../../../utils/format";

// The venue's standard slots (same times as HallPolicy.StandardSlots on the API). Slot times are not edited.
export const STANDARD_SLOTS = [
  { name: "Lunch", label: "Ca Trưa", time: "11:00 – 14:00" },
  { name: "Evening", label: "Ca Tối", time: "17:30 – 21:30" },
];
const EMPTY = { name: "", minCapacity: "", maxCapacity: "", basePrice: "", slots: ["Lunch", "Evening"] };

// Same limits as HallPolicy: name required ≤100, 0 < min ≤ max, price ≥ 0 in whole đồng, at least one slot.
export function validateHall(form) {
  const errors = {};
  const name = form.name.trim();
  if (!name) errors.name = "Trường Tên sảnh là bắt buộc.";
  else if (name.length > 100) errors.name = "Tên sảnh tối đa 100 ký tự.";
  const min = Number(form.minCapacity);
  const max = Number(form.maxCapacity);
  if (!Number.isInteger(min) || min <= 0) errors.minCapacity = "Sức chứa tối thiểu phải là số nguyên lớn hơn 0.";
  if (!Number.isInteger(max) || max <= 0) errors.maxCapacity = "Sức chứa tối đa phải là số nguyên lớn hơn 0.";
  else if (!errors.minCapacity && max < min) errors.maxCapacity = "Sức chứa tối đa phải lớn hơn hoặc bằng tối thiểu.";
  if (String(form.basePrice).trim() === "") errors.basePrice = "Trường Giá sảnh là bắt buộc.";
  if (form.slots.length === 0) errors.slots = "Sảnh phải có ít nhất một ca tiệc.";
  return errors;
}

// Add or edit a hall. A slot already booked by an event cannot be unticked (the API refuses it too).
export default function HallDialog({ open, initial, onClose, onSave }) {
  const [form, setForm] = useState(EMPTY);
  const [errors, setErrors] = useState({});
  const [serverError, setServerError] = useState("");
  const [saving, setSaving] = useState(false);
  useEffect(() => {
    if (!open) return;
    setForm(initial
      ? { name: initial.name, minCapacity: String(initial.minCapacity), maxCapacity: String(initial.maxCapacity),
          basePrice: String(initial.basePrice), slots: initial.slots.map((s) => s.slotName) }
      : EMPTY);
    setErrors({});
    setServerError("");
  }, [open, initial]);

  const set = (key) => (e) => setForm((v) => ({ ...v, [key]: e.target.value }));
  const usedSlot = (name) => initial?.slots.some((s) => s.slotName === name && s.used);
  const toggleSlot = (name) => setForm((v) => ({
    ...v, slots: v.slots.includes(name) ? v.slots.filter((s) => s !== name) : STANDARD_SLOTS.map((s) => s.name).filter((s) => s === name || v.slots.includes(s)),
  }));
  const priceChanged = initial && moneyInput(form.basePrice) !== Number(initial.basePrice);

  const save = async () => {
    const next = validateHall(form);
    setErrors(next);
    if (Object.keys(next).length) return;
    setSaving(true);
    const message = await onSave({
      name: form.name.trim(), minCapacity: Number(form.minCapacity), maxCapacity: Number(form.maxCapacity),
      basePrice: moneyInput(form.basePrice), slots: form.slots,
    });
    setSaving(false);
    setServerError(message ?? "");
  };

  return (
    <Dialog open={open} onClose={saving ? undefined : onClose} fullWidth maxWidth="sm">
      <DialogTitle sx={{ pr: 6 }}>
        {initial ? `Sửa ${initial.name}` : "Thêm sảnh"}
        <IconButton aria-label="Đóng" onClick={onClose} disabled={saving} sx={{ position: "absolute", right: 8, top: 8 }}><CloseIcon /></IconButton>
      </DialogTitle>
      <DialogContent>
        {serverError && <Alert severity="error" sx={{ mb: 2 }}>{serverError}</Alert>}
        <Box sx={{ display: "grid", gap: 2.5, gridTemplateColumns: { xs: "1fr", sm: "1fr 1fr" }, pt: 1 }}>
          <TextField id="hallName" label="Tên sảnh" required value={form.name} onChange={set("name")} error={!!errors.name}
            helperText={errors.name ?? `${form.name.trim().length}/100`} sx={{ gridColumn: "1 / -1" }} />
          <TextField id="hallMinCapacity" label="Sức chứa tối thiểu" required type="number" value={form.minCapacity} onChange={set("minCapacity")}
            error={!!errors.minCapacity} helperText={errors.minCapacity ?? " "}
            slotProps={{ input: { endAdornment: <InputAdornment position="end">khách</InputAdornment> }, htmlInput: { min: 1 } }} />
          <TextField id="hallMaxCapacity" label="Sức chứa tối đa" required type="number" value={form.maxCapacity} onChange={set("maxCapacity")}
            error={!!errors.maxCapacity} helperText={errors.maxCapacity ?? " "}
            slotProps={{ input: { endAdornment: <InputAdornment position="end">khách</InputAdornment> }, htmlInput: { min: 1 } }} />
          <TextField id="hallBasePrice" label="Giá sảnh (VND)" required value={form.basePrice}
            onChange={(e) => setForm((v) => ({ ...v, basePrice: e.target.value.replace(/[^0-9]/g, "") }))} error={!!errors.basePrice}
            helperText={errors.basePrice ?? (form.basePrice ? money(moneyInput(form.basePrice)) : "Tự thành dòng Thuê sảnh khi ký hợp đồng")}
            slotProps={{ htmlInput: { inputMode: "numeric" } }} sx={{ gridColumn: "1 / -1" }} />
        </Box>
        <Typography variant="subtitle2" sx={{ mt: 1 }}>Ca tiệc</Typography>
        <Box sx={{ display: "flex", flexWrap: "wrap", gap: 3 }}>
          {STANDARD_SLOTS.map((s) => {
            const locked = usedSlot(s.name) && form.slots.includes(s.name);
            return (
              <Box key={s.name}>
                <FormControlLabel
                  control={<Checkbox id={`hallSlot${s.name}`} checked={form.slots.includes(s.name)} disabled={locked} onChange={() => toggleSlot(s.name)} />}
                  label={`${s.label} (${s.time})`} />
                {locked && <FormHelperText sx={{ mt: -1, ml: 4 }}>Đã có sự kiện đặt ca này, không bỏ được.</FormHelperText>}
              </Box>
            );
          })}
        </Box>
        {errors.slots && <FormHelperText error>{errors.slots}</FormHelperText>}
        <Typography variant="body2" color="text.secondary" sx={{ mt: 2 }}>
          Giờ ca theo giờ chuẩn của nhà hàng, không đổi tại đây.
          {priceChanged && " Giá mới chỉ áp dụng cho hợp đồng ký sau; hợp đồng đã ký giữ giá sảnh lúc ký."}
        </Typography>
      </DialogContent>
      <DialogActions>
        <Button variant="outlined" color="inherit" onClick={onClose} disabled={saving} sx={{ minWidth: 100 }}>Hủy</Button>
        <Button id="saveHall" variant="contained" onClick={save} disabled={saving} sx={{ minWidth: 100 }}>{saving ? "Đang lưu…" : "Lưu"}</Button>
      </DialogActions>
    </Dialog>
  );
}
