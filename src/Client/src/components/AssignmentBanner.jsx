import { useState } from "react";
import { Alert, Button, Stack } from "@mui/material";
import HandoverDialog from "./HandoverDialog";
import TextDialog from "./TextDialog";
import { useAsync } from "../hooks/useAsync";
import { useAction } from "../hooks/useAction";
import { projectService } from "../services/projectService";
import { dateTimeVi } from "../utils/format";

// Who runs this event: the invited Manager accepts or refuses within 24 hours, the Manager in charge can hand it over,
// and co-operators only see it. `onChanged` reloads the event header after the Manager in charge changes.
export default function AssignmentBanner({ projectCode, onChanged }) {
  const { data, reload } = useAsync(() => projectService.getAssignment(projectCode), [projectCode]);
  const { busy, run } = useAction();
  const [dialog, setDialog] = useState(null);
  if (!data) return null;

  const pending = data.pending;
  const done = async (ok) => {
    if (!ok) return;
    setDialog(null);
    await reload({ silent: true });
    onChanged?.();
  };
  const accept = async () => done(await run(() => projectService.acceptAssignment(projectCode), "Đã nhận phụ trách sự kiện."));
  const refuse = async (reason) => done(await run(() => projectService.refuseAssignment(projectCode, reason), "Đã từ chối, kế toán sẽ chọn quản lý khác."));
  const handover = async (managerId, reason) =>
    done(await run(() => projectService.requestHandover(projectCode, managerId, reason), "Đã gửi yêu cầu bàn giao."));
  const cancel = async () => done(await run(() => projectService.cancelHandover(projectCode), "Đã rút yêu cầu bàn giao."));

  const blocks = [];
  if (data.canAnswer && pending) {
    const what = pending.kind === "Handover"
      ? `${pending.fromManagerName ?? "Quản lý hiện tại"} muốn bàn giao sự kiện cho bạn.`
      : "Kế toán đã giao sự kiện này cho bạn.";
    blocks.push(
      <Alert key="answer" id="assignmentRequest" severity="warning"
        action={(
          <Stack direction="row" spacing={1}>
            <Button id="acceptAssignment" color="inherit" variant="outlined" size="small" disabled={busy} onClick={accept}>Nhận</Button>
            <Button id="refuseAssignment" color="inherit" size="small" disabled={busy} onClick={() => setDialog("refuse")}>Từ chối</Button>
          </Stack>
        )}>
        {what} Trả lời trước {dateTimeVi(pending.dueAt)}; quá hạn kế toán sẽ chọn người khác.
        {pending.note ? ` Ghi chú: ${pending.note}` : ""}
      </Alert>,
    );
  } else if (!data.accepted) {
    blocks.push(
      <Alert key="waiting" id="assignmentWaiting" severity="info">
        {pending
          ? `Đang chờ ${pending.managerName} nhận phụ trách (hạn ${dateTimeVi(pending.dueAt)}). Trước khi có người nhận, sự kiện chỉ xem được.`
          : "Chưa có quản lý nhận phụ trách; kế toán đang chọn người khác. Sự kiện chỉ xem được."}
      </Alert>,
    );
  } else if (data.isCoOperator) {
    blocks.push(
      <Alert key="co" id="coOperatorNotice" severity="info">
        Bạn là người đồng điều hành: chỉ xem. Người phụ trách là {data.managerName}.
      </Alert>,
    );
  }

  if (data.canCancelHandover && pending) {
    blocks.push(
      <Alert key="handover" id="pendingHandover" severity="info"
        action={<Button id="cancelHandover" color="inherit" size="small" disabled={busy} onClick={cancel}>Rút yêu cầu</Button>}>
        Đang chờ {pending.managerName} nhận bàn giao (hạn {dateTimeVi(pending.dueAt)}).
      </Alert>,
    );
  } else if (data.canHandOver) {
    blocks.push(
      <Stack key="hand" direction="row" sx={{ justifyContent: "flex-end" }}>
        <Button id="handover" size="small" onClick={() => setDialog("handover")}>Bàn giao cho quản lý khác</Button>
      </Stack>,
    );
  }

  return (
    <Stack spacing={1} sx={{ mb: 2 }}>
      {blocks}
      <TextDialog open={dialog === "refuse"} title="Từ chối phụ trách sự kiện" label="Lý do" required busy={busy} color="error"
        description="Kế toán sẽ thấy lý do và chọn quản lý khác." confirmText="Từ chối" onClose={() => setDialog(null)} onConfirm={refuse} />
      <HandoverDialog open={dialog === "handover"} busy={busy} projectCode={projectCode} excludeId={data.managerId}
        title="Bàn giao sự kiện" description="Người nhận phải đồng ý trong 24 giờ; trước đó bạn vẫn là người phụ trách."
        reasonLabel="Lý do bàn giao" reasonRequired confirmText="Gửi yêu cầu" onClose={() => setDialog(null)} onConfirm={handover} />
    </Stack>
  );
}
