import { Alert } from "@mui/material";
import PageHeader from "../../../components/PageHeader";
import AddonStart from "./components/AddonStart";

// The Manager only creates addon contracts for events he operates. New events are signed by the accountant (Hợp đồng in the accountant's
// menu): contract draft, deposit request, deposit paid, then the event appears in the Manager's list. The form sections in components/
// are reused by the accountant's contract editor.
export default function CreateProject() {
  return (
    <>
      <PageHeader title="Hợp đồng phát sinh" subtitle="Tạo hợp đồng phát sinh cho sự kiện đã chốt mà bạn điều hành." />
      <Alert severity="info" sx={{ mb: 2 }}>
        Sự kiện mới do Kế toán lập hợp đồng và thu cọc. Khi khách đã cọc, sự kiện được giao cho bạn và hiện trong danh sách sự kiện.
      </Alert>
      <AddonStart />
    </>
  );
}
