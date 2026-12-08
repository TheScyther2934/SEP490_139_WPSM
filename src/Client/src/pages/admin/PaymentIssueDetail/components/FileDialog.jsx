import { useEffect, useState } from "react";
import { Button, Dialog, DialogActions, DialogContent, DialogContentText, DialogTitle, Stack, TextField, Typography } from "@mui/material";
import { money } from "../../../../utils/format";

// A file with a note: evidence for the issue, or (refund) the proof of the money sent back with the exact amount typed again.
export default function FileDialog({ open, busy, refund, owed, onClose, onConfirm }) {
  const [file, setFile] = useState(null);
  const [note, setNote] = useState("");
  const [typed, setTyped] = useState("");
  useEffect(() => { if (open) { setFile(null); setNote(""); setTyped(""); } }, [open]);
  const value = Number(typed.replace(/[^\d]/g, ""));
  const matches = !refund || value === Number(owed);

  return (
    <Dialog open={open} onClose={busy ? undefined : onClose} fullWidth maxWidth="sm">
      <DialogTitle>{refund ? "Ghi nhận đã hoàn tiền" : "Thêm chứng từ"}</DialogTitle>
      <DialogContent>
        <DialogContentText sx={{ mb: 2 }}>
          {refund
            ? <>Chuyển trả khách <strong>{money(owed)}</strong> từ ngân hàng trước, rồi tải ảnh chuyển khoản hoặc phiếu chi lên đây. Vấn đề sẽ được đóng.</>
            : "Sao kê ngân hàng, ảnh chuyển khoản khách gửi, biên bản… (ảnh hoặc PDF, tối đa 10 MB)."}
        </DialogContentText>
        <Stack spacing={2}>
          {refund && (
            <TextField id="refundAmount" label="Số tiền đã hoàn (gõ lại để xác nhận)" value={typed} onChange={(e) => setTyped(e.target.value)} required
              error={!!typed && !matches} helperText={typed && !matches ? `Phải đúng ${money(owed)}.` : " "} slotProps={{ htmlInput: { inputMode: "numeric" } }} />
          )}
          <div>
            <Button component="label" variant="outlined" size="small">
              {refund ? "Chọn chứng từ hoàn tiền" : "Chọn tệp"}
              <input id={refund ? "refundProofFile" : "evidenceFile"} hidden type="file" accept="image/*,application/pdf"
                onChange={(e) => setFile(e.target.files?.[0] ?? null)} />
            </Button>
            {file && <Typography variant="caption" sx={{ ml: 1 }}>{file.name}</Typography>}
          </div>
          <TextField id={refund ? "refundNote" : "evidenceNote"} label="Ghi chú (không bắt buộc)" value={note} onChange={(e) => setNote(e.target.value)}
            multiline minRows={2} slotProps={{ htmlInput: { maxLength: 500 } }} />
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={busy}>Hủy</Button>
        <Button id={refund ? "refundConfirm" : "evidenceConfirm"} variant="contained" disabled={busy || !file || !matches}
          onClick={() => onConfirm(refund ? { amount: value, note: note.trim(), proof: file } : { file, note: note.trim() })}>
          {refund ? "Ghi nhận đã hoàn" : "Tải lên"}
        </Button>
      </DialogActions>
    </Dialog>
  );
}
