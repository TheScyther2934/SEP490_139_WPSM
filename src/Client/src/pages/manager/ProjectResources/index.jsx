import { useState } from "react";
import { Link as RouterLink } from "react-router-dom";
import { useDispatch } from "react-redux";
import { Alert, Box, Button, Card, CardContent, Chip, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, Typography } from "@mui/material";
import AddIcon from "@mui/icons-material/Add";
import DataState from "../../../components/DataState";
import StatusChip from "../../../components/StatusChip";
import TextDialog from "../../../components/TextDialog";
import AllocationDialog from "../ResourceCalendar/components/AllocationDialog";
import { useProject } from "../../../hooks/useProject";
import { useAsync } from "../../../hooks/useAsync";
import { useAction } from "../../../hooks/useAction";
import { resourceService } from "../../../services/operationsService";
import { loadProject } from "../../../store/projectSlice";
import { notify } from "../../../store/notifySlice";
import { PATHS } from "../../../routes/paths";
import { dateVi, slotText } from "../../../utils/format";

const isPending = (allocation) => allocation.exceptionStatus === "Pending" || allocation.status === "PendingException";
const isClosed = (status) => ["Settled", "Closed", "Cancelled"].includes(status);

// The event's own resource list (M-04 tab, outside M-21's resource-first calendar): everything allocated to this event, with
// add, edit and release. The allocation dialog is locked to the event and shows the same list to avoid a duplicate row.
export default function ProjectResources() {
  const { project } = useProject();
  const dispatch = useDispatch();
  const { busy, run } = useAction();
  const allocations = useAsync(() => resourceService.eventAllocations(project.id), [project.id]);
  const resources = useAsync(() => resourceService.listResources(), []);
  const [editing, setEditing] = useState(null);
  const [conflict, setConflict] = useState(null);
  const [releasing, setReleasing] = useState(null);
  const rows = allocations.data ?? [];
  const pending = rows.filter(isPending).length;
  const approved = rows.filter((allocation) => allocation.status === "Exception Approved").length;
  const canAllocate = !isClosed(project.status);
  const services = [...new Set((project.specification ?? []).map((line) => line.category).filter(Boolean))];

  const openAdd = () => { setConflict(null); setEditing({ projectCode: project.id }); };
  const openEdit = (allocation) => { setConflict(null); setEditing({ ...allocation }); };
  const reload = () => { allocations.reload(); dispatch(loadProject(project.id)); };
  const save = async (body) => {
    const result = await run(() => (editing.allocationId ? resourceService.update(editing.allocationId, body) : resourceService.allocate(body)));
    if (!result) return;
    if (result.existing) {
      if (isPending(result.existing)) { setConflict(result); return; }
      openEdit(result.existing);
      return;
    }
    if (!result.allocation) { setConflict(result); return; }
    setEditing(null);
    reload();
  };
  const requestException = async (body) => {
    const result = await run(() => resourceService.requestException(body));
    if (result?.existing) {
      if (isPending(result.existing)) { dispatch(notify({ message: result.message, severity: "warning" })); return; }
      openEdit(result.existing);
      return;
    }
    if (result?.allocation) {
      dispatch(notify({ message: "Đã gửi yêu cầu ngoại lệ tới Admin." }));
      setEditing(null);
      reload();
    }
  };
  const release = async () => {
    if (await run(() => resourceService.release(releasing.allocationId), "Đã giải phóng tài nguyên.")) {
      setReleasing(null);
      reload();
    }
  };

  return (
    <>
      <Card sx={{ mb: 2 }}>
        <CardContent>
          <Stack direction={{ xs: "column", sm: "row" }} spacing={2} sx={{ justifyContent: "space-between", alignItems: { sm: "flex-start" } }}>
            <Box>
              <Typography variant="h6">Tài nguyên &amp; nhân sự</Typography>
              <Typography variant="body2" color="text.secondary">
                {dateVi(project.eventDate)} · Ca {slotText(project.slot)}{project.slotTime ? ` (${project.slotTime})` : ""} · {project.hall}
              </Typography>
              {services.length > 0 && (
                <Stack direction="row" spacing={0.5} sx={{ mt: 1, flexWrap: "wrap", gap: 0.5 }}>
                  {services.map((service) => <Chip key={service} size="small" variant="outlined" label={service} />)}
                </Stack>
              )}
              <Stack direction="row" spacing={2} sx={{ mt: 1.5, flexWrap: "wrap", gap: 1 }}>
                <Typography variant="body2" color="text.secondary">Tổng: <strong>{rows.length}</strong></Typography>
                <Typography variant="body2" color="text.secondary">Đã giữ: <strong>{rows.length - pending}</strong></Typography>
                <Typography variant="body2" color="text.secondary">Chờ Admin: <strong>{pending}</strong></Typography>
                <Typography variant="body2" color="text.secondary">Ngoại lệ đã duyệt: <strong>{approved}</strong></Typography>
              </Stack>
            </Box>
            {canAllocate && (
              <Button variant="contained" startIcon={<AddIcon />} onClick={openAdd} disabled={resources.loading || !resources.data}>
                Phân bổ tài nguyên
              </Button>
            )}
          </Stack>
        </CardContent>
      </Card>
      {resources.error && <Alert severity="error" sx={{ mb: 2 }}>{resources.error}</Alert>}
      <DataState loading={allocations.loading} error={allocations.error} onRetry={() => allocations.reload()}>
        {rows.length === 0 ? (
          <Card>
            <CardContent>
              <Typography color="text.secondary">Sự kiện chưa được phân bổ tài nguyên.</Typography>
              {canAllocate && (
                <Button sx={{ mt: 1 }} variant="outlined" startIcon={<AddIcon />} onClick={openAdd} disabled={resources.loading || !resources.data}>
                  Phân bổ ngay
                </Button>
              )}
            </CardContent>
          </Card>
        ) : (
          <Card>
            <TableContainer>
              <Table size="small" id="event-resource-table">
                <TableHead>
                  <TableRow>
                    <TableCell>Tài nguyên</TableCell>
                    <TableCell align="center">Số lượng</TableCell>
                    <TableCell align="center">Trạng thái</TableCell>
                    <TableCell />
                  </TableRow>
                </TableHead>
                <TableBody>
                  {rows.map((allocation) => (
                    <TableRow key={allocation.allocationId} hover>
                      <TableCell>
                        <Typography variant="body2" fontWeight={600}>{allocation.resourceType} · {allocation.resourceName}</Typography>
                        <Typography variant="caption" color="text.secondary">{allocation.hall}</Typography>
                      </TableCell>
                      <TableCell align="center">{allocation.quantity}</TableCell>
                      <TableCell align="center">
                        <StatusChip kind="allocation" status={isPending(allocation) ? "PendingException" : allocation.status} />
                        {allocation.exceptionStatus && allocation.exceptionStatus !== "Pending" && (
                          <Typography variant="caption" color="text.secondary" component="p">Ngoại lệ: {allocation.exceptionStatus}</Typography>
                        )}
                      </TableCell>
                      <TableCell align="right">
                        {isPending(allocation) && (
                          <Button size="small" component={RouterLink} to={PATHS.manager.conflict(allocation.allocationId)}>Xung đột</Button>
                        )}
                        {!isPending(allocation) && canAllocate && (
                          <Button size="small" disabled={!resources.data} onClick={() => openEdit(allocation)}>Sửa</Button>
                        )}
                        <Button size="small" color="error" onClick={() => setReleasing(allocation)}>Giải phóng</Button>
                      </TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </TableContainer>
          </Card>
        )}
      </DataState>
      <AllocationDialog open={!!editing} resources={resources.data ?? []} projects={[project]} initial={editing} conflict={conflict}
        lockProject existingAllocations={allocations.data} onEditExisting={openEdit}
        busy={busy} onClose={() => setEditing(null)} onSave={save} onRequestException={requestException} />
      <TextDialog open={!!releasing} title="Giải phóng tài nguyên" busy={busy} confirmText="Giải phóng" color="error"
        description={releasing && `${releasing.resourceName} của ${project.id} sẽ được trả lại.`}
        onClose={() => setReleasing(null)} onConfirm={release} />
    </>
  );
}
