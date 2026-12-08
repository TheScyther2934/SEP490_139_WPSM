import { useEffect, useState } from "react";
import { Button, Dialog, DialogActions, DialogContent, DialogContentText, DialogTitle, Stack, TextField, Typography } from "@mui/material";
import { money } from "../../../../utils/format";

// Cash for the settlement, recorded by the Accountant only: the exact amount at once (part transfer + part cash counts as cash). The amount is
// typed again on purpose; a photo of the signed cash receipt is optional.
export default function CashDialog({ open, busy, amount, code, onClose, onConfirm }) {
  const [typed, setTyped] = useState("");
  const [note, setNote] = useState("");
  const [receipt, setReceipt] = useState(null);
  useEffect(() => { if (open) { setTyped(""); setNote(""); setReceipt(null); } }, [open]);
  const value = Number(typed.replace(/[^\d]/g, ""));
  const matches = value === Number(amount);

  return (
    <Dialog open={open} onClose={busy ? undefined : onClose} fullWidth maxWidth="sm">
      <DialogTitle>Thu tiền mặt tất toán</DialogTitle>
      <DialogContent>
        <DialogContentText sx={{ mb: 2 }}>
          Phiếu {code}: thu một lần đúng <strong>{money(amount)}</strong>. Khách trả một phần chuyển khoản, một phần tiền mặt thì ghi cả là tiền mặt; kế toán chịu trách nhiệm phần đã nhận.
        </DialogContentText>
        <Stack spacing={2}>
          <TextField id="cashAmount" label="Số tiền đã thu (gõ lại để xác nhận)" value={typed} onChange={(e) => setTyped(e.target.value)} required
            error={!!typed && !matches} helperText={typed && !matches ? `Phải đúng ${money(amount)}.` : " "} slotProps={{ htmlInput: { inputMode: "numeric" } }} />
          <TextField id="cashNote" label="Ghi chú (không bắt buộc)" value={note} onChange={(e) => setNote(e.target.value)} multiline minRows={2} />
          <div>
            <Button component="label" variant="outlined" size="small">
              Ảnh phiếu thu (không bắt buộc)
              <input id="cashReceiptFile" hidden type="file" accept="image/*,application/pdf" onChange={(e) => setReceipt(e.target.files?.[0] ?? null)} />
            </Button>
            {receipt && <Typography variant="caption" sx={{ ml: 1 }}>{receipt.name}</Typography>}
          </div>
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={busy}>Hủy</Button>
        <Button id="cashConfirm" variant="contained" disabled={busy || !matches} onClick={() => onConfirm({ amount: value, note: note.trim(), receipt })}>Ghi nhận đã thu</Button>
      </DialogActions>
    </Dialog>
  );
}
