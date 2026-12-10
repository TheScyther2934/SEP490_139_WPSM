import { useEffect, useState } from "react";
import {
  Alert, Box, Button, Checkbox, Dialog, DialogActions, DialogContent, DialogTitle, FormControl, FormControlLabel, FormLabel, IconButton, InputAdornment,
  MenuItem, Radio, RadioGroup, TextField, Typography,
} from "@mui/material";
import CloseIcon from "@mui/icons-material/Close";
import { useServiceCategories } from "../../../../hooks/useServiceCategories";
import { supplierCatalogService } from "../../../../services/supplierService";
import { money, moneyInput } from "../../../../utils/format";

const EMPTY = { name: "", category: "", unit: "", basePrice: "", active: true, requiresSupplier: false, supplierId: "" };

// A-03 (add or edit). SRS 10.2: name ≤100 and unique per category (checked by the API), unit ≤20, price > 0.
export function validateCatalogItem(item) {
  const errors = {};
  if (!item.name.trim()) errors.name = "Trường Tên dịch vụ là bắt buộc.";
  else if (item.name.trim().length > 100) errors.name = "Tên dịch vụ tối đa 100 ký tự.";
  if (!item.category) errors.category = "Trường Danh mục là bắt buộc.";
  if (!item.unit.trim()) errors.unit = "Trường Đơn vị tính là bắt buộc.";
  else if (item.unit.trim().length > 20) errors.unit = "Đơn vị tính tối đa 20 ký tự.";
  if (moneyInput(item.basePrice) <= 0) errors.basePrice = "Giá mặc định phải lớn hơn 0.";
  return errors;
}

// The default price always stays inside the price frame: below the floor it becomes the new floor, above the ceiling the new ceiling
// (the API does the same, from today and in later frames). Null when the frame stays as it is.
export function frameChange(frame, price) {
  if (!frame || frame.minPrice == null || frame.maxPrice == null || price <= 0) return null;
  const next = { minPrice: Math.min(frame.minPrice, price), maxPrice: Math.max(frame.maxPrice, price) };
  return next.minPrice === frame.minPrice && next.maxPrice === frame.maxPrice ? null : next;
}

// The first frame of a new service: 20% below and above the default price (ConfigurationPolicy.InitialFrame).
export const initialFrame = (price) => ({ minPrice: Math.round(price * 0.8), maxPrice: Math.round(price * 1.2) });

export default function CatalogItemDialog({ open, initial, onClose, onSave }) {
  const active = useServiceCategories();
  // A service kept in a category that was turned off still shows its category.
  const CATEGORIES = initial?.category && !active.includes(initial.category) ? [...active, initial.category] : active;
  const [item, setItem] = useState(EMPTY);
  const [errors, setErrors] = useState({});
  const [serverError, setServerError] = useState("");
  const [saving, setSaving] = useState(false);
  const [confirming, setConfirming] = useState(false);
  const [suppliers, setSuppliers] = useState([]);
  useEffect(() => {
    if (!open) return;
    supplierCatalogService.list().then(setSuppliers).catch(() => setSuppliers([]));
  }, [open]);
  // A service linked to a supplier since turned off still shows that supplier.
  const SUPPLIERS = initial?.supplierId && !suppliers.some((s) => s.id === initial.supplierId && s.status === "Active")
    ? suppliers.filter((s) => s.status === "Active" || s.id === initial.supplierId)
    : suppliers.filter((s) => s.status === "Active");
  useEffect(() => {
    if (!open) return;
    setItem(initial
      ? { name: initial.name, category: initial.category, unit: initial.unit, basePrice: String(initial.basePrice), active: initial.active,
          requiresSupplier: !!initial.requiresSupplier, supplierId: initial.supplierId ?? "" }
      : EMPTY);
    setErrors({});
    setServerError("");
    setConfirming(false);
  }, [open, initial]);

  const set = (key) => (e) => {
    setConfirming(false);
    setItem((v) => ({ ...v, [key]: key === "active" ? e.target.value === "active" : e.target.value }));
  };
  const save = async () => {
    const next = validateCatalogItem(item);
    setErrors(next);
    if (Object.keys(next).length) return;
    if (widened && !confirming) {
      setConfirming(true);   // the frame will change: the Admin confirms first
      return;
    }
    setSaving(true);
    const message = await onSave({ name: item.name.trim(), category: item.category, unit: item.unit.trim(), basePrice: moneyInput(item.basePrice), active: item.active,
      requiresSupplier: item.requiresSupplier, supplierId: item.supplierId || null });
    setSaving(false);
    setServerError(message ?? "");
  };
  const price = moneyInput(item.basePrice);
  const frame = initial && initial.minPrice != null ? { minPrice: initial.minPrice, maxPrice: initial.maxPrice } : null;
  const widened = frameChange(frame, price);
  const priceHelp = errors.basePrice ?? (initial
    ? (frame ? `Khung giá: ${money(frame.minPrice)} – ${money(frame.maxPrice)}` : "Chưa có khung giá: sẽ tạo khung ±20% từ hôm nay.")
    : (price > 0 ? `Khung giá tự tạo (±20%): ${money(initialFrame(price).minPrice)} – ${money(initialFrame(price).maxPrice)}` : " "));

  return (
    <Dialog open={open} onClose={saving ? undefined : onClose} fullWidth maxWidth="sm">
      <DialogTitle sx={{ pr: 6 }}>
        {initial ? `Sửa dịch vụ #${initial.id}` : "Thêm dịch vụ"}
        <IconButton aria-label="Đóng" onClick={onClose} disabled={saving} sx={{ position: "absolute", right: 8, top: 8 }}><CloseIcon /></IconButton>
      </DialogTitle>
      <DialogContent>
        {serverError && <Alert severity="error" sx={{ mb: 2 }}>{serverError}</Alert>}
        {confirming && widened && (
          <Alert id="frameChangeConfirm" severity="warning" sx={{ mb: 2 }}>
            Giá mặc định {money(price)} {price > frame.maxPrice ? "cao hơn giá trần" : "thấp hơn giá sàn"}. Khung giá từ hôm nay sẽ đổi từ{" "}
            <b>{money(frame.minPrice)} – {money(frame.maxPrice)}</b> thành <b>{money(widened.minPrice)} – {money(widened.maxPrice)}</b>.
            Hợp đồng đã ký không bị ảnh hưởng. Bấm "Đồng ý lưu" để tiếp tục.
          </Alert>
        )}
        <Box sx={{ display: "grid", gap: 2.5, gridTemplateColumns: { xs: "1fr", sm: "1fr 1fr" }, pt: 1 }}>
          <TextField id="catalogName" label="Tên dịch vụ" required value={item.name} onChange={set("name")} error={!!errors.name}
            helperText={errors.name ?? `${item.name.trim().length}/100`} sx={{ gridColumn: "1 / -1" }} />
          <TextField id="catalogCategory" select label="Danh mục" required value={item.category} onChange={set("category")} error={!!errors.category} helperText={errors.category ?? " "}>
            {CATEGORIES.map((c) => <MenuItem key={c} value={c}>{c}</MenuItem>)}
          </TextField>
          <TextField id="catalogUnit" label="Đơn vị tính (tối đa 20 ký tự)" required placeholder="bàn, bộ, giờ…" value={item.unit} onChange={set("unit")}
            error={!!errors.unit} helperText={errors.unit ?? " "} />
          <TextField id="catalogPrice" label="Giá mặc định" required value={price ? price.toLocaleString("vi-VN") : item.basePrice} onChange={set("basePrice")}
            error={!!errors.basePrice} helperText={priceHelp}
            slotProps={{ input: { endAdornment: <InputAdornment position="end">VND</InputAdornment> }, htmlInput: { inputMode: "numeric" } }} />
          <FormControl>
            <FormLabel id="catalogStatusLabel" sx={{ fontSize: 13 }}>Trạng thái</FormLabel>
            <RadioGroup row aria-labelledby="catalogStatusLabel" value={item.active ? "active" : "inactive"} onChange={set("active")}>
              <FormControlLabel value="active" control={<Radio size="small" />} label="Đang dùng" />
              <FormControlLabel value="inactive" control={<Radio size="small" />} label="Ngừng dùng" />
            </RadioGroup>
          </FormControl>
          <FormControlLabel sx={{ gridColumn: "1 / -1" }}
            control={<Checkbox id="catalogRequiresSupplier" checked={item.requiresSupplier} onChange={(e) => setItem((v) => ({ ...v, requiresSupplier: e.target.checked }))} />}
            label="Cần nhà cung cấp bên ngoài (Manager phải tải minh chứng nhà cung cấp cho dịch vụ này)" />
          <TextField id="catalogSupplier" select label="Nhà cung cấp" value={item.supplierId} onChange={set("supplierId")} sx={{ gridColumn: "1 / -1" }}
            helperText="Nhà cung cấp mặc định của dịch vụ này (tùy chọn). Chỉ hiện nhà cung cấp đang hoạt động.">
            <MenuItem value="">Không gắn nhà cung cấp</MenuItem>
            {SUPPLIERS.map((s) => <MenuItem key={s.id} value={s.id}>{s.name} · {s.serviceType}</MenuItem>)}
          </TextField>
        </Box>
        <Typography variant="body2" color="text.secondary" sx={{ mt: 1 }}>
          Tên trùng trong cùng danh mục sẽ bị từ chối. Dịch vụ ngừng dùng vẫn được giữ trong các đặc tả đã lập.
        </Typography>
      </DialogContent>
      <DialogActions>
        <Button variant="outlined" color="inherit" onClick={confirming ? () => setConfirming(false) : onClose} disabled={saving} sx={{ minWidth: 100 }}>
          {confirming ? "Quay lại" : "Hủy"}
        </Button>
        <Button id="catalogSave" variant="contained" onClick={save} disabled={saving} sx={{ minWidth: 100 }}>
          {saving ? "Đang lưu…" : confirming ? "Đồng ý lưu" : "Lưu"}
        </Button>
      </DialogActions>
    </Dialog>
  );
}
