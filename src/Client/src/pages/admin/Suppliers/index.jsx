import { useState } from "react";
import { useDispatch } from "react-redux";
import { Button, Card } from "@mui/material";
import AddIcon from "@mui/icons-material/Add";
import PageHeader from "../../../components/PageHeader";
import DataState from "../../../components/DataState";
import TextDialog from "../../../components/TextDialog";
import SupplierTable from "./components/SupplierTable";
import SupplierDialog from "./components/SupplierDialog";
import { useAsync } from "../../../hooks/useAsync";
import { useAction } from "../../../hooks/useAction";
import { useIsAccountant } from "../../../hooks/useOfficePaths";
import { supplierCatalogService } from "../../../services/supplierService";
import { notify } from "../../../store/notifySlice";
import { errorMessage } from "../../../utils/format";

// SUPPLIER-PAYMENT (outside the SRS): danh mục nhà cung cấp dùng chung giữa các sự kiện (tên, SĐT, loại dịch vụ, trạng thái).
// Chi phí trả nhà cung cấp theo từng sự kiện ghi ở tab "Nhà cung cấp" của sự kiện (Manager tạo, Kế toán/Admin xác nhận).
// Read-only for the Accountant (ACC-POLICIES-SUPPLIERS-ACCESS): only the Admin edits.
export default function Suppliers() {
  const dispatch = useDispatch();
  const readOnly = useIsAccountant();
  const { data, loading, error, reload, setData } = useAsync(() => supplierCatalogService.list());
  const [editing, setEditing] = useState(undefined);
  const [changingStatus, setChangingStatus] = useState(null); // { supplier, status }
  const { busy, run } = useAction();

  const replace = (saved) => setData((items) => (items ?? []).some((i) => i.id === saved.id)
    ? items.map((i) => (i.id === saved.id ? saved : i)) : [...(items ?? []), saved]);

  const save = async (form) => {
    try {
      const saved = editing?.id
        ? await supplierCatalogService.update(editing.id, form)
        : await supplierCatalogService.create(form);
      replace(saved);
      dispatch(notify(editing ? `Đã cập nhật ${saved.name}.` : `Đã thêm ${saved.name}.`));
      setEditing(undefined);
      return null;
    } catch (e) {
      return errorMessage(e);
    }
  };

  const confirmStatus = async () => {
    const { supplier, status } = changingStatus;
    const saved = await run(() => supplierCatalogService.setStatus(supplier.id, status), `Đã đổi trạng thái ${supplier.name}.`);
    if (saved) replace(saved);
    setChangingStatus(null);
  };

  return (
    <>
      <PageHeader code="SUPPLIER-PAYMENT" title="Danh mục nhà cung cấp"
        subtitle="Nhà cung cấp dịch vụ bên ngoài (hoa, in ấn, âm thanh…), dùng lại giữa các sự kiện. Chi phí trả cho từng sự kiện ghi ở tab Nhà cung cấp của sự kiện."
        actions={!readOnly && <Button id="addSupplier" variant="contained" startIcon={<AddIcon />} onClick={() => setEditing(null)}>Thêm nhà cung cấp</Button>} />
      <Card>
        <DataState loading={loading} error={error} onRetry={reload}>
          {data && <SupplierTable items={data} busy={busy} readOnly={readOnly} onEdit={setEditing} onStatus={(s, status) => setChangingStatus({ supplier: s, status })} />}
        </DataState>
      </Card>
      {!readOnly && <SupplierDialog open={editing !== undefined} initial={editing} onClose={() => setEditing(undefined)} onSave={save} />}
      {!readOnly && (
        <TextDialog open={!!changingStatus} title={changingStatus?.status === "Inactive" ? "Ngừng hoạt động" : "Hoạt động lại"} busy={busy}
          confirmText="Xác nhận" color={changingStatus?.status === "Inactive" ? "error" : "primary"} label=""
          description={changingStatus && `${changingStatus.supplier.name}: nhà cung cấp ngừng hoạt động sẽ không chọn được khi ghi chi phí mới; các khoản chi đã có vẫn giữ.`}
          onClose={() => setChangingStatus(null)} onConfirm={confirmStatus} />
      )}
    </>
  );
}
