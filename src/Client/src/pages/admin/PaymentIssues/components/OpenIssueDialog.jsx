import { useEffect, useState } from "react";
import {
  Button, Dialog, DialogActions, DialogContent, DialogContentText, DialogTitle, FormControlLabel, MenuItem, Stack, Switch, TextField, Typography,
} from "@mui/material";
import { MANUAL_KINDS } from "./issueLabels";

const EMPTY = { kind: "MissedWebhook", critical: false, title: "", detail: "", paymentCode: "", amount: "" };

// The Accountant opens an issue by hand: the customer says they paid but no money arrived, a reversal, a wrong amount…
// The payment code ties it to a request; a file (screenshot, bank statement) is optional.
export default function OpenIssueDialog({ open, busy, onClose, onConfirm }) {
  const [form, setForm] = useState(EMPTY);
  const [file, setFile] = useState(null);
  useEffect(() => { if (open) { setForm(EMPTY); setFile(null); } }, [open]);
  const set = (key) => (e) => setForm((f) => ({ ...f, [key]: e.target.value }));
  const valid = form.title.trim().length >= 5 && form.detail.trim().length >= 10;

  const submit = () => onConfirm({
    kind: form.kind,
    severity: form.critical ? "Critical" : "Normal",
    title: form.title.trim(),
    detail: form.detail.trim(),
    paymentCode: form.paymentCode.trim(),
    amount: form.amount ? Number(form.amount.replace(/[^\d]/g, "")) : "",
    evidence: file,
  });

  return (
    <Dialog open={open} onClose={busy ? undefined : onClose} fullWidth maxWidth="sm">
      <DialogTitle>Mở vấn đề thanh toán</DialogTitle>
      <DialogContent>
        <DialogContentText sx={{ mb: 2 }}>
          Ghi lại việc cần theo dõi khi tiền chưa khớp. Vấn đề do hệ thống tự mở (chuyển thiếu, thừa, sai mã) đã có sẵn trong danh sách.
        </DialogContentText>
        <Stack spacing={2}>
          <TextField id="issueKind" select label="Loại vấn đề" value={form.kind} onChange={set("kind")}>
            {MANUAL_KINDS.map((k) => <MenuItem key={k.value} value={k.value}>{k.text}</MenuItem>)}
          </TextField>
          <TextField id="issueTitle" label="Tiêu đề" value={form.title} onChange={set("title")} required slotProps={{ htmlInput: { maxLength: 200 } }}
            helperText="Ít nhất 5 ký tự." />
          <TextField id="issueDetail" label="Chi tiết" value={form.detail} onChange={set("detail")} required multiline minRows={3}
            slotProps={{ htmlInput: { maxLength: 2000 } }} helperText="Ít nhất 10 ký tự: khách nói gì, đã kiểm tra gì." />
          <Stack direction={{ xs: "column", sm: "row" }} spacing={2}>
            <TextField id="issuePaymentCode" label="Mã phiếu (nếu có)" value={form.paymentCode} onChange={set("paymentCode")} sx={{ flex: 1 }}
              slotProps={{ htmlInput: { style: { fontFamily: "monospace", textTransform: "uppercase" } } }} />
            <TextField id="issueAmount" label="Số tiền (nếu có)" value={form.amount} onChange={set("amount")} sx={{ flex: 1 }}
              slotProps={{ htmlInput: { inputMode: "numeric" } }} />
          </Stack>
          <FormControlLabel control={<Switch id="issueCritical" checked={form.critical} onChange={(e) => setForm((f) => ({ ...f, critical: e.target.checked }))} />}
            label="Nghiêm trọng (nhắc mọi kế toán nếu sau 24 giờ chưa xử lý)" />
          <div>
            <Button component="label" variant="outlined" size="small">
              Đính kèm chứng từ (không bắt buộc)
              <input id="issueEvidenceFile" hidden type="file" accept="image/*,application/pdf" onChange={(e) => setFile(e.target.files?.[0] ?? null)} />
            </Button>
            {file && <Typography variant="caption" sx={{ ml: 1 }}>{file.name}</Typography>}
          </div>
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={busy}>Hủy</Button>
        <Button id="issueOpenConfirm" variant="contained" disabled={busy || !valid} onClick={submit}>Mở vấn đề</Button>
      </DialogActions>
    </Dialog>
  );
}
