import { memo, useLayoutEffect, useMemo, useRef } from "react";
import { Box, Card, CardContent, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, Typography } from "@mui/material";
import WarningAmberIcon from "@mui/icons-material/WarningAmber";
import { slotText, weekdayVi } from "../../../../utils/format";

const dayLabel = (day) => `${weekdayVi(day)} ${day.slice(8, 10)}/${day.slice(5, 7)}`;
const committedOf = (usage) => usage.reservedQuantity + usage.approvedQuantity;

// Green = within capacity, including a slot exactly full (4/4) — only a pending request needs attention. Amber = someone
// waits for the Admin. Red = two concurrent allocations exceed the pool (GBR-09).
const cellTone = (usage) => {
  if (!usage) return { bgcolor: "transparent", color: "text.secondary" };
  if (usage.hasConflict) return { bgcolor: "rgba(186, 26, 26, 0.10)", color: "error.dark" };
  if (usage.pendingQuantity > 0) return { bgcolor: "rgba(245, 158, 11, 0.14)", color: "warning.dark" };
  if (usage.peakQuantity === 0) return { bgcolor: "transparent", color: "text.secondary" };
  return { bgcolor: "rgba(21, 128, 61, 0.08)", color: "success.dark" };
};

const cellTooltip = (usage, lane) => {
  if (!usage || (usage.slots ?? []).length === 0) return "Chưa phân bổ";
  const slots = (usage.slots ?? []).map((slot) => `${slotText(slot.slotName)} ${slot.peakQuantity}/${lane.totalQuantity}`).join(" · ");
  return `${slots} · Cao nhất ${usage.peakQuantity}/${lane.totalQuantity}${usage.pendingQuantity ? ` · Chờ ${usage.pendingQuantity}` : ""}`;
};

const ResourceRow = memo(function ResourceRow({ lane, days, usageMap, onOpenUsage }) {
  return (
    <TableRow hover>
      <TableCell>
        <Typography variant="body2" fontWeight={600}>{lane.name}</Typography>
        <Typography variant="caption" color="text.secondary">{lane.type}</Typography>
      </TableCell>
      <TableCell align="center"><Typography variant="body2" fontWeight={600}>{lane.totalQuantity}</Typography></TableCell>
      {days.map((day) => {
        const usage = usageMap?.get(day);
        const tone = cellTone(usage);
        return (
          <TableCell key={day} align="center" sx={{ p: 0.5 }}>
            <Box
              role="button"
              tabIndex={0}
              title={cellTooltip(usage, lane)}
              onClick={() => onOpenUsage(lane, day)}
              onKeyDown={(event) => { if (event.key === "Enter" || event.key === " ") onOpenUsage(lane, day); }}
              sx={{
                cursor: "pointer", borderRadius: 1.5, px: 0.5, py: 0.5, border: 1, borderColor: usage?.hasConflict ? "error.light" : "transparent",
                ...tone, "&:hover": { outline: "1px solid", outlineColor: "primary.main" },
              }}
            >
              <Stack spacing={0.25} sx={{ alignItems: "center" }}>
                {usage?.hasConflict && <WarningAmberIcon sx={{ fontSize: 13 }} />}
                {usage && (usage.slots ?? []).length > 0 ? (usage.slots ?? []).map((slot) => (
                  <Typography key={slot.slotName} variant="caption" component="div" fontWeight={600}
                    color={slot.hasConflict ? "error.main" : "inherit"} sx={{ fontSize: 10, lineHeight: 1.25, whiteSpace: "nowrap" }}>
                    {slotText(slot.slotName)} {slot.peakQuantity}/{lane.totalQuantity}
                  </Typography>
                )) : (
                  <Typography variant="caption" fontWeight={600}>{usage ? committedOf(usage) : 0}/{lane.totalQuantity}</Typography>
                )}
                {usage?.pendingQuantity > 0 && (
                  <Typography variant="caption" component="div" sx={{ fontSize: 10, lineHeight: 1.2 }}>+{usage.pendingQuantity} chờ</Typography>
                )}
              </Stack>
            </Box>
          </TableCell>
        );
      })}
    </TableRow>
  );
});

// Lưới 2: shared resources × days, each cell split by slot. The capacity is a per-instant rule (GBR-09), so a day is over
// capacity only when the peak held at the same time exceeds the total; the day total is never used as the capacity number.
export default memo(function ResourceGrid({ lanes, days, view, onlyConflicts, hallFiltered, onOpenUsage }) {
  const scrollRef = useRef(null);
  const savedScroll = useRef({ left: 0, top: 0 });

  const visible = useMemo(
    () => (onlyConflicts ? lanes.filter((lane) => lane.usages.some((usage) => usage.hasConflict)) : lanes),
    [lanes, onlyConflicts]
  );

  // Pre-index usages by resourceId -> Map(date -> usage) for O(1) cell lookup.
  const usageIndex = useMemo(() => {
    const byLane = new Map();
    for (const lane of visible) {
      const byDate = new Map();
      for (const entry of lane.usages) byDate.set(entry.date, entry);
      byLane.set(lane.resourceId, byDate);
    }
    return byLane;
  }, [visible]);

  const dayHeaders = useMemo(() => days.map((day) => ({ day, label: dayLabel(day) })), [days]);

  // Restore scroll position before paint after data updates so the table doesn't jump visually.
  useLayoutEffect(() => {
    const el = scrollRef.current;
    if (!el) return;
    el.scrollLeft = savedScroll.current.left;
    el.scrollTop = savedScroll.current.top;
  }, [visible, days]);

  const handleScroll = (e) => {
    savedScroll.current = { left: e.currentTarget.scrollLeft, top: e.currentTarget.scrollTop };
  };

  return (
    <Card>
      <CardContent>
        <Stack direction="row" sx={{ justifyContent: "space-between", alignItems: "baseline", mb: 1.5, flexWrap: "wrap", gap: 1 }}>
          <Box>
            <Typography variant="h6">Lưới 2: Phân bổ tài nguyên dùng chung &amp; nhân sự kỹ thuật</Typography>
            <Typography variant="body2" color="text.secondary">
              Số đã giữ theo ca / tổng công suất mỗi ngày · bấm vào ô để xem phân bổ hoặc xử lý xung đột
            </Typography>
            {hallFiltered && (
              <Typography variant="caption" color="text.secondary">
                Lưới 1 đang lọc theo sảnh; Lưới 2 vẫn tính toàn bộ sảnh vì tài nguyên dùng chung.
              </Typography>
            )}
          </Box>
          <Stack direction="row" spacing={2} sx={{ alignItems: "center", flexWrap: "wrap" }}>
            <Stack direction="row" spacing={0.5} sx={{ alignItems: "center" }}>
              <Box sx={{ width: 12, height: 12, borderRadius: 0.5, bgcolor: "rgba(186, 26, 26, 0.10)", border: 1, borderColor: "error.light" }} />
              <Typography variant="caption" color="text.secondary">Xung đột công suất</Typography>
            </Stack>
            <Stack direction="row" spacing={0.5} sx={{ alignItems: "center" }}>
              <Box sx={{ width: 12, height: 12, borderRadius: 0.5, bgcolor: "rgba(245, 158, 11, 0.14)", border: 1, borderColor: "warning.light" }} />
              <Typography variant="caption" color="text.secondary">Chờ Admin</Typography>
            </Stack>
          </Stack>
        </Stack>
        <TableContainer ref={scrollRef} onScroll={handleScroll} sx={{ maxHeight: 620 }}>
          <Table size="small" stickyHeader id="resource-grid">
            <TableHead>
              <TableRow>
                <TableCell sx={{ minWidth: 220 }}>Tài nguyên dùng chung</TableCell>
                <TableCell align="center" sx={{ minWidth: 60 }}>Tổng</TableCell>
                {dayHeaders.map(({ day, label }) => <TableCell key={day} align="center" sx={{ minWidth: view === "day" ? 240 : 96 }}>{label}</TableCell>)}
              </TableRow>
            </TableHead>
            <TableBody>
              {visible.length === 0 ? (
                <TableRow>
                  <TableCell colSpan={days.length + 2} align="center" sx={{ py: 4 }}>
                    {onlyConflicts ? "Không có xung đột công suất trong kỳ đang xem." : "Chưa có tài nguyên nào được khai báo."}
                  </TableCell>
                </TableRow>
              ) : visible.map((lane) => (
                <ResourceRow key={lane.resourceId} lane={lane} days={days} usageMap={usageIndex.get(lane.resourceId)} onOpenUsage={onOpenUsage} />
              ))}
            </TableBody>
          </Table>
        </TableContainer>
      </CardContent>
    </Card>
  );
});
