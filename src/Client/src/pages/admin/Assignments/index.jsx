import { useState } from "react";
import { Link as RouterLink } from "react-router-dom";
import { Button, Card, Chip, Link, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, Typography } from "@mui/material";
import PageHeader from "../../../components/PageHeader";
import DataState from "../../../components/DataState";
import HandoverDialog from "../../../components/HandoverDialog";
import { useAsync } from "../../../hooks/useAsync";
import { useAction } from "../../../hooks/useAction";
import { usePaymentEvents } from "../../../hooks/usePaymentEvents";
import useOfficePaths, { useIsAccountant } from "../../../hooks/useOfficePaths";
import { adminService } from "../../../services/adminService";
import { projectService } from "../../../services/projectService";
import { dateTimeVi, dateVi } from "../../../utils/format";

const STATE = {
  Waiting: { label: "Đang chờ nhận", color: "info" },
  Refused: { label: "Đã từ chối", color: "error" },
  Expired: { label: "Quá 24 giờ", color: "warning" },
  Unassigned: { label: "Chưa có người", color: "warning" },
};

// Events no Manager has accepted yet (payment flow step 5): the Accountant gives a refused or overdue event to another Manager;
// the Admin only reads. Refreshed on payment events, since a new event appears when a deposit is paid.
export default function Assignments() {
  const paths = useOfficePaths();
  const canAct = useIsAccountant();
  const { data, loading, error, reload } = useAsync(() => adminService.getAwaitingAssignments());
  usePaymentEvents(() => reload({ silent: true }));
  const { busy, run } = useAction();
  const [target, setTarget] = useState(null);

  const reassign = async (managerId, note) => {
    const ok = await run(() => projectService.reassignManager(target.projectCode, managerId, note || null), "Đã giao cho quản lý mới, chờ người đó nhận.");
    if (!ok) return;
    setTarget(null);
    reload({ silent: true });
  };

  return (
    <>
      <PageHeader title="Phân công quản lý"
        subtitle="Sự kiện đã cọc nhưng chưa có quản lý nhận phụ trách. Quản lý có 24 giờ để nhận; từ chối hoặc quá hạn thì giao cho người khác." />
      <DataState loading={loading} error={error} onRetry={reload} empty={data?.length === 0} emptyText="Mọi sự kiện đều đã có quản lý nhận.">
        {data && data.length > 0 && (
          <Card>
            <TableContainer>
              <Table size="small" id="awaitingAssignments">
                <TableHead>
                  <TableRow>
                    <TableCell>Sự kiện</TableCell><TableCell>Khách</TableCell><TableCell>Sảnh · ngày cưới</TableCell><TableCell>Quản lý được giao</TableCell>
                    <TableCell>Tình trạng</TableCell><TableCell>Hạn / ghi chú</TableCell>{canAct && <TableCell />}
                  </TableRow>
                </TableHead>
                <TableBody>
                  {data.map((r) => {
                    const state = STATE[r.state] ?? { label: r.state, color: "default" };
                    return (
                      <TableRow key={r.projectCode} data-awaiting={r.projectCode}>
                        <TableCell><Link component={RouterLink} to={paths.project(r.projectCode)}>{r.projectCode}</Link></TableCell>
                        <TableCell>{r.customerName}</TableCell>
                        <TableCell>{r.hallName} · {dateVi(r.eventDate)}</TableCell>
                        <TableCell>{r.managerName}</TableCell>
                        <TableCell><Chip size="small" label={state.label} color={state.color} data-field="assignmentState" /></TableCell>
                        <TableCell>
                          {r.dueAt && <Typography variant="body2" sx={{ whiteSpace: "nowrap" }}>Hạn {dateTimeVi(r.dueAt)}</Typography>}
                          {r.lastNote && <Typography variant="body2" color="text.secondary">{r.lastNote}</Typography>}
                        </TableCell>
                        {canAct && (
                          <TableCell align="right">
                            <Button size="small" variant={r.state === "Waiting" ? "text" : "contained"} data-action="reassign" onClick={() => setTarget(r)}>Giao người khác</Button>
                          </TableCell>
                        )}
                      </TableRow>
                    );
                  })}
                </TableBody>
              </Table>
            </TableContainer>
          </Card>
        )}
      </DataState>
      {target && (
        <HandoverDialog open busy={busy} projectCode={target.projectCode} excludeId={target.state === "Waiting" ? null : target.managerId}
          title={`Giao ${target.projectCode} cho quản lý khác`} description="Người được giao có 24 giờ để nhận. Yêu cầu đang chờ (nếu có) sẽ bị hủy."
          reasonLabel="Ghi chú cho quản lý (không bắt buộc)" confirmText="Giao" onClose={() => setTarget(null)} onConfirm={reassign} />
      )}
    </>
  );
}
