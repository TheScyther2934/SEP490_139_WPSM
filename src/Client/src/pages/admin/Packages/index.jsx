import { useState } from "react";
import { useDispatch } from "react-redux";
import { Link as RouterLink } from "react-router-dom";
import { Box, Button, Card, Stack } from "@mui/material";
import AddIcon from "@mui/icons-material/Add";
import PageHeader from "../../../components/PageHeader";
import DataState from "../../../components/DataState";
import PackageTable from "./components/PackageTable";
import PackageDialog from "./components/PackageDialog";
import { useAsync } from "../../../hooks/useAsync";
import { adminService } from "../../../services/adminService";
import { configurationService } from "../../../services/configurationService";
import useOfficePaths, { useIsAccountant } from "../../../hooks/useOfficePaths";
import { notify } from "../../../store/notifySlice";
import { errorMessage } from "../../../utils/format";

// A-21 (outside the SRS): shared service combos across halls. The Admin manages them; the Accountant reads them.
export default function Packages() {
  const dispatch = useDispatch();
  const readOnly = useIsAccountant();
  const paths = useOfficePaths();
  const { data, loading, error, reload } = useAsync(async () => {
    const [packages, halls, catalog] = await Promise.all([
      adminService.getPackages(),
      adminService.getHalls(),
      readOnly ? Promise.resolve([]) : configurationService.getCatalog(),
    ]);
    return { packages, halls, catalog };
  }, [readOnly]);

  const [dialog, setDialog] = useState({ open: false, mode: "create", item: null });

  const openCreate = () => setDialog({ open: true, mode: "create", item: null });
  const openEdit = (item) => setDialog({ open: true, mode: "edit", item });
  const openCopy = (item) => setDialog({ open: true, mode: "copy", item });
  const closeDialog = () => setDialog({ open: false, mode: "create", item: null });

  const save = async (body) => {
    try {
      const editing = dialog.mode === "edit" && dialog.item;
      const saved = editing
        ? await adminService.updatePackage(dialog.item.packageId, body)
        : await adminService.createPackage(body);
      dispatch(notify(editing ? `Đã cập nhật combo ${saved.name}.` : `Đã thêm combo ${saved.name}.`));
      closeDialog();
      reload({ silent: true });
      return null;
    } catch (e) {
      return errorMessage(e);
    }
  };

  return (
    <>
      <PageHeader
        code="A-21"
        title="Combo dịch vụ"
        subtitle="Gói dịch vụ dùng chung cho mọi sảnh (tiền thuê sảnh tính riêng theo sảnh). Hệ thống gợi ý combo theo sức chứa sảnh."
      />
      <Card>
        <Stack direction="row" spacing={1} sx={{ p: 2, borderBottom: 1, borderColor: "divider", alignItems: "center" }}>
          <Button component={RouterLink} to={paths.catalog}>← Bảng dịch vụ</Button>
          <Button component={RouterLink} to={paths.halls}>Sảnh tiệc</Button>
          <Box sx={{ flex: 1 }} />
          {!readOnly && (
            <Button id="addPackage" variant="contained" startIcon={<AddIcon />} onClick={openCreate} sx={{ px: 3, py: 1 }}>
              Thêm combo
            </Button>
          )}
        </Stack>
        <DataState loading={loading} error={error} onRetry={reload}>
          {data && (
            <PackageTable
              items={data.packages}
              halls={data.halls}
              readOnly={readOnly}
              onEdit={openEdit}
              onCopy={openCopy}
            />
          )}
        </DataState>
      </Card>
      {!readOnly && (
        <PackageDialog
          open={dialog.open}
          mode={dialog.mode}
          initial={dialog.item}
          nextOrder={(data?.packages?.length ?? 0) + 1}
          catalog={data?.catalog ?? []}
          onClose={closeDialog}
          onSave={save}
        />
      )}
    </>
  );
}
