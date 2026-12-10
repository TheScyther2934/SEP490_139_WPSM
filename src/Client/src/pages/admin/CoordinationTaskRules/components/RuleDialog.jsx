import { useEffect, useState } from "react";
import {
  Alert, Button, Dialog, DialogActions, DialogContent, DialogTitle, FormControlLabel, MenuItem, Radio, RadioGroup,
  Stack, Switch, TextField, Typography,
} from "@mui/material";

const DEPARTMENTS = [
  { value: "Kitchen", label: "Bếp" },
  { value: "Service", label: "Phục vụ" },
  { value: "Decor", label: "Trang trí" },
  { value: "Tech-MC", label: "Kỹ thuật & MC" },
];

// COORD-RULES add/edit: one row of CoordinationPlan's generation rules, now configured by the Admin instead of
// hard-coded. Exactly one timing mode: "day" (số ngày trước ngày cưới, kèm giờ) or "slot" (số phút trước giờ bắt đầu tiệc).
export function validateRule(form) {
  const errors = {};
  if (!form.category) errors.category = "Chọn danh mục dịch vụ.";
  const order = Number(form.sortOrder);
  if (!Number.isInteger(order) || order < 0 || order > 99) errors.sortOrder = "Thứ tự từ 0 đến 99.";
  const name = form.taskName.trim();
  if (name.length < 3 || name.length > 200) errors.taskName = "Tên nhiệm vụ cần từ 3 đến 200 ký tự.";
  else if (form.perItem && !name.includes("{0}")) errors.taskName = 'Nhiệm vụ theo từng dịch vụ phải có "{0}" để chèn tên dịch vụ.';
  else if (!form.perItem && (name.includes("{") || name.includes("}"))) errors.taskName = "Nhiệm vụ chung cho cả danh mục không được chứa { hoặc }.";
  if (!DEPARTMENTS.some((d) => d.value === form.department)) errors.department = "Chọn bộ phận.";
  if (form.timingMode === "day") {
    const dayOffset = Number(form.dayOffset);
    if (!Number.isInteger(dayOffset) || dayOffset < -30 || dayOffset > 0) errors.dayOffset = "Số ngày trước ngày cưới từ 0 đến 30.";
    if (!form.atTime) errors.atTime = "Chọn giờ trong ngày.";
  } else {
    const minutes = Number(form.minutesBeforeSlot);
    if (!Number.isInteger(minutes) || minutes < 0 || minutes > 1440) errors.minutesBeforeSlot = "Số phút trước giờ bắt đầu từ 0 đến 1440.";
  }
  return errors;
}

const toForm = (rule) => rule
  ? {
      category: rule.category, sortOrder: String(rule.sortOrder), taskName: rule.taskName, perItem: rule.perItem, department: rule.department,
      timingMode: rule.minutesBeforeSlot != null ? "slot" : "day",
      dayOffset: rule.dayOffset != null ? String(rule.dayOffset) : "-1", atTime: rule.atTime ?? "17:00",
      minutesBeforeSlot: rule.minutesBeforeSlot != null ? String(rule.minutesBeforeSlot) : "60",
      proofRequired: rule.proofRequired,
    }
  : { category: "", sortOrder: "0", taskName: "", perItem: false, department: "Service", timingMode: "day", dayOffset: "-1", atTime: "17:00", minutesBeforeSlot: "60", proofRequired: false };

export default function RuleDialog({ open, initial, categories, onClose, onSave }) {
  const [form, setForm] = useState(toForm(null));
  const [errors, setErrors] = useState({});
  const [serverError, setServerError] = useState("");
  const [saving, setSaving] = useState(false);
  // Captured once when the dialog opens: editing the live rule list underneath must not change what this dialog shows (L-35).
  useEffect(() => {
    if (!open) return;
    setForm(toForm(initial));
    setErrors({});
    setServerError("");
  }, [open, initial]);

  const set = (key) => (e) => setForm((f) => ({ ...f, [key]: key === "perItem" || key === "proofRequired" ? e.target.checked : e.target.value }));
  const save = async () => {
    const next = validateRule(form);
    setErrors(next);
    if (Object.keys(next).length) return;
    setSaving(true);
    const message = await onSave({
      category: form.category, sortOrder: Number(form.sortOrder), taskName: form.taskName.trim(), perItem: form.perItem, department: form.department,
      dayOffset: form.timingMode === "day" ? Number(form.dayOffset) : null,
      atTime: form.timingMode === "day" ? form.atTime : null,
      minutesBeforeSlot: form.timingMode === "slot" ? Number(form.minutesBeforeSlot) : null,
      proofRequired: form.proofRequired,
    });
    setSaving(false);
    setServerError(message ?? "");
  };

  return (
    <Dialog open={open} onClose={saving ? undefined : onClose} fullWidth maxWidth="sm">
      <DialogTitle>{initial ? "Sửa quy tắc sinh nhiệm vụ" : "Thêm quy tắc sinh nhiệm vụ"}</DialogTitle>
      <DialogContent>
        {serverError && <Alert severity="error" sx={{ mb: 2 }}>{serverError}</Alert>}
        <Stack spacing={2} sx={{ pt: 1 }}>
          <Stack direction="row" spacing={2}>
            <TextField id="ruleCategory" select label="Danh mục dịch vụ" value={form.category} onChange={set("category")}
              error={!!errors.category} helperText={errors.category ?? " "} fullWidth sx={{ flex: 2 }}>
              {categories.map((c) => <MenuItem key={c.code} value={c.code}>{c.name}</MenuItem>)}
            </TextField>
            <TextField id="ruleSortOrder" label="Thứ tự" type="number" value={form.sortOrder} onChange={set("sortOrder")}
              error={!!errors.sortOrder} helperText={errors.sortOrder ?? "Bước nào trước"} sx={{ flex: 1 }} />
          </Stack>
          <TextField id="ruleTaskName" label="Tên nhiệm vụ" value={form.taskName} onChange={set("taskName")} error={!!errors.taskName}
            helperText={errors.taskName ?? (form.perItem ? 'Dùng "{0}" để chèn tên dịch vụ, ví dụ "Dựng và lắp đặt: {0}".' : "Một nhiệm vụ chung cho cả danh mục, không chứa { hoặc }.")} />
          <FormControlLabel control={<Switch id="rulePerItem" checked={form.perItem} onChange={set("perItem")} />}
            label={form.perItem ? "Sinh riêng cho từng dòng dịch vụ" : "Sinh chung một nhiệm vụ cho cả danh mục"} />
          <TextField id="ruleDepartment" select label="Bộ phận thực hiện" value={form.department} onChange={set("department")}
            error={!!errors.department} helperText={errors.department ?? " "}>
            {DEPARTMENTS.map((d) => <MenuItem key={d.value} value={d.value}>{d.label}</MenuItem>)}
          </TextField>
          <Typography variant="subtitle2">Cách tính hạn</Typography>
          <RadioGroup row value={form.timingMode} onChange={set("timingMode")}>
            <FormControlLabel value="day" control={<Radio size="small" />} label="Theo số ngày trước ngày cưới" />
            <FormControlLabel value="slot" control={<Radio size="small" />} label="Theo số phút trước giờ bắt đầu tiệc" />
          </RadioGroup>
          {form.timingMode === "day" ? (
            <Stack direction="row" spacing={2}>
              <TextField id="ruleDayOffset" label="Số ngày trước ngày cưới" type="number" value={form.dayOffset} onChange={set("dayOffset")}
                error={!!errors.dayOffset} helperText={errors.dayOffset ?? "0 = đúng ngày cưới, 1 = trước 1 ngày…"} fullWidth />
              <TextField id="ruleAtTime" label="Giờ trong ngày" type="time" value={form.atTime} onChange={set("atTime")}
                error={!!errors.atTime} helperText={errors.atTime ?? " "} slotProps={{ inputLabel: { shrink: true } }} fullWidth />
            </Stack>
          ) : (
            <TextField id="ruleMinutesBeforeSlot" label="Số phút trước giờ bắt đầu tiệc" type="number" value={form.minutesBeforeSlot}
              onChange={set("minutesBeforeSlot")} error={!!errors.minutesBeforeSlot} helperText={errors.minutesBeforeSlot ?? " "} />
          )}
          <FormControlLabel control={<Switch id="ruleProofRequired" checked={form.proofRequired} onChange={set("proofRequired")} />}
            label={form.proofRequired ? "Bắt buộc có ảnh minh chứng" : "Không bắt buộc ảnh minh chứng"} />
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={saving}>Hủy</Button>
        <Button id="ruleSave" variant="contained" onClick={save} disabled={saving}>{saving ? "Đang lưu…" : "Lưu"}</Button>
      </DialogActions>
    </Dialog>
  );
}
