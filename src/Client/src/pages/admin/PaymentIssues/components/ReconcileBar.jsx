import { useDispatch } from "react-redux";
import { Alert, Button } from "@mui/material";
import SyncIcon from "@mui/icons-material/Sync";
import { useAsync } from "../../../../hooks/useAsync";
import { useAction } from "../../../../hooks/useAction";
import { adminService } from "../../../../services/adminService";
import { notify } from "../../../../store/notifySlice";
import { dateTimeVi } from "../../../../utils/format";

// SePay reconciliation (payment flow step 3): runs every hour; the Accountant can run it now. Shows the last run from the payment log.
// `onDone` reloads the issue list, since a missed transfer may open an issue or pay a request.
export default function ReconcileBar({ canAct, onDone }) {
  const { data, reload } = useAsync(() => adminService.getReconcileStatus());
  const { busy, run } = useAction();
  const dispatch = useDispatch();
  const last = data?.lastRun;
  const reconcile = async () => {
    const result = await run(() => adminService.reconcileNow());
    if (!result) return;
    dispatch(notify({ message: result.message, severity: result.error ? "warning" : "success" }));
    reload({ silent: true });
    onDone?.();
  };
  return (
    <Alert id="reconcileBar" severity={last?.message?.includes("không chạy được") ? "warning" : "info"} sx={{ mb: 2 }}
      action={canAct && <Button id="reconcileNow" color="inherit" size="small" startIcon={<SyncIcon />} disabled={busy} onClick={reconcile}>Đối soát ngay</Button>}>
      <span id="lastReconcile">
        {last ? `Lần đối soát SePay gần nhất: ${dateTimeVi(last.at)}. ${last.message}.` : "Chưa có lần đối soát SePay nào."}
      </span>{" "}
      Hệ thống tự đối soát mỗi giờ với 48 giờ gần nhất để tìm khoản tiền webhook bỏ sót.
    </Alert>
  );
}
