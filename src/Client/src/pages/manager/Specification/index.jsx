import { useCallback, useEffect, useMemo, useReducer } from "react";
import { Link as RouterLink } from "react-router-dom";
import { useDispatch } from "react-redux";
import {
  Alert, Button, Dialog, DialogActions, DialogContent, DialogTitle, MenuItem, Stack, TextField, Typography,
} from "@mui/material";
import AddIcon from "@mui/icons-material/Add";
import SaveIcon from "@mui/icons-material/Save";
import UndoIcon from "@mui/icons-material/Undo";
import SpecSummary from "./components/SpecSummary";
import SpecTable from "./components/SpecTable";
import CatalogPickerDialog from "./components/CatalogPickerDialog";
import ProposalPanel from "./components/ProposalPanel";
import { useAsync } from "../../../hooks/useAsync";
import { lineError, specTotal, toSpecificationBody } from "./rules";
import { useProject } from "../../../hooks/useProject";
import { projectService } from "../../../services/projectService";
import { projectUpdated } from "../../../store/projectSlice";
import { notify } from "../../../store/notifySlice";
import { PATHS } from "../../../routes/paths";
import { dateTimeVi, dateVi, errorMessage, money } from "../../../utils/format";

const toRows = (specification) => (specification ?? []).map((s) => ({ ...s, description: s.description ?? "" }));
const NOTE_TYPES = [
  { value: "Adjustment", label: "Điều chỉnh dịch vụ" },
  { value: "Tasting", label: "Sau buổi thử món" },
  { value: "Fitting", label: "Sau buổi thử đồ" },
];

function specReducer(state, action) {
  switch (action.type) {
    case "SYNC_ROWS":
      return { ...state, rows: toRows(action.payload) };
    case "CHANGE_ROW":
      return {
        ...state,
        rows: state.rows.map((r) => (r.catalogItemId === action.id ? { ...r, ...action.patch } : r)),
      };
    case "REMOVE_ROW":
      return { ...state, rows: state.rows.filter((r) => r.catalogItemId !== action.id) };
    case "ADD_ROW": {
      const item = action.item;
      return {
        ...state,
        rows: [...state.rows, {
          catalogItemId: Number(item.id), name: item.name, category: item.category, description: item.name,
          quantity: 1, unit: item.unit, unitPrice: item.basePrice, lineTotal: item.basePrice,
        }],
      };
    }
    case "SET_PICKER":
      return { ...state, pickerOpen: action.open };
    case "SET_NOTE_DIALOG":
      return { ...state, noteOpen: action.open };
    case "SET_NOTE":
      return { ...state, note: action.value };
    case "SET_NOTE_TYPE":
      return { ...state, noteType: action.value };
    case "ACTION_START":
      return { ...state, saving: true, error: "" };
    case "ACTION_ERROR":
      return { ...state, saving: false, error: action.error, noteOpen: action.closeNote ? false : state.noteOpen };
    case "ACTION_DONE":
      return { ...state, saving: false };
    case "SAVE_SUCCESS":
      return { ...state, saving: false, rows: toRows(action.specification), noteOpen: false, note: "" };
    default:
      return state;
  }
}

// Services booked for the event. Stage 2 (until the lock date): the customer tells the operator what to change, the operator edits the
// lines and sends them as a proposal with a note; they apply only when the customer confirms in the app (expired on the lock date). The
// total may go up freely but not below the agreed floor. After the lock: read-only.
export default function Specification() {
  const dispatch = useDispatch();
  const { project, catalog, priceFrames } = useProject();
  const [state, dispatchSpec] = useReducer(specReducer, project.specification, (spec) => ({
    rows: toRows(spec),
    pickerOpen: false,
    noteOpen: false,
    note: "",
    noteType: "Adjustment",
    saving: false,
    error: "",
  }));

  useEffect(() => {
    dispatchSpec({ type: "SYNC_ROWS", payload: project.specification });
  }, [project]);

  const adjustments = useAsync(() => projectService.getAdjustments(project.id), [project.id]);
  const reloadAdjustments = adjustments.reload;

  const withdraw = useCallback(async () => {
    dispatchSpec({ type: "ACTION_START" });
    try {
      const result = await projectService.withdrawAdjustment(project.id);
      dispatch(notify(result.message));
      reloadAdjustments({ silent: true });
      dispatchSpec({ type: "ACTION_DONE" });
    } catch (e) {
      dispatchSpec({ type: "ACTION_ERROR", error: errorMessage(e) });
    }
  }, [project.id, dispatch, reloadAdjustments]);

  const readOnly = !project.canAdjust;
  const baseRows = useMemo(() => toRows(project.specification), [project.specification]);
  const savedPriceMap = useMemo(() => {
    const map = new Map();
    for (const s of project.specification ?? []) map.set(Number(s.catalogItemId), s.unitPrice);
    return map;
  }, [project.specification]);

  const selectedIds = useMemo(() => new Set(state.rows.map((r) => Number(r.catalogItemId))), [state.rows]);
  const signedPrice = useCallback((id) => savedPriceMap.get(Number(id)), [savedPriceMap]);
  const isNew = useCallback((id) => !savedPriceMap.has(Number(id)), [savedPriceMap]);

  const rowsValid = useMemo(
    () => state.rows.length > 0 && state.rows.every((r) => !lineError(r, priceFrames, catalog, !savedPriceMap.has(Number(r.catalogItemId)), savedPriceMap.get(Number(r.catalogItemId)))),
    [state.rows, priceFrames, catalog, savedPriceMap]
  );

  const total = useMemo(() => specTotal(state.rows), [state.rows]);
  const belowFloor = total < project.minimumTotal;

  const dirty = useMemo(() => {
    if (state.rows.length !== baseRows.length) return true;
    for (let i = 0; i < state.rows.length; i++) {
      const a = state.rows[i];
      const b = baseRows[i];
      if (
        a.catalogItemId !== b.catalogItemId ||
        Number(a.quantity) !== Number(b.quantity) ||
        Number(a.unitPrice) !== Number(b.unitPrice) ||
        a.description !== b.description
      ) {
        return true;
      }
    }
    return false;
  }, [state.rows, baseRows]);

  const change = useCallback((id, patch) => dispatchSpec({ type: "CHANGE_ROW", id, patch }), []);
  const remove = useCallback((id) => dispatchSpec({ type: "REMOVE_ROW", id }), []);
  const add = useCallback((item) => dispatchSpec({ type: "ADD_ROW", item }), []);
  const resetRows = useCallback(() => dispatchSpec({ type: "SYNC_ROWS", payload: project.specification }), [project.specification]);
  const openPicker = useCallback(() => dispatchSpec({ type: "SET_PICKER", open: true }), []);
  const closePicker = useCallback(() => dispatchSpec({ type: "SET_PICKER", open: false }), []);
  const openNote = useCallback(() => dispatchSpec({ type: "SET_NOTE_DIALOG", open: true }), []);
  const closeNote = useCallback(() => dispatchSpec({ type: "SET_NOTE_DIALOG", open: false }), []);

  const save = useCallback(async () => {
    dispatchSpec({ type: "ACTION_START" });
    try {
      const saved = await projectService.saveSpecification(project.id, toSpecificationBody(state.rows, state.note.trim(), state.noteType));
      dispatch(projectUpdated(saved));
      dispatch(notify("Đã gửi đề xuất cho khách. Dịch vụ thay đổi khi khách xác nhận."));
      reloadAdjustments({ silent: true });
      dispatchSpec({ type: "SAVE_SUCCESS", specification: saved.specification });
    } catch (e) {
      dispatchSpec({ type: "ACTION_ERROR", error: errorMessage(e), closeNote: true });
    }
  }, [project.id, state.rows, state.note, state.noteType, dispatch, reloadAdjustments]);

  return (
    <>
      <Stack direction={{ xs: "column", md: "row" }} spacing={2} sx={{ mb: 2, justifyContent: "space-between" }}>
        <div>
          <Typography variant="h6">Dịch vụ đã đặt</Typography>
          <Typography variant="body2" color="text.secondary">
            {readOnly ? "Dịch vụ đã khóa, chỉ xem." : `Khách báo thay đổi, bạn sửa và gửi đề xuất; khách xác nhận trên ứng dụng thì mới áp dụng. Hạn: ${dateVi(project.lockDate)}.`}
          </Typography>
        </div>
        {!readOnly && (
          <Stack direction="row" spacing={1} sx={{ flexWrap: "wrap", gap: 1, alignItems: "flex-start" }}>
            <Button variant="outlined" startIcon={<AddIcon />} disabled={state.saving} onClick={openPicker}>Thêm dịch vụ</Button>
            <Button variant="text" startIcon={<UndoIcon />} disabled={state.saving || !dirty} onClick={resetRows}>Hoàn tác</Button>
            <Button id="saveSpecificationBtn" variant="contained" startIcon={<SaveIcon />} disabled={state.saving || !dirty || !rowsValid || belowFloor}
              onClick={openNote}>Gửi đề xuất cho khách</Button>
          </Stack>
        )}
      </Stack>

      {state.error && <Alert severity="error" role="alert" sx={{ mb: 2 }}>{state.error}</Alert>}
      {readOnly && project.status !== "Cancelled" && (
        <Alert severity="info" sx={{ mb: 2 }}
          action={project.canAddAddon && <Button color="inherit" component={RouterLink} to={PATHS.manager.addons(project.id)}>Tạo hợp đồng phát sinh</Button>}>
          Dịch vụ đã khóa{project.lockedAt ? ` lúc ${dateTimeVi(project.lockedAt)}` : ` từ ${dateVi(project.lockDate)}`}. Khách cần thêm gì thì tạo hợp đồng phát sinh.
        </Alert>
      )}
      {!readOnly && belowFloor && (
        <Alert severity="error" sx={{ mb: 2 }}>
          Tổng sau khi sửa ({money(total)}) thấp hơn mức tối thiểu {money(project.minimumTotal)}. Khách không được giảm quá 30% giá trị lúc ký.
        </Alert>
      )}
      <ProposalPanel adjustments={adjustments.data ?? []} canWithdraw={!readOnly} busy={state.saving} onWithdraw={withdraw} />
      <SpecSummary signedValue={project.baseValue} savedTotal={project.currentTotal} total={total} minimumTotal={project.minimumTotal} />
      <SpecTable rows={state.rows} priceFrames={priceFrames} catalog={catalog} readOnly={readOnly} onChange={change} onRemove={remove} total={total}
        isNew={isNew} signedPrice={signedPrice} />

      <CatalogPickerDialog open={state.pickerOpen} catalog={catalog} priceFrames={priceFrames}
        selectedIds={selectedIds} onAdd={add} onClose={closePicker} />

      <Dialog open={state.noteOpen} onClose={state.saving ? undefined : closeNote} fullWidth maxWidth="sm">
        <DialogTitle>Gửi đề xuất điều chỉnh</DialogTitle>
        <DialogContent>
          <Typography sx={{ mb: 2 }}>
            Tổng giá trị: {money(project.currentTotal)} → <b>{money(total)}</b>. Khách nhận thông báo và email, xác nhận trên ứng dụng thì dịch vụ mới đổi. Ghi rõ khách yêu cầu gì.
          </Typography>
          <TextField select fullWidth label="Lý do" value={state.noteType} onChange={(e) => dispatchSpec({ type: "SET_NOTE_TYPE", value: e.target.value })} sx={{ mb: 2 }}>
            {NOTE_TYPES.map((t) => <MenuItem key={t.value} value={t.value}>{t.label}</MenuItem>)}
          </TextField>
          <TextField autoFocus fullWidth multiline minRows={3} label="Nội dung ghi chú" required value={state.note}
            onChange={(e) => dispatchSpec({ type: "SET_NOTE", value: e.target.value })} helperText={`${state.note.length}/1000 · tối thiểu 5 ký tự`}
            slotProps={{ htmlInput: { maxLength: 1000 } }} />
        </DialogContent>
        <DialogActions>
          <Button onClick={closeNote} disabled={state.saving}>Hủy</Button>
          <Button id="sendProposal" variant="contained" onClick={save} disabled={state.saving || state.note.trim().length < 5}>Gửi đề xuất</Button>
        </DialogActions>
      </Dialog>
    </>
  );
}
