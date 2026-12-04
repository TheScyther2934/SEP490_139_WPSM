import { useSearchParams } from "react-router-dom";
import PageHeader from "../../../components/PageHeader";
import PaymentLogTable from "./components/PaymentLogTable";

const KEYS = ["search", "action", "from", "to"];

// Payment log (accountant and Super Admin): every payment step, append-only. Filters stay on the URL.
export default function PaymentLogs() {
  const [params, setParams] = useSearchParams();
  const initial = Object.fromEntries(KEYS.map((k) => [k, params.get(k) || ""]));
  return (
    <>
      <PageHeader title="Nhật ký thanh toán"
        subtitle="Mọi bước của tiền: tạo phiếu, mã QR, khách chuyển khoản, SePay báo về, khớp phiếu, hoàn tiền, đổi tài khoản nhận. Không sửa, không xóa được." />
      <PaymentLogTable initial={initial}
        onFiltersChange={(next) => setParams(Object.fromEntries(Object.entries(next).filter(([, v]) => v)), { replace: true })} />
    </>
  );
}
