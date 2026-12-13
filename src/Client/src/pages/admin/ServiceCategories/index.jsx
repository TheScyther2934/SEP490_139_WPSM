import { useState } from "react";
import { useDispatch } from "react-redux";
import { Link as RouterLink } from "react-router-dom";
import { Box, Button, Card, Stack } from "@mui/material";
import AddIcon from "@mui/icons-material/Add";
import PageHeader from "../../../components/PageHeader";
import DataState from "../../../components/DataState";
import CategoryTable from "./components/CategoryTable";
import CategoryDialog from "./components/CategoryDialog";
import { useAsync } from "../../../hooks/useAsync";
import { adminService } from "../../../services/adminService";
import { notify } from "../../../store/notifySlice";
import useOfficePaths, { useIsAccountant } from "../../../hooks/useOfficePaths";
import { errorMessage } from "../../../utils/format";

// A-22 (outside the SRS): categories of the service catalog. Codes are English and never change (services store them);
// names, order and the on/off switch can be changed. "Sảnh" is a system category.
// Read-only for the Accountant (ACC-POLICIES-SUPPLIERS-ACCESS follow-up): only the Admin edits; the "coordination task
// rules" link stays Admin-only (that screen itself is not open to the Accountant).
export default function ServiceCategories() {
  const dispatch = useDispatch();
  const office = useOfficePaths();
  const readOnly = useIsAccountant();
  const { data, loading, error, reload } = useAsync(() => adminService.getServiceCategories());
  const [editing, setEditing] = useState(undefined);

  const save = async (form) => {
    try {
      const saved = editing ? await adminService.updateServiceCategory(editing.code, form) : await adminService.createServiceCategory(form);
      dispatch(notify(editing ? `Đã cập nhật danh mục ${saved.name}.` : `Đã thêm danh mục ${saved.name}.`));
      setEditing(undefined);
      reload({ silent: true });
      return null;
    } catch (e) {
      return errorMessage(e);
    }
  };

  return (
    <>
      <PageHeader code="A-22" title="Danh mục dịch vụ" subtitle="Nhóm các dịch vụ trong Bảng dịch vụ (ẩm thực, trang trí…). Danh mục ngừng dùng không còn để chọn cho dịch vụ mới." />
      <Card>
        <Stack direction="row" spacing={1} sx={{ p: 2, borderBottom: 1, borderColor: "divider", alignItems: "center" }}>
          <Button component={RouterLink} to={office.catalog}>← Bảng dịch vụ</Button>
          {!readOnly && <Button component={RouterLink} to={office.coordinationTaskRules}>Quy tắc sinh nhiệm vụ điều phối</Button>}
          <Box sx={{ flex: 1 }} />
          {!readOnly && <Button id="addCategory" variant="contained" startIcon={<AddIcon />} onClick={() => setEditing(null)} sx={{ px: 3, py: 1 }}>Thêm danh mục</Button>}
        </Stack>
        <DataState loading={loading} error={error} onRetry={reload}>
          {data && <CategoryTable items={data} readOnly={readOnly} onEdit={setEditing} />}
        </DataState>
      </Card>
      {!readOnly && <CategoryDialog open={editing !== undefined} initial={editing} nextOrder={(data?.length ?? 0) + 1} onClose={() => setEditing(undefined)} onSave={save} />}
    </>
  );
}
