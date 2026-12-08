import { useEffect, useState } from "react";
import { Link as RouterLink, useNavigate, useParams } from "react-router-dom";
import { Alert, Box, Button, Stack } from "@mui/material";
import PageHeader from "../../../components/PageHeader";
import DataState from "../../../components/DataState";
// The form sections of the former Manager contract page, shared with the accountant.
import CustomerSection from "../../manager/CreateProject/components/CustomerSection";
import ContractSection from "../../manager/CreateProject/components/ContractSection";
import ServicesSection from "../../manager/CreateProject/components/ServicesSection";
import SummaryCard from "../../manager/CreateProject/components/SummaryCard";
import {
  bookingWindow, comboChanges, contractValue, hallPriceOf, packageLines, requiredDeposit, retable, signedLines, tablesValid, validateProject,
} from "../../manager/CreateProject/validation";
import DraftSection from "./components/DraftSection";
import { useAsync } from "../../../hooks/useAsync";
import { useAction } from "../../../hooks/useAction";
import { adminService } from "../../../services/adminService";
import { projectService } from "../../../services/projectService";
import { configurationService } from "../../../services/configurationService";
import useOfficePaths from "../../../hooks/useOfficePaths";
import { moneyInput } from "../../../utils/format";

// paymentMethod "Cash" only switches off the receipt check of the shared validation: no money is taken on this page.
const EMPTY = {
  coupleName: "", customerEmail: "", customerPhone: "", hall: "", tableCount: "", eventDate: "", slot: "", lines: [], packageId: null, editing: false,
  depositAmount: "", paymentMethod: "Cash", receipt: null, managerId: null, note: "",
};

// Lines of a saved draft back into the form: combo lines are recognised by service so ticks and "đã chỉnh" show as before.
const linesFromDraft = (items, combo, catalog) => (items ?? []).map((i) => {
  const fromCombo = combo?.items.find((c) => c.catalogItemId === i.catalogItemId);
  const service = catalog.find((c) => Number(c.id) === Number(i.catalogItemId));
  return {
    catalogItemId: i.catalogItemId, name: fromCombo?.name ?? service?.name ?? i.description, category: fromCombo?.category ?? service?.category, unit: fromCombo?.unit ?? service?.unit,
    description: i.description, quantity: i.quantity, unitPrice: i.unitPrice, perTable: fromCombo?.perTable ?? false, baseQuantity: fromCombo?.quantity,
    fromPackage: !!fromCombo, included: true, edited: !!fromCombo && Number(i.unitPrice) !== Number(fromCombo.unitPrice),
  };
});

// The accountant drafts a contract (new, or a draft not yet issued). Saving holds nothing; the deposit request is issued from the detail page.
export default function ContractEditor() {
  const { id } = useParams();
  const navigate = useNavigate();
  const paths = useOfficePaths();
  const [form, setForm] = useState(EMPTY);
  const [errors, setErrors] = useState({});
  const [submitError, setSubmitError] = useState("");
  const { busy, run } = useAction();

  const policy = useAsync(() => configurationService.getPolicies());
  const catalog = useAsync(() => configurationService.getCatalog());
  const frames = useAsync(() => configurationService.getPriceFrames());
  const combos = useAsync(() => configurationService.getPackages());
  const managers = useAsync(() => adminService.getContractManagers());
  const draft = useAsync(() => (id ? adminService.getContractDraft(id) : Promise.resolve(null)), [id]);
  const halls = useAsync(() => projectService.getHalls(form.eventDate || undefined), [form.eventDate]);

  // Fill the form once the draft and the lists it refers to are loaded.
  const ready = !id || (draft.data && combos.data && catalog.data);
  useEffect(() => {
    if (!id || !draft.data || !combos.data || !catalog.data) return;
    const c = draft.data.contract;
    const combo = combos.data.find((x) => x.packageId === c.packageId);
    setForm({
      ...EMPTY, coupleName: c.coupleName, customerEmail: c.customerEmail, customerPhone: c.customerPhone ?? "", hall: c.hall, slot: c.slot,
      eventDate: c.eventDate, tableCount: c.tableCount ?? "", packageId: c.packageId ?? null, depositAmount: String(c.depositAmount ?? ""),
      managerId: draft.data.summary.managerId, note: draft.data.note ?? "",
      lines: linesFromDraft(c.items, combo, catalog.data),
    });
  }, [id, draft.data, combos.data, catalog.data]);

  const hallList = halls.data ?? [];
  const hall = hallList.find((h) => h.name === form.hall) ?? null;
  const slots = hall?.slots ?? [];
  const tablesOk = tablesValid(hall, form.tableCount);
  const hallPrice = hallPriceOf(hallList, form.hall);
  const lines = signedLines(form.lines);
  const minimum = requiredDeposit(lines, policy.data, hallPrice);
  const chosenCombo = (combos.data ?? []).find((c) => c.packageId === form.packageId);
  const comboText = chosenCombo ? (() => { const x = comboChanges(form.lines); return `${chosenCombo.name}${x.dropped || x.added ? ` (bỏ ${x.dropped}, thêm ${x.added})` : ""}`; })() : null;
  const locked = !!draft.data && draft.data.summary.status !== "Draft";

  const change = (key, value) => setForm((f) => {
    const next = { ...f, [key]: value, ...(key === "hall" || key === "eventDate" ? { slot: "" } : {}) };
    if (key === "tableCount" && f.packageId && Number.isInteger(Number(value)) && Number(value) > 0) next.lines = retable(f.lines, Number(value));
    return next;
  });
  const choosePackage = (pkg) => setForm((f) => (pkg
    ? { ...f, packageId: pkg.packageId, lines: packageLines(pkg, Number(f.tableCount)), editing: false }
    : { ...f, packageId: null, editing: false, lines: f.packageId ? [] : f.lines }));

  const save = async () => {
    // An empty deposit means the minimum (as the field says), so it is checked as the minimum.
    const next = validateProject({ ...form, depositAmount: form.depositAmount || String(minimum) }, policy.data, slots, frames.data ?? [], hallPrice, hall);
    if (!form.managerId) next.managerId = "Hãy chọn quản lý điều hành.";
    setErrors(next);
    setSubmitError("");
    if (Object.keys(next).length) { setSubmitError("Vui lòng kiểm tra các trường được đánh dấu."); return; }
    const body = {
      contract: {
        coupleName: form.coupleName.trim(), customerEmail: form.customerEmail.trim(), customerPhone: form.customerPhone.trim(),
        hall: form.hall, slot: form.slot, eventDate: form.eventDate,
        baseValue: contractValue(lines, hallPrice), depositAmount: moneyInput(form.depositAmount) || minimum,
        items: lines.map((l) => ({ catalogItemId: l.catalogItemId, description: l.description, quantity: Number(l.quantity), unitPrice: Number(l.unitPrice) })),
        packageId: form.packageId, tableCount: Number(form.tableCount),
      },
      managerId: form.managerId,
      note: form.note.trim() || null,
    };
    const saved = await run(() => (id ? adminService.updateContractDraft(id, body) : adminService.createContractDraft(body)), "Đã lưu hợp đồng nháp.");
    if (saved) navigate(paths.contract(saved.summary.id));
  };

  return (
    <>
      <PageHeader title={id ? "Sửa hợp đồng nháp" : "Lập hợp đồng"}
        subtitle="Nhập thông tin khách, sảnh, dịch vụ và quản lý điều hành. Lưu nháp chưa giữ sảnh và chưa tạo tài khoản khách." />
      <DataState loading={!ready && (draft.loading || combos.loading || catalog.loading)} error={draft.error} onRetry={draft.reload}>
        {locked && <Alert severity="warning" sx={{ mb: 2 }}>Hợp đồng đã tạo phiếu cọc hoặc đã kết thúc nên không sửa được.</Alert>}
        {submitError && <Alert severity="error" sx={{ mb: 2 }} role="alert">{submitError}</Alert>}
        {(policy.error || catalog.error) && <Alert severity="error" sx={{ mb: 2 }}>{policy.error || catalog.error}</Alert>}
        <Box sx={{ display: "grid", gap: 2, gridTemplateColumns: { lg: "2fr 1fr" }, alignItems: "start" }}>
          <Stack spacing={2}>
            <CustomerSection form={form} errors={errors} onChange={change} disabled={locked} />
            <ContractSection form={form} errors={errors} onChange={change} halls={hallList} hallsLoading={halls.loading} hallsError={halls.error}
              disabled={locked} window={bookingWindow(policy.data)} />
            <ServicesSection hall={hall} hallPrice={hallPrice} tables={form.tableCount} tablesOk={tablesOk} lines={form.lines} catalog={catalog.data ?? []}
              frames={frames.data ?? []} combos={combos.data ?? []} error={errors.lines} packageId={form.packageId} editing={form.editing}
              onChange={(next) => change("lines", next)} onChoosePackage={choosePackage} onEditing={(v) => change("editing", v)} disabled={locked} />
            <DraftSection form={form} errors={errors} onChange={change} minimum={minimum} ratio={policy.data?.depositRatio} managers={managers.data ?? []} disabled={locked} />
            <Stack direction="row" spacing={1} sx={{ justifyContent: "flex-end" }}>
              <Button component={RouterLink} to={id ? paths.contract(id) : paths.contracts} disabled={busy}>Hủy</Button>
              <Button id="saveDraft" variant="contained" onClick={save} disabled={busy || locked}>Lưu hợp đồng nháp</Button>
            </Stack>
          </Stack>
          <SummaryCard form={form} hallPrice={hallPrice} minimum={minimum} policy={policy.data} packageName={comboText} />
        </Box>
      </DataState>
    </>
  );
}
