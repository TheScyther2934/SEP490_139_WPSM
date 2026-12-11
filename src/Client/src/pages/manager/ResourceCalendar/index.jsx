import { useMemo, useState } from "react";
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

// M-21 (UC-25, UC-26, UC-47): hall grid and shared-resource grid by Day/Week/Month; capacity conflicts highlighted red,
// re-checked whenever an allocation is saved.
export default function ResourceCalendar() {
  const navigate = useNavigate();
  const [params, setParams] = useSearchParams();
  const today = isoDate(new Date());
  const view = params.get("view") || "week";
  const anchor = params.get("date") || today;
  const hallId = params.get("hall") || "";
  const type = params.get("type") || "";
  const onlyConflicts = params.get("conflicts") === "1";
  const range = periodOf(view, anchor);
  const days = daysOf(range.from, range.to);

  const changeFilters = (patch) => {
    const next = { view, date: anchor, hall: hallId, type, conflicts: onlyConflicts ? "1" : "", ...patch };
    setParams(Object.fromEntries(Object.entries(next).filter(([, v]) => v)), { replace: true });
  };
  const onStep = (direction) => changeFilters({ date: view === "month" ? addMonths(anchor, direction) : addDays(anchor, direction * (view === "week" ? 7 : 1)) });
  const onToday = () => changeFilters({ date: today });

  // Resource type is filtered client-side (below) so the toolbar's per-type totals stay accurate however it is set.
  const calendar = useAsync(() => resourceService.calendar({ from: range.from, to: range.to, hallId: hallId || undefined }), [range.from, range.to, hallId]);
  const lookups = useAsync(() => Promise.all([projectService.getHalls(), projectService.getProjects()]));
  const [halls, projects] = lookups.data ?? [[], []];
  const { busy, run } = useAction();
  const [editing, setEditing] = useState(null);
  const [conflict, setConflict] = useState(null);
  const [releasing, setReleasing] = useState(null);
  const [reporting, setReporting] = useState(null);
  const [usage, setUsage] = useState(null); // { lane, date }

  const allResources = calendar.data?.resources ?? [];
  const allAllocations = calendar.data?.allocations ?? [];
  const allLanes = calendar.data?.lanes ?? [];
  const bookings = calendar.data?.bookings ?? [];
  const resources = type ? allResources.filter((r) => r.type === type) : allResources;
  const lanes = type ? allLanes.filter((l) => l.type === type) : allLanes;
  const visibleHalls = hallId ? halls.filter((h) => String(h.hallId) === hallId) : halls;
  const conflictCount = lanes.filter((l) => l.usages.some((u) => u.hasConflict)).length;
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

  const open = (initial) => { setConflict(null); setUsage(null); setEditing(initial ?? {}); };
  const save = async (body) => {
    const result = await run(() => (editing.allocationId ? resourceService.update(editing.allocationId, body) : resourceService.allocate(body)));
    if (!result) return;
    if (result.existing) {
      if (result.existing.exceptionStatus === "Pending" || result.existing.status === "PendingException") { setConflict(result); return; }
      open({ ...result.existing });
      return;
    }
    if (!result.allocation) { setConflict(result); return; }
    setEditing(null);
    calendar.reload();
  };
  const requestException = async (body) => {
    const result = await run(() => resourceService.requestException(body), "Đã gửi yêu cầu ngoại lệ tới Admin.");
    if (result?.existing) {
      if (result.existing.exceptionStatus === "Pending" || result.existing.status === "PendingException") { setConflict(result); return; }
      open({ ...result.existing });
      return;
    }
    if (result?.allocation) navigate(PATHS.manager.conflict(result.allocation.allocationId));
  };
  const release = async () => {
    if (await run(() => resourceService.release(releasing.allocationId), "Đã giải phóng tài nguyên.")) { setReleasing(null); calendar.reload(); }
  };
  const reportIssue = async (note) => {
    const ok = await run(() => resourceService.reportIssue(reporting.resourceId, reporting.broken, note),
      reporting.broken ? `Đã báo hỏng ${reporting.name}.` : `Đã báo ${reporting.name} sửa xong.`);
    if (ok) { setReporting(null); calendar.reload(); }
  };
  return (
    <>
      <PageHeader code="M-21" title="Lịch tài nguyên"
        actions={<Button variant="contained" startIcon={<AddIcon />} onClick={() => open(null)} disabled={!calendar.data}>Phân bổ tài nguyên</Button>} />
      <CalendarToolbar view={view} range={range} halls={halls} types={types} filters={{ hallId, type, onlyConflicts }}
        conflictCount={conflictCount} onChange={changeFilters} onStep={onStep} onToday={onToday} />
      <DataState loading={calendar.loading} error={calendar.error} onRetry={calendar.reload}>
        {calendar.data && (
          <>
            <CalendarSummaryCards summary={summary} hallFiltered={!!hallId} />
            {view === "month" ? (
              <MonthCalendar range={range} days={days} bookings={bookings} lanes={lanes} anchor={anchor}
                onSelectDay={(day) => changeFilters({ view: "day", date: day })} />
            ) : (
              <Stack spacing={2}>
                <HallGrid halls={visibleHalls} bookings={bookings} days={days} view={view}
                  onSelectProject={(booking) => open({ projectCode: booking.projectCode })} />
                <ResourceGrid lanes={lanes} days={days} view={view} onlyConflicts={onlyConflicts} hallFiltered={!!hallId}
                  onOpenUsage={(lane, date) => setUsage({ lane, date })} />
              </Stack>
            )}
            <ResourceStatusList resources={resources} busy={busy}
              onReportIssue={(r, broken) => setReporting({ resourceId: r.resourceId, name: r.name, broken })} />
          </>
        )}
      </DataState>
      <UsageDialog open={!!usage} lane={usage?.lane} date={usage?.date} onClose={() => setUsage(null)}
        onAllocate={() => open({ resourceId: usage.lane.resourceId })}
        onEdit={(a) => open({ ...a })} onRelease={setReleasing} />
      <AllocationDialog open={!!editing} resources={calendar.data?.resources ?? []} projects={projects} initial={editing} conflict={conflict}
        busy={busy} onClose={() => setEditing(null)} onSave={save} onRequestException={requestException}
        onEditExisting={(allocation) => open({ ...allocation })} />
      <TextDialog open={!!releasing} title="Giải phóng tài nguyên" busy={busy} confirmText="Giải phóng" color="error"
        description={releasing && `${releasing.resourceName} của ${releasing.projectCode} sẽ được trả lại.`} onClose={() => setReleasing(null)} onConfirm={release} />
      <TextDialog open={!!reporting} title={reporting?.broken ? "Báo hỏng tài nguyên" : "Báo tài nguyên đã sửa xong"} busy={busy}
        confirmText="Xác nhận" color={reporting?.broken ? "warning" : "success"} label="Ghi chú (không bắt buộc)" maxLength={300}
        description={reporting && (reporting.broken
          ? `${reporting.name} sẽ ẩn khỏi danh sách phân bổ mới cho đến khi được báo sửa xong. Các lượt phân bổ đã có vẫn giữ.`
          : `${reporting.name} sẽ dùng được lại cho các lượt phân bổ mới.`)}
        onClose={() => setReporting(null)} onConfirm={reportIssue} />
    </>
  );
}
