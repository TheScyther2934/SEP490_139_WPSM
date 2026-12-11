import { useCallback, useMemo, useReducer } from "react";
import { useNavigate, useSearchParams } from "react-router-dom";
import { Button, Stack } from "@mui/material";
import AddIcon from "@mui/icons-material/Add";
import PageHeader from "../../../components/PageHeader";
import DataState from "../../../components/DataState";
import TextDialog from "../../../components/TextDialog";
import CalendarToolbar from "./components/CalendarToolbar";
import CalendarSummaryCards from "./components/CalendarSummaryCards";
import HallGrid from "./components/HallGrid";
import ResourceGrid from "./components/ResourceGrid";
import MonthCalendar from "./components/MonthCalendar";
import UsageDialog from "./components/UsageDialog";
import AllocationDialog from "./components/AllocationDialog";
import ResourceStatusList from "./components/ResourceStatusList";
import { useAsync } from "../../../hooks/useAsync";
import { useAction } from "../../../hooks/useAction";
import { resourceService } from "../../../services/operationsService";
import { projectService } from "../../../services/projectService";
import { PATHS } from "../../../routes/paths";
import { isoDate } from "../../../utils/format";

// Fixed by CK_Resources_Type (InitialPostgresExtras.cs); used for the toolbar's resource-type filter.
const RESOURCE_TYPES = ["Audio", "Follow Light", "Decor Frame", "Technician", "Kitchen"];

const addDays = (iso, amount) => { const d = new Date(`${iso}T00:00:00`); d.setDate(d.getDate() + amount); return isoDate(d); };
const addMonths = (iso, amount) => { const d = new Date(`${iso}T00:00:00`); d.setMonth(d.getMonth() + amount); return isoDate(d); };

// The Day/Week/Month period containing `anchor` (SDS M-21: "browse ... across Day, Week, and Month views").
function periodOf(view, anchor) {
  if (view === "day") return { from: anchor, to: anchor };
  if (view === "month") {
    const d = new Date(`${anchor}T00:00:00`);
    return { from: isoDate(new Date(d.getFullYear(), d.getMonth(), 1)), to: isoDate(new Date(d.getFullYear(), d.getMonth() + 1, 0)) };
  }
  const d = new Date(`${anchor}T00:00:00`);
  const monday = addDays(anchor, -((d.getDay() + 6) % 7));
  return { from: monday, to: addDays(monday, 6) };
}
function daysOf(from, to) {
  const days = [];
  for (let day = from; day <= to; day = addDays(day, 1)) days.push(day);
  return days;
}

const initialDialogs = { editing: null, conflict: null, releasing: null, reporting: null, usage: null };

function dialogReducer(state, action) {
  switch (action.type) {
    case "OPEN_EDIT":
      return { ...state, conflict: null, usage: null, editing: action.payload ?? {} };
    case "SET_CONFLICT":
      return { ...state, conflict: action.payload };
    case "CLOSE_EDIT":
      return { ...state, editing: null };
    case "OPEN_USAGE":
      return { ...state, usage: action.payload };
    case "CLOSE_USAGE":
      return { ...state, usage: null };
    case "OPEN_RELEASE":
      return { ...state, releasing: action.payload };
    case "CLOSE_RELEASE":
      return { ...state, releasing: null };
    case "OPEN_REPORT":
      return { ...state, reporting: action.payload };
    case "CLOSE_REPORT":
      return { ...state, reporting: null };
    default:
      return state;
  }
}

// M-21 (UC-25, UC-26, UC-47): hall grid and shared-resource grid by Day/Week/Month; capacity conflicts highlighted red,
// re-checked whenever an allocation is saved.
export default function ResourceCalendar() {
  const navigate = useNavigate();
  const [params, setParams] = useSearchParams();
  const today = useMemo(() => isoDate(new Date()), []);
  const view = params.get("view") || "week";
  const anchor = params.get("date") || today;
  const hallId = params.get("hall") || "";
  const type = params.get("type") || "";
  const onlyConflicts = params.get("conflicts") === "1";

  const range = useMemo(() => periodOf(view, anchor), [view, anchor]);
  const days = useMemo(() => daysOf(range.from, range.to), [range.from, range.to]);

  const changeFilters = useCallback((patch) => {
    const next = { view, date: anchor, hall: hallId, type, conflicts: onlyConflicts ? "1" : "", ...patch };
    setParams(Object.fromEntries(Object.entries(next).filter(([, v]) => v)), { replace: true });
  }, [view, anchor, hallId, type, onlyConflicts, setParams]);

  const onStep = useCallback((direction) => {
    changeFilters({ date: view === "month" ? addMonths(anchor, direction) : addDays(anchor, direction * (view === "week" ? 7 : 1)) });
  }, [changeFilters, view, anchor]);

  const onToday = useCallback(() => changeFilters({ date: today }), [changeFilters, today]);

  // Resource type is filtered client-side (below) so the toolbar's per-type totals stay accurate however it is set.
  const calendar = useAsync(() => resourceService.calendar({ from: range.from, to: range.to, hallId: hallId || undefined }), [range.from, range.to, hallId]);
  const lookups = useAsync(() => Promise.all([projectService.getHalls(), projectService.getProjects()]));
  const [halls, projects] = lookups.data ?? [[], []];
  const { busy, run } = useAction();
  const [dialogs, dispatchDialog] = useReducer(dialogReducer, initialDialogs);

  const allResources = calendar.data?.resources ?? [];
  const allAllocations = calendar.data?.allocations ?? [];
  const allLanes = calendar.data?.lanes ?? [];
  const bookings = calendar.data?.bookings ?? [];

  const resources = useMemo(() => (type ? allResources.filter((r) => r.type === type) : allResources), [allResources, type]);
  const lanes = useMemo(() => (type ? allLanes.filter((l) => l.type === type) : allLanes), [allLanes, type]);
  const visibleHalls = useMemo(() => (hallId ? halls.filter((h) => String(h.hallId) === hallId) : halls), [halls, hallId]);
  const conflictCount = useMemo(() => lanes.filter((l) => l.usages.some((u) => u.hasConflict)).length, [lanes]);
  const toolbarFilters = useMemo(() => ({ hallId, type, onlyConflicts }), [hallId, type, onlyConflicts]);

  const types = useMemo(() => RESOURCE_TYPES.map((t) => ({
    type: t, label: t, totalQuantity: allResources.filter((r) => r.type === t).reduce((sum, r) => sum + r.totalQuantity, 0),
  })), [allResources]);

  const summary = useMemo(() => {
    // Hall counters follow the hall filter; the resource pool is shared by every hall and stays venue-wide.
    const totalSlots = visibleHalls.reduce((sum, h) => sum + h.slots.length, 0) * (days.length || 1);
    return {
      events: bookings.length, bookedSlots: bookings.length, totalSlots,
      hallUtilization: totalSlots ? (bookings.length / totalSlots) * 100 : 0,
      allocations: allAllocations.length, pendingExceptions: allAllocations.filter((a) => a.exceptionStatus === "Pending").length,
      conflicts: conflictCount,
    };
  }, [visibleHalls, bookings, allAllocations, conflictCount, days.length]);

  const open = useCallback((initial) => dispatchDialog({ type: "OPEN_EDIT", payload: initial }), []);
  const openNew = useCallback(() => open(null), [open]);
  const closeEdit = useCallback(() => dispatchDialog({ type: "CLOSE_EDIT" }), []);
  const openUsage = useCallback((lane, date) => dispatchDialog({ type: "OPEN_USAGE", payload: { lane, date } }), []);
  const closeUsage = useCallback(() => dispatchDialog({ type: "CLOSE_USAGE" }), []);
  const openRelease = useCallback((item) => dispatchDialog({ type: "OPEN_RELEASE", payload: item }), []);
  const closeRelease = useCallback(() => dispatchDialog({ type: "CLOSE_RELEASE" }), []);
  const openReport = useCallback((r, broken) => dispatchDialog({ type: "OPEN_REPORT", payload: { resourceId: r.resourceId, name: r.name, broken } }), []);
  const closeReport = useCallback(() => dispatchDialog({ type: "CLOSE_REPORT" }), []);
  const selectProject = useCallback((booking) => open({ projectCode: booking.projectCode }), [open]);
  const selectDay = useCallback((day) => changeFilters({ view: "day", date: day }), [changeFilters]);
  const editAllocation = useCallback((a) => open({ ...a }), [open]);

  const reloadCalendar = calendar.reload;
  const save = useCallback(async (body) => {
    const editingId = dialogs.editing?.allocationId;
    const result = await run(() => (editingId ? resourceService.update(editingId, body) : resourceService.allocate(body)));
    if (!result) return;
    if (result.existing) {
      if (result.existing.exceptionStatus === "Pending" || result.existing.status === "PendingException") {
        dispatchDialog({ type: "SET_CONFLICT", payload: result });
        return;
      }
      open({ ...result.existing });
      return;
    }
    if (!result.allocation) { dispatchDialog({ type: "SET_CONFLICT", payload: result }); return; }
    closeEdit();
    reloadCalendar();
  }, [dialogs.editing?.allocationId, run, open, closeEdit, reloadCalendar]);

  const requestException = useCallback(async (body) => {
    const result = await run(() => resourceService.requestException(body), "Đã gửi yêu cầu ngoại lệ tới Admin.");
    if (result?.existing) {
      if (result.existing.exceptionStatus === "Pending" || result.existing.status === "PendingException") {
        dispatchDialog({ type: "SET_CONFLICT", payload: result });
        return;
      }
      open({ ...result.existing });
      return;
    }
    if (result?.allocation) navigate(PATHS.manager.conflict(result.allocation.allocationId));
  }, [run, open, navigate]);

  const release = useCallback(async () => {
    if (!dialogs.releasing) return;
    if (await run(() => resourceService.release(dialogs.releasing.allocationId), "Đã giải phóng tài nguyên.")) {
      closeRelease();
      reloadCalendar();
    }
  }, [dialogs.releasing, run, closeRelease, reloadCalendar]);

  const reportIssue = useCallback(async (note) => {
    if (!dialogs.reporting) return;
    const ok = await run(() => resourceService.reportIssue(dialogs.reporting.resourceId, dialogs.reporting.broken, note),
      dialogs.reporting.broken ? `Đã báo hỏng ${dialogs.reporting.name}.` : `Đã báo ${dialogs.reporting.name} sửa xong.`);
    if (ok) { closeReport(); reloadCalendar(); }
  }, [dialogs.reporting, run, closeReport, reloadCalendar]);

  const allocateFromUsage = useCallback(() => {
    if (dialogs.usage?.lane) open({ resourceId: dialogs.usage.lane.resourceId });
  }, [dialogs.usage, open]);

  return (
    <>
      <PageHeader code="M-21" title="Lịch tài nguyên"
        actions={<Button variant="contained" startIcon={<AddIcon />} onClick={openNew} disabled={!calendar.data}>Phân bổ tài nguyên</Button>} />
      <CalendarToolbar view={view} range={range} halls={halls} types={types} filters={toolbarFilters}
        conflictCount={conflictCount} onChange={changeFilters} onStep={onStep} onToday={onToday} />
      <DataState loading={calendar.loading} error={calendar.error} onRetry={calendar.reload}>
        {calendar.data && (
          <>
            <CalendarSummaryCards summary={summary} hallFiltered={!!hallId} />
            {view === "month" ? (
              <MonthCalendar range={range} days={days} bookings={bookings} lanes={lanes} anchor={anchor} onSelectDay={selectDay} />
            ) : (
              <Stack spacing={2}>
                <HallGrid halls={visibleHalls} bookings={bookings} days={days} view={view} onSelectProject={selectProject} />
                <ResourceGrid lanes={lanes} days={days} view={view} onlyConflicts={onlyConflicts} hallFiltered={!!hallId} onOpenUsage={openUsage} />
              </Stack>
            )}
            <ResourceStatusList resources={resources} busy={busy} onReportIssue={openReport} />
          </>
        )}
      </DataState>
      <UsageDialog open={!!dialogs.usage} lane={dialogs.usage?.lane} date={dialogs.usage?.date} onClose={closeUsage}
        onAllocate={allocateFromUsage} onEdit={editAllocation} onRelease={openRelease} />
      <AllocationDialog open={!!dialogs.editing} resources={allResources} projects={projects} initial={dialogs.editing} conflict={dialogs.conflict}
        busy={busy} onClose={closeEdit} onSave={save} onRequestException={requestException} onEditExisting={editAllocation} />
      <TextDialog open={!!dialogs.releasing} title="Giải phóng tài nguyên" busy={busy} confirmText="Giải phóng" color="error"
        description={dialogs.releasing && `${dialogs.releasing.resourceName} của ${dialogs.releasing.projectCode} sẽ được trả lại.`}
        onClose={closeRelease} onConfirm={release} />
      <TextDialog open={!!dialogs.reporting} title={dialogs.reporting?.broken ? "Báo hỏng tài nguyên" : "Báo tài nguyên đã sửa xong"} busy={busy}
        confirmText="Xác nhận" color={dialogs.reporting?.broken ? "warning" : "success"} label="Ghi chú (không bắt buộc)" maxLength={300}
        description={dialogs.reporting && (dialogs.reporting.broken
          ? `${dialogs.reporting.name} sẽ ẩn khỏi danh sách phân bổ mới cho đến khi được báo sửa xong. Các lượt phân bổ đã có vẫn giữ.`
          : `${dialogs.reporting.name} sẽ dùng được lại cho các lượt phân bổ mới.`)}
        onClose={closeReport} onConfirm={reportIssue} />
    </>
  );
}
