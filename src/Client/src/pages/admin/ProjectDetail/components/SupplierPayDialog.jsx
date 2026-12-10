import { useEffect, useRef, useState } from "react";
import { Alert, Button, Dialog, DialogActions, DialogContent, DialogTitle, Stack, ToggleButton, ToggleButtonGroup, Typography } from "@mui/material";
import UploadFileIcon from "@mui/icons-material/UploadFile";
import { FILE_ACCEPT, FILE_TYPES_LABEL } from "../../../../utils/files";
import { money } from "../../../../utils/format";

// SUPPLIER-PAYMENT: Kế toán/Admin xác nhận đã chi một khoản cho nhà cung cấp (tiền mặt: không cần biên nhận; chuyển khoản: bắt buộc).
export default function SupplierPayDialog({ payment, busy, onClose, onPayCash, onPayBank }) {
  const [method, setMethod] = useState("Cash");
  const [file, setFile] = useState(null);
  const [error, setError] = useState("");
  const fileRef = useRef(null);
  useEffect(() => { if (payment) { setMethod("Cash"); setFile(null); setError(""); } }, [payment]);

  const confirm = async () => {
    const message = method === "Cash" ? await onPayCash(payment.id) : await onPayBank(payment.id, file);
    if (message) setError(message);
  };

  return (
    <Dialog open={!!payment} onClose={busy ? undefined : onClose} fullWidth maxWidth="sm">
      <DialogTitle>Xác nhận đã chi nhà cung cấp</DialogTitle>
      <DialogContent>
        {error && <Alert severity="error" sx={{ mb: 2 }}>{error}</Alert>}
        {payment && (
          <Typography variant="body2" sx={{ mb: 2 }}>
            {payment.supplierName} · {payment.description} · <b>{money(payment.amount)}</b>
          </Typography>
        )}
        <Stack spacing={2}>
          <ToggleButtonGroup exclusive value={method} onChange={(_, v) => v && setMethod(v)}>
            <ToggleButton value="Cash">Tiền mặt</ToggleButton>
            <ToggleButton value="Bank">Chuyển khoản</ToggleButton>
          </ToggleButtonGroup>
          {method === "Bank" && (
            <Stack direction="row" spacing={1} sx={{ alignItems: "center" }}>
              <input ref={fileRef} type="file" hidden accept={FILE_ACCEPT} onChange={(e) => setFile(e.target.files?.[0] ?? null)} />
              <Button variant="outlined" startIcon={<UploadFileIcon />} onClick={() => fileRef.current?.click()}>Chọn biên nhận *</Button>
              <Typography variant="body2" sx={{ minWidth: 0, overflowWrap: "anywhere" }}>{file ? file.name : FILE_TYPES_LABEL}</Typography>
            </Stack>
          )}
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={busy}>Hủy</Button>
        <Button variant="contained" onClick={confirm} disabled={busy || (method === "Bank" && !file)}>Xác nhận</Button>
      </DialogActions>
    </Dialog>
  );
}
