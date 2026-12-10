import { Button, Card, CardContent, Chip, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, Typography } from "@mui/material";

const STATUS_LABEL = { Active: "Đang dùng", Maintenance: "Đang bảo trì", Retired: "Đã loại bỏ" };
const STATUS_COLOR = { Active: { bgcolor: "success.light", color: "success.main" }, Maintenance: { bgcolor: "warning.light", color: "warning.dark" }, Retired: { bgcolor: "#eceff3", color: "text.secondary" } };

// RESOURCE-STATUS (M-21): the Manager reports equipment broken during an event (or clears it once fixed). A resource under
// maintenance keeps its existing allocations; it is only hidden from the picker for a new one (AllocationDialog).
export default function ResourceStatusList({ resources, busy, onReportIssue }) {
  const relevant = resources.filter((r) => r.status !== "Retired");
  if (relevant.length === 0) return null;
  return (
    <Card sx={{ mb: 2 }}>
      <CardContent><Typography variant="subtitle1" fontWeight={600}>Trạng thái tài nguyên</Typography></CardContent>
      <TableContainer>
        <Table size="small" id="resourceStatusTable">
          <TableHead><TableRow><TableCell>Tài nguyên</TableCell><TableCell align="center">Trạng thái</TableCell><TableCell /></TableRow></TableHead>
          <TableBody>
            {relevant.map((r) => (
              <TableRow key={r.resourceId} data-resource-status={r.resourceId}>
                <TableCell>{r.type} · {r.name}</TableCell>
                <TableCell align="center">
                  <Chip size="small" label={STATUS_LABEL[r.status] ?? r.status} sx={STATUS_COLOR[r.status]} />
                  {r.statusNote && <Typography variant="caption" color="text.secondary" sx={{ display: "block" }}>{r.statusNote}</Typography>}
                </TableCell>
                <TableCell align="right">
                  {r.status === "Active" ? (
                    <Button size="small" color="warning" disabled={busy} onClick={() => onReportIssue(r, true)}>Báo hỏng</Button>
                  ) : (
                    <Button size="small" color="success" disabled={busy} onClick={() => onReportIssue(r, false)}>Đã sửa xong</Button>
                  )}
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </TableContainer>
    </Card>
  );
}
