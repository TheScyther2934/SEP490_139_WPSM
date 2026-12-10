import { useMemo, useState } from "react";
import { useDispatch } from "react-redux";
import { Link as RouterLink } from "react-router-dom";
import { Box, Button, Card, Stack, Typography } from "@mui/material";
import AddIcon from "@mui/icons-material/Add";
import PageHeader from "../../../components/PageHeader";
import DataState from "../../../components/DataState";
import TextDialog from "../../../components/TextDialog";
import RuleTable from "./components/RuleTable";
import RuleDialog from "./components/RuleDialog";
import { useAsync } from "../../../hooks/useAsync";
import { adminService } from "../../../services/adminService";
import { notify } from "../../../store/notifySlice";
import { PATHS } from "../../../routes/paths";
import { errorMessage } from "../../../utils/format";

// COORD-RULES (outside the SRS): the rules that CoordinationPlan.EnsureTasksAsync reads to generate preparation
// coordination tasks from a locked service, one row per step of a category — the Admin's own configuration,
// no code change, so a service category added later is not silently skipped (fixes the bug reported on Discord 09/12/2026).
export default function CoordinationTaskRules() {
  const dispatch = useDispatch();
  const { data, loading, error, reload } = useAsync(() =>
    Promise.all([adminService.getCoordinationTaskRules(), adminService.getServiceCategories()])
      .then(([rules, categories]) => ({ rules, categories })));
  const [editing, setEditing] = useState(undefined);
  const [deleting, setDeleting] = useState(null);
  const [busy, setBusy] = useState(false);

  const categories = useMemo(() => (data?.categories ?? []).map((c) => ({ code: c.code, name: c.name })), [data]);

  const save = async (form) => {
    try {
      await (editing ? adminService.updateCoordinationTaskRule(editing.ruleId, form) : adminService.createCoordinationTaskRule(form));
      dispatch(notify(editing ? "Đã cập nhật quy tắc." : "Đã thêm quy tắc sinh nhiệm vụ."));
      setEditing(undefined);
      reload({ silent: true });
      return null;
    } catch (e) {
      return errorMessage(e);
    }
  };

  const remove = async () => {
    setBusy(true);
    try {
      await adminService.deleteCoordinationTaskRule(deleting.ruleId);
      dispatch(notify("Đã xóa quy tắc."));
      setDeleting(null);
      reload({ silent: true });
    } catch (e) {
      dispatch(notify({ message: errorMessage(e), severity: "error" }));
    } finally {
      setBusy(false);
    }
  };

  return (
    <>
      <PageHeader title="Quy tắc sinh nhiệm vụ điều phối" subtitle="Mỗi danh mục dịch vụ có thể có nhiều bước; sinh tự động khi dịch vụ được khóa hoặc hợp đồng phát sinh được xác nhận. Danh mục chưa có quy tắc thì không tự sinh, Quản lý vẫn thêm nhiệm vụ bằng tay được." />
      <Card>
        <Stack direction="row" spacing={1} sx={{ p: 2, borderBottom: 1, borderColor: "divider", alignItems: "center" }}>
          <Button component={RouterLink} to={PATHS.admin.serviceCategories}>← Danh mục dịch vụ</Button>
          <Box sx={{ flex: 1 }} />
          <Button id="addRule" variant="contained" startIcon={<AddIcon />} onClick={() => setEditing(null)} sx={{ px: 3, py: 1 }}>Thêm quy tắc</Button>
        </Stack>
        <DataState loading={loading} error={error} onRetry={reload}>
          {data && (categories.length === 0
            ? <Typography color="text.secondary" sx={{ p: 3 }}>Chưa có danh mục dịch vụ nào, hãy thêm danh mục trước.</Typography>
            : <RuleTable items={data.rules} onEdit={setEditing} onDelete={setDeleting} />)}
        </DataState>
      </Card>
      <RuleDialog open={editing !== undefined} initial={editing} categories={categories} onClose={() => setEditing(undefined)} onSave={save} />
      <TextDialog open={!!deleting} title="Xóa quy tắc sinh nhiệm vụ" color="error" confirmText="Xóa" busy={busy}
        description={deleting ? `Xóa quy tắc "${deleting.taskName}" của danh mục ${deleting.categoryName}? Nhiệm vụ đã sinh trước đó cho các sự kiện không bị xóa theo.` : ""}
        onClose={() => setDeleting(null)} onConfirm={remove} />
    </>
  );
}
