import { Link as RouterLink } from "react-router-dom";
import { Button, Card, CardContent, Chip, Stack, Table, TableBody, TableCell, TableHead, TableRow, Typography } from "@mui/material";
import { useAsync } from "../../../../hooks/useAsync";
import { usePaymentEvents } from "../../../../hooks/usePaymentEvents";
import { projectService } from "../../../../services/projectService";
import { PATHS } from "../../../../routes/paths";
import { dateTimeVi, dateVi } from "../../../../utils/format";

// Events waiting for this Manager to accept (new assignment or a handover), answered within 24 hours on the event page.
// Hidden when there is none.
export default function AssignmentRequests() {
  const { data, reload } = useAsync(() => projectService.getMyAssignments());
  usePaymentEvents(() => reload({ silent: true }));
  if (!data || data.length === 0) return null;
  return (
    <Card sx={{ mb: 2.5 }} id="myAssignmentRequests">
      <CardContent sx={{ pb: 0 }}>
        <Stack direction="row" spacing={1} sx={{ alignItems: "center" }}>
          <Typography variant="h6">Chờ bạn nhận</Typography>
          <Chip size="small" label={data.length} color="warning" />
        </Stack>
        <Typography variant="body2" color="text.secondary">Mở sự kiện để nhận hoặc từ chối. Quá hạn, kế toán sẽ giao cho quản lý khác.</Typography>
      </CardContent>
      <Table size="small">
        <TableHead>
          <TableRow><TableCell>Sự kiện</TableCell><TableCell>Khách</TableCell><TableCell>Sảnh · ngày cưới</TableCell><TableCell>Loại</TableCell><TableCell>Hạn trả lời</TableCell><TableCell /></TableRow>
        </TableHead>
        <TableBody>
          {data.map((a) => (
            <TableRow key={a.projectCode} data-assignment={a.projectCode}>
              <TableCell>{a.projectCode}</TableCell>
              <TableCell>{a.customerName}</TableCell>
              <TableCell>{a.hallName} · {dateVi(a.eventDate)}</TableCell>
              <TableCell>{a.kind === "Handover" ? `Bàn giao từ ${a.fromManagerName ?? "—"}` : "Giao mới"}</TableCell>
              <TableCell sx={{ whiteSpace: "nowrap" }}>{dateTimeVi(a.dueAt)}</TableCell>
              <TableCell align="right"><Button size="small" component={RouterLink} to={PATHS.manager.project(a.projectCode)}>Mở</Button></TableCell>
            </TableRow>
          ))}
        </TableBody>
      </Table>
    </Card>
  );
}
