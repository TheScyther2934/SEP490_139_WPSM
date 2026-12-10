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
import { PATHS } from "../../../routes/paths";
import { errorMessage } from "../../../utils/format";

// A-22 (outside the SRS): categories of the service catalog. Codes are English and never change (services store them);
// names, order and the on/off switch can be changed. "Sảnh" is a system category.
export default function ServiceCategories() {
  const dispatch = useDispatch();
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
          <Button component={RouterLink} to={PATHS.admin.catalog}>← Bảng dịch vụ</Button>
          <Button component={RouterLink} to={PATHS.admin.coordinationTaskRules}>Quy tắc sinh nhiệm vụ điều phối</Button>
          <Box sx={{ flex: 1 }} />
          <Button id="addCategory" variant="contained" startIcon={<AddIcon />} onClick={() => setEditing(null)} sx={{ px: 3, py: 1 }}>Thêm danh mục</Button>
        </Stack>
        <DataState loading={loading} error={error} onRetry={reload}>
          {data && <CategoryTable items={data} onEdit={setEditing} />}
        </DataState>
      </Card>
      <CategoryDialog open={editing !== undefined} initial={editing} nextOrder={(data?.length ?? 0) + 1} onClose={() => setEditing(undefined)} onSave={save} />
    </>
  );
}
