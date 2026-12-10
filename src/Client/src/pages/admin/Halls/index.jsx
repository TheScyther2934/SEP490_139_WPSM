import { useEffect, useState } from "react";
import { useDispatch } from "react-redux";
import { useSearchParams } from "react-router-dom";
import { Box, Button, Card, InputAdornment, MenuItem, Stack, TextField } from "@mui/material";
import AddIcon from "@mui/icons-material/Add";
import SearchIcon from "@mui/icons-material/Search";
import PageHeader from "../../../components/PageHeader";
import DataState from "../../../components/DataState";
import HallTable from "./components/HallTable";
import HallDialog from "./components/HallDialog";
import HallConfirmDialog from "./components/HallConfirmDialog";
import { useAsync } from "../../../hooks/useAsync";
import { useAction } from "../../../hooks/useAction";
import { adminService } from "../../../services/adminService";
import { notify } from "../../../store/notifySlice";
import { errorMessage } from "../../../utils/format";
import { useIsAccountant } from "../../../hooks/useOfficePaths";

// A-20 hall management (outside the SRS): list, add, edit (name, guests, price, slots), turn off / on. Halls are never deleted.
// The Accountant only reads this screen (same pattern as Catalog, ACC-CATALOG-ACCESS): the Admin is the only one who adds or edits.
export default function Halls() {
  const dispatch = useDispatch();
  const readOnly = useIsAccountant();
  const [params, setParams] = useSearchParams();
  const { data, loading, error, reload, setData } = useAsync(() => adminService.getHalls());
  const [editing, setEditing] = useState(undefined);
  const [toggling, setToggling] = useState(null);
  const { busy, run } = useAction();

  const status = params.get("status") ?? "";
  const query = params.get("q") ?? "";
  const [text, setText] = useState(query);
  const setParam = (key, value) => setParams((p) => {
    const next = new URLSearchParams(p);
    if (value) next.set(key, value); else next.delete(key);
    return next;
  }, { replace: true });
  // The search box keeps its own state and reaches the URL after a pause (L-18).
  useEffect(() => {
    const value = text.trim() ? text : "";
    if (value === query) return undefined;
    const timer = setTimeout(() => setParam("q", value), 300);
    return () => clearTimeout(timer);
  });

  const replace = (saved) => setData((items) => (items ?? []).some((i) => i.id === saved.id)
    ? items.map((i) => (i.id === saved.id ? saved : i)) : [...(items ?? []), saved]);

  const save = async (form) => {
    try {
      const saved = editing ? await adminService.updateHall(editing.id, form) : await adminService.createHall(form);
      replace(saved);
      dispatch(notify(editing ? `Đã cập nhật ${saved.name}.` : `Đã thêm ${saved.name}.`));
      setEditing(undefined);
      return null;
    } catch (e) {
      return errorMessage(e);
    }
  };

  const confirmStatus = async () => {
    const hall = toggling;
    const saved = await run(() => adminService.setHallStatus(hall.id, !hall.active),
      hall.active ? `Đã ngừng hoạt động ${hall.name}.` : `Đã mở lại ${hall.name}.`);
    if (saved) replace(saved);
    setToggling(null);
  };

  const needle = query.trim().toLowerCase();
  const items = (data ?? []).filter((h) => (!needle || h.name.toLowerCase().includes(needle))
    && (!status || h.active === (status === "active")));

  return (
    <>
      <PageHeader code="A-20" title="Quản lý sảnh tiệc" subtitle="Thêm sảnh, sửa sức chứa và giá sảnh, chọn ca tiệc, ngừng hoặc mở lại sảnh." />
      <Card>
        <Stack direction={{ xs: "column", md: "row" }} spacing={2} sx={{ p: 2, borderBottom: 1, borderColor: "divider", alignItems: { md: "center" } }}>
          <TextField size="small" placeholder="Tìm theo tên sảnh" value={text} onChange={(e) => setText(e.target.value)} sx={{ width: { md: 280 } }}
            slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchIcon fontSize="small" /></InputAdornment> }, htmlInput: { "aria-label": "Tìm sảnh" } }} />
          <TextField id="hallStatusFilter" select size="small" label="Trạng thái" value={status} onChange={(e) => setParam("status", e.target.value)} sx={{ minWidth: 180 }}>
            <MenuItem value="">Tất cả</MenuItem>
            <MenuItem value="active">Đang hoạt động</MenuItem>
            <MenuItem value="inactive">Ngừng hoạt động</MenuItem>
          </TextField>
          <Box sx={{ flex: 1 }} />
          {!readOnly && <Button id="addHall" variant="contained" startIcon={<AddIcon />} onClick={() => setEditing(null)} sx={{ px: 3, py: 1 }}>Thêm sảnh</Button>}
        </Stack>
        <DataState loading={loading} error={error} onRetry={reload}>
          {data && <HallTable items={items} busy={busy} onEdit={setEditing} onToggle={setToggling} readOnly={readOnly} />}
        </DataState>
      </Card>
      {!readOnly && <HallDialog open={editing !== undefined} initial={editing} onClose={() => setEditing(undefined)} onSave={save} />}
      {!readOnly && <HallConfirmDialog hall={toggling} busy={busy} onClose={() => setToggling(null)} onConfirm={confirmStatus} />}
    </>
  );
}
