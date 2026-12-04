import { Alert, Stack } from "@mui/material";
import { useDispatch } from "react-redux";
import PageHeader from "../../../components/PageHeader";
import DataState from "../../../components/DataState";
import { useAsync } from "../../../hooks/useAsync";
import { useAction } from "../../../hooks/useAction";
import { usePaymentEvents } from "../../../hooks/usePaymentEvents";
import { customerService } from "../../../services/customerService";
import { fileService } from "../../../services/fileService";
import { loadCustomerProject } from "../../../store/customerSlice";
import { notify } from "../../../store/notifySlice";
import PendingContractCard from "./components/PendingContractCard";

// Contracts signed at the counter whose deposit the customer transfers from home: QR, code, deadline; updated live when the money
// arrives (SignalR, no polling), and kept after a cancellation so the customer knows and can call the centre.
export default function PendingContracts() {
  const { data, loading, error, reload } = useAsync(() => customerService.getContracts());
  const { run } = useAction();
  const dispatch = useDispatch();
  usePaymentEvents((change) => {
    reload({ silent: true });
    if (change.reconnected) return;
    // The event now exists: the layout header and the other customer pages read it from the store.
    if (change.status === "Converted") dispatch(loadCustomerProject());
    if (change.message) dispatch(notify({ message: change.message, severity: "success" }));
  });
  const openFile = (fileId) => run(async () => { const link = await fileService.getSignedUrl(fileId); window.open(link.url, "_blank", "noopener"); return link; });

  return (
    <>
      <PageHeader title="Hợp đồng chờ đặt cọc" subtitle="Hợp đồng đã ký tại quầy, bạn chuyển khoản tiền cọc từ nhà." />
      <DataState loading={loading} error={error} onRetry={reload}>
        {data && (data.length === 0
          ? <Alert severity="info">Bạn không có hợp đồng nào đang chờ đặt cọc.</Alert>
          : <Stack spacing={2}>{data.map((c) => <PendingContractCard key={c.id} contract={c} onOpenFile={openFile} />)}</Stack>)}
      </DataState>
    </>
  );
}
