import { useState } from "react";
import {
  Alert, Button, Card, CardContent, Dialog, DialogActions, DialogContent, DialogTitle, MenuItem, Stack, TextField, Typography,
} from "@mui/material";

const digits = (v) => v.replace(/\s+/g, "");

// Super Admin only: set the receiving account. The number is typed twice (form + confirmation) because a wrong digit sends money elsewhere.
// With SePay connected the server checks the account is one SePay watches and takes the holder name from SePay.
export default function PaymentAccountForm({ banks, busy, onSave, hasActive, sepayConnected }) {
  const [form, setForm] = useState({ bankBin: "", accountNumber: "", accountHolder: "" });
  const [confirmOpen, setConfirmOpen] = useState(false);
  const [retyped, setRetyped] = useState("");
  const set = (key) => (e) => setForm({ ...form, [key]: e.target.value });
  const bank = banks.find((b) => b.bin === form.bankBin);
  const ready = form.bankBin && digits(form.accountNumber).length >= 4 && form.accountHolder.trim().length >= 2;
  const matches = digits(retyped) === digits(form.accountNumber);

  const save = async () => {
    const ok = await onSave({ ...form, accountNumber: digits(form.accountNumber) });
    if (ok) {
      setConfirmOpen(false);
      setRetyped("");
      setForm({ bankBin: "", accountNumber: "", accountHolder: "" });
    }
  };

  return (
    <Card>
      <CardContent>
        <Typography variant="h6" gutterBottom>{hasActive ? "Đổi tài khoản nhận tiền" : "Nhập tài khoản nhận tiền"}</Typography>
        <Alert severity="warning" sx={{ mb: 2 }}>
          {sepayConnected ? "Chỉ lưu được tài khoản đã liên kết với SePay của hệ thống. " : "Chưa kết nối SePay: tài khoản sẽ được lưu mà không đối chiếu. "}
          Phiếu đã phát hành vẫn giữ tài khoản cũ in trên mã QR. Mọi Super Admin sẽ nhận email báo thay đổi, và thay đổi được ghi vào nhật ký thanh toán.
        </Alert>
        <Stack direction={{ xs: "column", md: "row" }} spacing={2}>
          <TextField id="paymentBank" select label="Ngân hàng" value={form.bankBin} onChange={set("bankBin")} sx={{ minWidth: 240 }} required>
            {banks.map((b) => <MenuItem key={b.bin} value={b.bin}>{b.shortName} — {b.name}</MenuItem>)}
          </TextField>
          <TextField id="paymentAccountNumber" label="Số tài khoản" value={form.accountNumber} onChange={set("accountNumber")} required
            slotProps={{ htmlInput: { inputMode: "numeric", maxLength: 34 } }} />
          <TextField id="paymentAccountHolder" label="Tên chủ tài khoản" value={form.accountHolder} onChange={set("accountHolder")} required sx={{ flex: 1 }}
            helperText={sepayConnected ? "Hệ thống sẽ lấy đúng tên từ SePay khi lưu" : "Lưu chữ in hoa không dấu, như ngân hàng hiển thị"} />
        </Stack>
        <Stack direction="row" justifyContent="flex-end" sx={{ mt: 2 }}>
          <Button id="paymentAccountSave" variant="contained" disabled={!ready || busy} onClick={() => setConfirmOpen(true)}>Lưu tài khoản</Button>
        </Stack>
      </CardContent>

      <Dialog open={confirmOpen} onClose={() => !busy && setConfirmOpen(false)} maxWidth="xs" fullWidth>
        <DialogTitle>Xác nhận tài khoản nhận tiền</DialogTitle>
        <DialogContent>
          <Typography variant="body2" gutterBottom>
            Từ giờ khách sẽ chuyển tiền vào <strong>{bank?.shortName}</strong>, chủ tài khoản <strong>{form.accountHolder.trim().toUpperCase()}</strong>.
          </Typography>
          <Typography variant="body2" color="text.secondary" gutterBottom>Gõ lại số tài khoản để chắc chắn không nhầm.</Typography>
          <TextField id="paymentAccountRetype" autoFocus fullWidth label="Gõ lại số tài khoản" value={retyped} onChange={(e) => setRetyped(e.target.value)}
            error={!!retyped && !matches} helperText={retyped && !matches ? "Chưa khớp với số đã nhập" : " "} sx={{ mt: 1 }} />
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setConfirmOpen(false)} disabled={busy}>Hủy</Button>
          <Button id="paymentAccountConfirm" variant="contained" color="error" disabled={!matches || busy} onClick={save}>Xác nhận đổi</Button>
        </DialogActions>
      </Dialog>
    </Card>
  );
}
