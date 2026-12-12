import { useEffect, useMemo, useState } from "react";
import {
  Alert,
  Box,
  Button,
  Checkbox,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  FormControlLabel,
  IconButton,
  MenuItem,
  Stack,
  Switch,
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableRow,
  TextField,
  Typography,
} from "@mui/material";
import AddIcon from "@mui/icons-material/Add";
import DeleteIcon from "@mui/icons-material/Delete";
import { comboFormula } from "../../../../utils/combo";
import { money } from "../../../../utils/format";

function validatePackage(form) {
  const errors = {};
  const name = form.name.trim();
  if (!name) errors.name = "Tên combo bắt buộc.";
  else if (name.length > 100) errors.name = "Tên combo tối đa 100 ký tự.";
  if (form.description.trim().length > 300) errors.description = "Mô tả combo tối đa 300 ký tự.";
  const guests = Number(form.suggestedFromGuests);
  if (!Number.isInteger(guests) || guests < 0 || guests > 5000) errors.suggestedFromGuests = "Số khách gợi ý phải từ 0 đến 5000.";
  const order = Number(form.sortOrder);
  if (!Number.isInteger(order) || order < 0 || order > 999) errors.sortOrder = "Thứ tự hiển thị phải từ 0 đến 999.";
  if (form.active && form.items.length === 0) errors.items = "Combo đang dùng phải có ít nhất một dịch vụ.";
  if (form.items.some((i) => !Number.isInteger(Number(i.quantity)) || Number(i.quantity) < 1 || Number(i.quantity) > 1000)) {
    errors.items = "Số lượng mỗi dịch vụ phải từ 1 đến 1000.";
  }
  return errors;
}

// A-21 add / edit / copy dialog. Matches PackagePolicy rules on the server.
export default function PackageDialog({ open, mode, initial, nextOrder, catalog = [], onClose, onSave }) {
  const [form, setForm] = useState({ name: "", description: "", suggestedFromGuests: "0", sortOrder: "1", active: true, items: [] });
  const [pickId, setPickId] = useState("");
  const [pickQty, setPickQty] = useState("1");
  const [pickPerTable, setPickPerTable] = useState(false);
  const [errors, setErrors] = useState({});
  const [serverError, setServerError] = useState("");
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    if (!open) return;
    if (mode === "edit" && initial) {
      setForm({
        name: initial.name,
        description: initial.description ?? "",
        suggestedFromGuests: String(initial.suggestedFromGuests),
        sortOrder: String(initial.sortOrder),
        active: initial.active,
        items: initial.items.map((i) => ({
          catalogItemId: i.catalogItemId,
          name: i.name,
          category: i.category,
          unit: i.unit,
          unitPrice: i.unitPrice,
          quantity: i.quantity,
          perTable: i.perTable,
          catalogActive: i.catalogActive !== false,
        })),
      });
    } else if (mode === "copy" && initial) {
      setForm({
        name: `${initial.name} (bản sao)`,
        description: initial.description ?? "",
        suggestedFromGuests: String(initial.suggestedFromGuests),
        sortOrder: String(nextOrder),
        active: false,
        items: initial.items
          .filter((i) => i.catalogActive !== false)
          .map((i) => ({
            catalogItemId: i.catalogItemId,
            name: i.name,
            category: i.category,
            unit: i.unit,
            unitPrice: i.unitPrice,
            quantity: i.quantity,
            perTable: i.perTable,
            catalogActive: true,
          })),
      });
    } else {
      setForm({ name: "", description: "", suggestedFromGuests: "0", sortOrder: String(nextOrder), active: true, items: [] });
    }
    setPickId("");
    setPickQty("1");
    setPickPerTable(false);
    setErrors({});
    setServerError("");
  }, [open, mode, initial, nextOrder]);

  const availableServices = useMemo(() => {
    const selected = new Set(form.items.map((i) => Number(i.catalogItemId)));
    return catalog.filter((c) => c.active && c.category !== "Sảnh" && !selected.has(Number(c.id)));
  }, [catalog, form.items]);

  const addService = () => {
    const svc = availableServices.find((c) => String(c.id) === String(pickId));
    if (!svc) return;
    const qty = Math.max(1, Math.min(1000, Number.parseInt(pickQty, 10) || 1));
    setForm((f) => ({
      ...f,
      items: [
        ...f.items,
        {
          catalogItemId: Number(svc.id),
          name: svc.name,
          category: svc.category,
          unit: svc.unit,
          unitPrice: svc.basePrice,
          quantity: qty,
          perTable: pickPerTable,
          catalogActive: true,
        },
      ],
    }));
    setPickId("");
    setPickQty("1");
    setPickPerTable(false);
    setErrors((e) => ({ ...e, items: undefined }));
  };

  const updateItem = (catalogItemId, patch) => {
    setForm((f) => ({
      ...f,
      items: f.items.map((i) => (i.catalogItemId === catalogItemId ? { ...i, ...patch } : i)),
    }));
  };

  const removeItem = (catalogItemId) => {
    setForm((f) => ({ ...f, items: f.items.filter((i) => i.catalogItemId !== catalogItemId) }));
  };

  const save = async () => {
    const next = validatePackage(form);
    setErrors(next);
    if (Object.keys(next).length) return;
    setSaving(true);
    const msg = await onSave({
      name: form.name.trim(),
      description: form.description.trim() || null,
      suggestedFromGuests: Number(form.suggestedFromGuests),
      sortOrder: Number(form.sortOrder),
      active: form.active,
      items: form.items.map((i) => ({
        catalogItemId: Number(i.catalogItemId),
        quantity: Number(i.quantity),
        perTable: !!i.perTable,
      })),
    });
    setSaving(false);
    setServerError(msg ?? "");
  };

  const { perTable, fixed } = comboFormula(form.items);
  const title = mode === "edit" ? `Sửa combo ${initial?.name ?? ""}` : mode === "copy" ? "Sao chép combo" : "Thêm combo";

  return (
    <Dialog open={open} onClose={saving ? undefined : onClose} fullWidth maxWidth="md">
      <DialogTitle>{title}</DialogTitle>
      <DialogContent>
        {serverError && <Alert severity="error" sx={{ mb: 2 }}>{serverError}</Alert>}
        <Box sx={{ display: "grid", gap: 2, gridTemplateColumns: { xs: "1fr", sm: "2fr 1fr 1fr" }, pt: 1 }}>
          <TextField
            id="packageName"
            label="Tên combo"
            required
            value={form.name}
            onChange={(e) => setForm((f) => ({ ...f, name: e.target.value }))}
            error={!!errors.name}
            helperText={errors.name ?? " "}
          />
          <TextField
            id="packageFromGuests"
            label="Gợi ý từ (khách)"
            type="number"
            value={form.suggestedFromGuests}
            onChange={(e) => setForm((f) => ({ ...f, suggestedFromGuests: e.target.value }))}
            error={!!errors.suggestedFromGuests}
            helperText={errors.suggestedFromGuests ?? " "}
          />
          <TextField
            id="packageOrder"
            label="Thứ tự hiển thị"
            type="number"
            value={form.sortOrder}
            onChange={(e) => setForm((f) => ({ ...f, sortOrder: e.target.value }))}
            error={!!errors.sortOrder}
            helperText={errors.sortOrder ?? " "}
          />
          <TextField
            id="packageDescription"
            label="Mô tả"
            value={form.description}
            onChange={(e) => setForm((f) => ({ ...f, description: e.target.value }))}
            error={!!errors.description}
            helperText={errors.description ?? "Tối đa 300 ký tự"}
            sx={{ gridColumn: "1 / -1" }}
          />
        </Box>

        <FormControlLabel
          sx={{ mb: 1 }}
          control={<Switch id="packageActive" checked={form.active} onChange={(e) => setForm((f) => ({ ...f, active: e.target.checked }))} />}
          label={form.active ? "Đang dùng (hiện khi lập hợp đồng)" : "Ngừng dùng"}
        />

        <Typography variant="subtitle2" sx={{ mt: 1, mb: 1, fontWeight: 600 }}>
          Dịch vụ trong combo ({form.items.length}) · Công thức: {money(perTable)}/bàn + {money(fixed)}
        </Typography>

        <Stack direction={{ xs: "column", sm: "row" }} spacing={1} alignItems={{ sm: "center" }} sx={{ mb: 1.5 }}>
          <TextField
            id="packageServicePick"
            select
            size="small"
            label="Chọn dịch vụ để thêm"
            value={pickId}
            onChange={(e) => setPickId(e.target.value)}
            sx={{ flex: 1 }}
          >
            {availableServices.map((s) => (
              <MenuItem key={s.id} value={String(s.id)}>
                {s.name} ({s.category} · {money(s.basePrice)}/{s.unit})
              </MenuItem>
            ))}
          </TextField>
          <TextField
            id="packageServiceQty"
            size="small"
            type="number"
            label="SL"
            value={pickQty}
            onChange={(e) => setPickQty(e.target.value)}
            sx={{ width: 90 }}
          />
          <FormControlLabel
            control={<Checkbox id="packageServicePerTable" checked={pickPerTable} onChange={(e) => setPickPerTable(e.target.checked)} />}
            label="Theo bàn"
          />
          <Button id="packageServiceAdd" variant="outlined" startIcon={<AddIcon />} disabled={!pickId} onClick={addService}>
            Thêm
          </Button>
        </Stack>

        {errors.items && <Alert severity="error" sx={{ mb: 1 }}>{errors.items}</Alert>}

        <Table id="packageItems" size="small">
          <TableHead>
            <TableRow>
              <TableCell>Dịch vụ</TableCell>
              <TableCell>Đơn giá</TableCell>
              <TableCell sx={{ width: 100 }}>Số lượng</TableCell>
              <TableCell align="center">Theo bàn</TableCell>
              <TableCell align="right">Xóa</TableCell>
            </TableRow>
          </TableHead>
          <TableBody>
            {form.items.length === 0 ? (
              <TableRow>
                <TableCell colSpan={5} align="center">
                  Chưa có dịch vụ nào trong combo.
                </TableCell>
              </TableRow>
            ) : (
              form.items.map((item) => (
                <TableRow key={item.catalogItemId} data-package-item={item.catalogItemId}>
                  <TableCell>
                    <Typography variant="body2" fontWeight={500}>{item.name}</Typography>
                    <Typography variant="caption" color="text.secondary">
                      {item.category} · {item.unit}{item.catalogActive === false ? " · (Đã ngừng dùng)" : ""}
                    </Typography>
                  </TableCell>
                  <TableCell>{money(item.unitPrice)}</TableCell>
                  <TableCell>
                    <TextField
                      size="small"
                      type="number"
                      value={item.quantity}
                      onChange={(e) => updateItem(item.catalogItemId, { quantity: Number.parseInt(e.target.value, 10) || 1 })}
                      slotProps={{ htmlInput: { min: 1, max: 1000 } }}
                    />
                  </TableCell>
                  <TableCell align="center">
                    <Checkbox
                      checked={!!item.perTable}
                      onChange={(e) => updateItem(item.catalogItemId, { perTable: e.target.checked })}
                    />
                  </TableCell>
                  <TableCell align="right">
                    <IconButton size="small" aria-label={`Xóa ${item.name}`} onClick={() => removeItem(item.catalogItemId)}>
                      <DeleteIcon fontSize="small" />
                    </IconButton>
                  </TableCell>
                </TableRow>
              ))
            )}
          </TableBody>
        </Table>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={saving}>Hủy</Button>
        <Button id="packageSave" variant="contained" onClick={save} disabled={saving}>
          {saving ? "Đang lưu…" : "Lưu"}
        </Button>
      </DialogActions>
    </Dialog>
  );
}
