import { useState } from "react";
import { useDispatch } from "react-redux";
import { Button, Card } from "@mui/material";
import AddIcon from "@mui/icons-material/Add";
import PageHeader from "../../../components/PageHeader";
import DataState from "../../../components/DataState";
import TextDialog from "../../../components/TextDialog";
import ResourceTable from "./components/ResourceTable";
import ResourceDialog from "./components/ResourceDialog";
import { useAsync } from "../../../hooks/useAsync";
import { useAction } from "../../../hooks/useAction";
import { useIsAccountant } from "../../../hooks/useOfficePaths";
import { resourceCatalogService } from "../../../services/operationsService";
import { notify } from "../../../store/notifySlice";
import { errorMessage } from "../../../utils/format";

const STATUS_TITLE = { Maintenance: "Chuyển sang bảo trì", Active: "Dùng lại", Retired: "Loại bỏ tài nguyên" };

// RESOURCE-STATUS (outside the SRS): CRUD of the shared equipment pool used by M-21 (lịch tài nguyên). Status change keeps an optional note.
// Read-only for the Accountant (ACC-POLICIES-SUPPLIERS-ACCESS follow-up): only the Admin edits.
export default function Resources() {
  const dispatch = useDispatch();
  const readOnly = useIsAccountant();
  const { data, loading, error, reload, setData } = useAsync(() => resourceCatalogService.list());
  const [editing, setEditing] = useState(undefined);
  const [changingStatus, setChangingStatus] = useState(null); // { resource, status }
  const { busy, run } = useAction();

  const replace = (saved) => setData((items) => (items ?? []).some((i) => i.resourceId === saved.resourceId)
    ? items.map((i) => (i.resourceId === saved.resourceId ? saved : i)) : [...(items ?? []), saved]);

  const save = async (form) => {
    try {
      const saved = editing?.resourceId
        ? await resourceCatalogService.update(editing.resourceId, form)
        : await resourceCatalogService.create(form);
      replace(saved);
      dispatch(notify(editing ? `Đã cập nhật ${saved.name}.` : `Đã thêm ${saved.name}.`));
      setEditing(undefined);
      return null;
    } catch (e) {
      return errorMessage(e);
    }
  };

  const confirmStatus = async (note) => {
    const { resource, status } = changingStatus;
    const saved = await run(() => resourceCatalogService.setStatus(resource.resourceId, status, note), `Đã đổi trạng thái ${resource.name}.`);
    if (saved) replace(saved);
    setChangingStatus(null);
  };

  return (
    <>
      <PageHeader code="RESOURCE-STATUS" title="Quản lý tài nguyên" subtitle="Thiết bị dùng chung cho mọi sảnh (máy chiếu, ghế, loa…): tổng số lượng và trạng thái. Việc phân bổ cho từng sự kiện làm ở Lịch tài nguyên."
        actions={!readOnly && <Button id="addResource" variant="contained" startIcon={<AddIcon />} onClick={() => setEditing(null)}>Thêm tài nguyên</Button>} />
      <Card>
        <DataState loading={loading} error={error} onRetry={reload}>
          {data && <ResourceTable items={data} busy={busy} readOnly={readOnly} onEdit={setEditing} onStatus={(r, status) => setChangingStatus({ resource: r, status })} />}
        </DataState>
      </Card>
      {!readOnly && <ResourceDialog open={editing !== undefined} initial={editing} onClose={() => setEditing(undefined)} onSave={save} />}
      {!readOnly && (
        <TextDialog open={!!changingStatus} title={changingStatus ? STATUS_TITLE[changingStatus.status] : ""} busy={busy}
          confirmText="Xác nhận" color={changingStatus?.status === "Retired" ? "error" : "primary"} label="Ghi chú (không bắt buộc)" maxLength={300}
          description={changingStatus && `${changingStatus.resource.name}: các lượt phân bổ đã có vẫn giữ, chỉ không nhận lượt phân bổ mới khi không ở trạng thái Đang dùng.`}
          onClose={() => setChangingStatus(null)} onConfirm={confirmStatus} />
      )}
    </>
  );
}
