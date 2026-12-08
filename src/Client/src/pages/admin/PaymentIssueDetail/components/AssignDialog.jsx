import { useEffect, useState } from "react";
import {
  Alert, Button, Checkbox, Dialog, DialogActions, DialogContent, DialogContentText, DialogTitle, FormControlLabel, Stack, TextField, Typography,
} from "@mui/material";
import { dateTimeVi, money } from "../../../../utils/format";

// Assign the money of this issue to a request (customer typed the code wrong, or paid in two transfers). Other open transfers can be merged in;
// together they must reach the request amount (no partial payment), an excess becomes a refund to do.
export default function AssignDialog({ open, busy, transferAmount, defaultCode, candidates, onClose, onConfirm }) {
  const [code, setCode] = useState("");
  const [merge, setMerge] = useState([]);
  const [note, setNote] = useState("");
  useEffect(() => { if (open) { setCode(defaultCode ?? ""); setMerge([]); setNote(""); } }, [open, defaultCode]);
  const toggle = (id) => setMerge((m) => (m.includes(id) ? m.filter((x) => x !== id) : [...m, id]));
  const total = Number(transferAmount ?? 0) + candidates.filter((c) => merge.includes(c.id)).reduce((s, c) => s + Number(c.amount), 0);

  return (
    <Dialog open={open} onClose={busy ? undefined : onClose} fullWidth maxWidth="sm">
      <DialogTitle>Gán tiền vào phiếu</DialogTitle>
      <DialogContent>
        <DialogContentText sx={{ mb: 2 }}>
          Nhập mã phiếu khách cần trả. Tổng tiền gán phải đủ số tiền của phiếu; thừa thì hệ thống mở vấn đề hoàn tiền. Sau khi gán, phiếu đặt cọc tạo sự kiện
          (nếu đã có hợp đồng ký), phiếu tất toán chuyển sự kiện sang đã tất toán.
        </DialogContentText>
        <Stack spacing={2}>
          <TextField id="assignCode" label="Mã phiếu" value={code} onChange={(e) => setCode(e.target.value)} required
            slotProps={{ htmlInput: { style: { fontFamily: "monospace", textTransform: "uppercase" } } }} />
          {candidates.length > 0 && (
            <div>
              <Typography variant="subtitle2">Gộp thêm giao dịch khách chuyển bổ sung</Typography>
              {candidates.map((c) => (
                <FormControlLabel key={c.id} sx={{ display: "flex" }}
                  control={<Checkbox checked={merge.includes(c.id)} onChange={() => toggle(c.id)} data-merge={c.id} />}
                  label={`#${c.id} · ${money(c.amount)} · ${dateTimeVi(c.transactionDate)} · ${c.content ?? c.title}`} />
              ))}
            </div>
          )}
          <Alert severity="info" id="assignTotal">Tổng tiền gán: <strong>{money(total)}</strong></Alert>
          <TextField id="assignNote" label="Ghi chú (không bắt buộc)" value={note} onChange={(e) => setNote(e.target.value)} multiline minRows={2} />
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={busy}>Hủy</Button>
        <Button id="assignConfirm" variant="contained" disabled={busy || !code.trim()}
          onClick={() => onConfirm({ paymentCode: code.trim(), mergeIssueIds: merge, note: note.trim() || null })}>Gán tiền</Button>
      </DialogActions>
    </Dialog>
  );
}
