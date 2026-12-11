import { useState } from "react";
import { useDispatch } from "react-redux";
import { Alert, Button, Card, CardContent, Stack, Typography } from "@mui/material";
import TaskAltIcon from "@mui/icons-material/TaskAlt";
import TextDialog from "../../../../components/TextDialog";
import { useAsync } from "../../../../hooks/useAsync";
import { projectService } from "../../../../services/projectService";
import { notify } from "../../../../store/notifySlice";
import { dateTimeVi, dateVi, errorMessage, money } from "../../../../utils/format";

// The settlement request (phiếu tất toán MSKTT) of the event, seen by the Manager. The Manager in charge reports the event operated; the
// Accountant approves (then the customer gets it with the QR) or returns it; the customer pays by transfer or in cash to the Accountant.
// The Manager no longer records money.
export default function SettlementRequestCard({ projectCode, summary, pendingAddons = 0, onChanged }) {
  const dispatch = useDispatch();
  const { data: request, reload } = useAsync(() => projectService.getSettlementRequest(projectCode), [projectCode]);
  const [open, setOpen] = useState(false);
  const [busy, setBusy] = useState(false);

  const report = async (note) => {
    setBusy(true);
    try {
      const result = await projectService.reportOperationsDone(projectCode, note || null);
      dispatch(notify({ message: result.message, severity: "success" }));
      setOpen(false);
      reload();
      onChanged?.();
    } catch (err) {
      dispatch(notify({ message: errorMessage(err), severity: "error" }));
    } finally {
      setBusy(false);
    }
  };

  const status = request?.status;
  const canReport = !summary?.isSettled && summary?.isEventCompleted && (!request || status === "Cancelled") && pendingAddons === 0;

  return (
    <Card id="settlementRequest" data-status={status ?? "None"} sx={{ mb: 3 }}>
      <CardContent>
        <Stack direction={{ xs: "column", sm: "row" }} spacing={2} sx={{ alignItems: { sm: "center" }, justifyContent: "space-between" }}>
          <div>
            <Typography variant="h6" sx={{ fontWeight: 600 }}>Phiếu tất toán</Typography>
            {!request && !summary?.isSettled && (
              <Typography variant="body2" color="text.secondary">
                {summary?.isEventCompleted
                  ? "Khi đã điều hành xong và mọi thứ đã chốt, bấm Báo đã điều hành xong. Sau đó không thêm phát sinh được nữa; kế toán duyệt rồi gửi phiếu cho khách."
                  : `Báo đã điều hành xong từ ngày tổ chức (${dateVi(summary?.eventDate)}).`}
              </Typography>
            )}
            {status === "Draft" && (
              <Typography variant="body2" data-field="settlementStatus">
                Đã báo điều hành xong lúc {dateTimeVi(request.createdAt)}. Phiếu <strong>{request.code}</strong> {money(request.amount)} đang chờ kế toán duyệt.
              </Typography>
            )}
            {status === "Issued" && (
              <Typography variant="body2" data-field="settlementStatus">
                Kế toán đã gửi phiếu <strong>{request.code}</strong> {money(request.amount)} cho khách{request.dueDate ? `, hạn ${dateVi(request.dueDate)}` : ""}.
                Khách chuyển khoản với nội dung {request.code} hoặc trả tiền mặt cho kế toán.
              </Typography>
            )}
            {status === "Paid" && (
              <Typography variant="body2" color="success.main" data-field="settlementStatus">
                Khách đã tất toán {money(request.amount)} ({request.paidMethod === "Cash" ? "tiền mặt" : "chuyển khoản"}) lúc {dateTimeVi(request.paidAt)}.
              </Typography>
            )}
          </div>
          {canReport && (
            <Button id="reportOperationsDone" variant="contained" startIcon={<TaskAltIcon />} onClick={() => setOpen(true)} sx={{ flexShrink: 0 }}>
              Báo đã điều hành xong
            </Button>
          )}
        </Stack>
        {status === "Cancelled" && (
          <Alert severity="warning" sx={{ mt: 2 }} data-field="settlementReturned">
            Phiếu {request.code} bị trả lại. {request.cancelReason}. Sửa xong hãy báo điều hành xong lại.
          </Alert>
        )}
        {pendingAddons > 0 && summary?.isEventCompleted && (!request || status === "Cancelled") && (
          <Alert severity="warning" sx={{ mt: 2 }} data-field="pendingAddons">
            Còn {pendingAddons} phát sinh chưa được khách xác nhận. Hãy xử lý (khách xác nhận hoặc hủy) trước khi báo đã điều hành xong.
          </Alert>
        )}
      </CardContent>
      <TextDialog open={open} busy={busy} title="Báo đã điều hành xong sự kiện"
        description={`Hệ thống lập phiếu tất toán cho số còn phải thu ${money(summary?.outstandingBalance)} và gửi kế toán duyệt. Sau bước này không thêm hợp đồng phát sinh được nữa.`}
        label="Ghi chú cho kế toán (không bắt buộc)" confirmText="Báo đã điều hành xong" onClose={() => setOpen(false)} onConfirm={report} />
    </Card>
  );
}
