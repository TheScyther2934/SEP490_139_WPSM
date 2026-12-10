import { useEffect, useState } from "react";
import { Alert, Box, Button, Dialog, DialogActions, DialogContent, DialogTitle, Divider, List, ListItem, ListItemText, MenuItem, Stack, TextField, Typography } from "@mui/material";
import StatusChip from "../../../../components/StatusChip";
import { resourceService } from "../../../../services/operationsService";
import { dateTimeVi, dateVi, slotLabel } from "../../../../utils/format";

// Allocate / substitute dialog (M-21). The time window is not entered here: every allocation covers the event's slot on the
// event day (see AllocationSteps.Window). After picking the event, the dialog shows what the event already holds so the same
// resource is not allocated twice; the server refuses a second row for the same (event, resource) and returns the existing one.
export default function AllocationDialog({ open, resources, projects, initial, conflict, busy, onClose, onSave, onRequestException,
  onEditExisting, lockProject = false, existingAllocations }) {
  const [form, setForm] = useState({});
  const [showErrors, setShowErrors] = useState(false);
  const [note, setNote] = useState("");
  const [eventAllocations, setEventAllocations] = useState([]);
  const [allocationsLoading, setAllocationsLoading] = useState(false);
  const [allocationsError, setAllocationsError] = useState(false);
  useEffect(() => {
    if (!open) return;
    setForm({
      resourceId: initial?.resourceId ?? "", projectCode: initial?.projectCode ?? "",
      quantity: initial?.quantity ?? 1,
    });
    setShowErrors(false);
    setNote("");
  }, [open, initial]);
  useEffect(() => {
    if (!open) return;
    if (!form.projectCode) { setEventAllocations([]); setAllocationsLoading(false); setAllocationsError(false); return; }
    if (Array.isArray(existingAllocations)) {
      setEventAllocations(existingAllocations); setAllocationsLoading(false); setAllocationsError(false); return;
    }
    let active = true;
    setAllocationsLoading(true);
    setAllocationsError(false);
    resourceService.eventAllocations(form.projectCode)
      .then((rows) => { if (active) setEventAllocations(rows ?? []); })
      .catch(() => { if (active) { setEventAllocations([]); setAllocationsError(true); } })
      .finally(() => { if (active) setAllocationsLoading(false); });
    return () => { active = false; };
  }, [open, form.projectCode, existingAllocations]);
  const resource = resources.find((r) => r.resourceId === Number(form.resourceId));
  const project = projects.find((p) => p.id === form.projectCode);
  const selectedExisting = eventAllocations.find((a) => a.resourceId === Number(form.resourceId) && a.allocationId !== initial?.allocationId);
  const existingIsPending = selectedExisting && (selectedExisting.exceptionStatus === "Pending" || selectedExisting.status === "PendingException");
  const errors = {};
  if (!form.resourceId) errors.resourceId = "Trường Tài nguyên là bắt buộc.";
  if (!form.projectCode) errors.projectCode = "Trường Sự kiện là bắt buộc.";
  if (!(Number(form.quantity) > 0)) errors.quantity = "Số lượng phải là số nguyên dương.";
  else if (resource && Number(form.quantity) > resource.totalQuantity) errors.quantity = `Tối đa ${resource.totalQuantity}.`;
  const err = (k) => (showErrors ? errors[k] : undefined);
  const set = (patch) => setForm((f) => ({ ...f, ...patch }));
  const body = () => ({
    resourceId: Number(form.resourceId), projectCode: form.projectCode, quantity: Number(form.quantity),
  });
  const save = () => { setShowErrors(true); if (Object.keys(errors).length === 0) onSave(body()); };
  // New allocations go to events that can still take them; an existing allocation keeps its event even once it moved on.
  const selectableProjects = projects.filter((p) => ["Adjusting", "Locked"].includes(p.status) || p.id === form.projectCode);
  const slotHint = project
    ? `${dateVi(project.eventDate)} · Ca ${slotLabel(project.slot)}${project.slotTime ? ` (${project.slotTime})` : ""}`
    : "Thời gian giữ tài nguyên lấy theo ca của sự kiện.";

  return (
    <Dialog open={open} onClose={busy ? undefined : onClose} fullWidth maxWidth="md">
      <DialogTitle>{initial?.allocationId ? "Đổi tài nguyên / số lượng" : "Phân bổ tài nguyên"}</DialogTitle>
      <DialogContent>
        <Stack spacing={2} sx={{ pt: 1 }} id="allocationForm">
          <TextField select label="Sự kiện" required value={form.projectCode ?? ""} onChange={(e) => set({ projectCode: e.target.value })}
            disabled={lockProject || !!initial?.allocationId}
            error={!!err("projectCode")} helperText={err("projectCode") ?? slotHint} slotProps={{ htmlInput: { "data-field": "project" } }}>
            {selectableProjects.map((p) => <MenuItem key={p.id} value={p.id}>{p.id} · {p.coupleName}</MenuItem>)}
          </TextField>
          {form.projectCode && (
            <Box>
              <Typography variant="subtitle2">Đã phân bổ cho sự kiện ({eventAllocations.length})</Typography>
              {allocationsLoading ? (
                <Typography variant="body2" color="text.secondary">Đang tải danh sách phân bổ…</Typography>
              ) : allocationsError ? (
                <Typography variant="body2" color="error">Không tải được danh sách phân bổ của sự kiện.</Typography>
              ) : eventAllocations.length === 0 ? (
                <Typography variant="body2" color="text.secondary">Chưa có tài nguyên nào.</Typography>
              ) : (
                <Stack divider={<Divider flexItem />} sx={{ maxHeight: 200, overflow: "auto", pr: 0.5 }}>
                  {eventAllocations.map((allocation) => {
                    const pendingRow = allocation.exceptionStatus === "Pending" || allocation.status === "PendingException";
                    return (
                      <Stack key={allocation.allocationId} direction="row" spacing={1} sx={{ alignItems: "center", py: 0.5 }}>
                        <Box sx={{ flex: 1, minWidth: 0 }}>
                          <Typography variant="body2" noWrap>{allocation.resourceType} · {allocation.resourceName}</Typography>
                          <Typography variant="caption" color="text.secondary">SL {allocation.quantity}{allocation.hall ? ` · ${allocation.hall}` : ""}</Typography>
                        </Box>
                        <StatusChip kind="allocation" status={pendingRow ? "PendingException" : allocation.status} />
                        {onEditExisting && !pendingRow && allocation.allocationId !== initial?.allocationId && (
                          <Button size="small" onClick={() => onEditExisting(allocation)}>Sửa</Button>
                        )}
                      </Stack>
                    );
                  })}
                </Stack>
              )}
            </Box>
          )}
          <TextField select label="Tài nguyên" required value={form.resourceId ?? ""} onChange={(e) => set({ resourceId: e.target.value })}
            error={!!err("resourceId")} helperText={err("resourceId") ?? (resource ? `Tổng số: ${resource.totalQuantity}` : " ")} slotProps={{ htmlInput: { "data-field": "resource" } }}>
            {resources.filter((r) => r.status === "Active" || r.resourceId === Number(form.resourceId)).map((r) => (
              <MenuItem key={r.resourceId} value={r.resourceId}>{r.type} · {r.name}{r.status !== "Active" ? " (đang bảo trì)" : ""}</MenuItem>
            ))}
          </TextField>
          {selectedExisting && !conflict?.message && (
            <Alert severity={existingIsPending ? "warning" : "info"}
              action={!existingIsPending && onEditExisting ? (
                <Button color="inherit" size="small" onClick={() => onEditExisting(selectedExisting)}>Sửa phân bổ hiện có</Button>
              ) : undefined}>
              Sự kiện này đã có {selectedExisting.quantity} {selectedExisting.resourceName}.
              {existingIsPending
                ? " Đang chờ Admin nên chưa sửa được; hãy giải phóng nếu cần."
                : " Hãy cập nhật phân bổ hiện có thay vì thêm một dòng mới."}
            </Alert>
          )}
          <TextField type="number" label="Số lượng" required value={form.quantity ?? ""} onChange={(e) => set({ quantity: e.target.value })}
            error={!!err("quantity")} helperText={err("quantity") ?? " "} slotProps={{ htmlInput: { min: 1, "data-field": "quantity" } }} />
          {conflict?.message && (
            <Alert severity="error" id="conflictAlert">
              {conflict.message}
              {conflict.conflicts?.length > 0 && (
                <List dense>
                  {conflict.conflicts.map((c, i) => (
                    <ListItem key={i} disableGutters><ListItemText primary={`${c.projectCode}: ${c.quantity} đơn vị`} secondary={`${dateTimeVi(c.startTime)} – ${dateTimeVi(c.endTime)}`} /></ListItem>
                  ))}
                </List>
              )}
              {conflict.conflicts?.length > 0 && "Chọn tài nguyên khác hoặc giảm số lượng rồi lưu lại. Nếu không thể, gửi yêu cầu ngoại lệ tới Admin."}
            </Alert>
          )}
          {conflict?.conflicts?.length > 0 && !initial?.allocationId && (
            <TextField label="Ghi chú yêu cầu ngoại lệ" multiline minRows={2} value={note} onChange={(e) => setNote(e.target.value)}
              helperText={`${note.length}/300`} error={note.length > 300} slotProps={{ htmlInput: { "data-field": "exceptionNote" } }} />
          )}
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={busy}>Hủy</Button>
        {conflict?.conflicts?.length > 0 && !initial?.allocationId && (
          <Button color="warning" disabled={busy || !note.trim() || note.length > 300} onClick={() => onRequestException({ ...body(), note: note.trim() })}>
            Yêu cầu ngoại lệ
          </Button>
        )}
        <Button variant="contained" onClick={save} disabled={busy}>Lưu</Button>
      </DialogActions>
    </Dialog>
  );
}
