import { useState } from "react";
import {
  Alert, Button, Dialog, DialogActions, DialogContent, DialogTitle, FormControlLabel, Radio, RadioGroup, Stack, TextField, Typography,
} from "@mui/material";
import { FILE_TYPES_LABEL } from "../../../../utils/files";
import { money } from "../../../../utils/format";
import FilePick, { MAX_FILE } from "./FilePick";

// Deposit paid in one go: cash collected by the accountant (they answer for it), or a transfer checked against the account (screenshot).
// The photo of the contract signed by the customer is required, unless it was stored when the request was issued (transfer from home).
// Confirming creates the event and the customer account.
// bankPaid: SePay already confirmed the transfer; only the signed contract photo is asked for (if still missing).
export default function ConfirmDepositDialog({ open, amount, code, busy, onClose, onConfirm, bankPaid = false, hasSignedContract = false, defaultMethod = "Cash" }) {
  const [method, setMethod] = useState(defaultMethod);
  const [signedContract, setSignedContract] = useState(null);
  const [transferProof, setTransferProof] = useState(null);
  const [note, setNote] = useState("");
  const tooBig = [signedContract, transferProof].some((f) => f && f.size > MAX_FILE);
  const ready = (signedContract || hasSignedContract) && (bankPaid || method === "Cash" || transferProof) && !tooBig;

  return (
    <Dialog open={open} onClose={() => !busy && onClose()} maxWidth="sm" fullWidth>
      <DialogTitle>{bankPaid ? `Tạo sự kiện · đã nhận ${money(amount)} qua SePay` : `Xác nhận đã nhận cọc ${money(amount)}`}</DialogTitle>
      <DialogContent>
        <Stack spacing={2} sx={{ mt: 1 }}>
          {bankPaid ? (
            <Alert severity="success">SePay đã xác nhận khách chuyển khoản đủ tiền với nội dung <strong>{code}</strong>.{hasSignedContract ? "" : " Chỉ cần ảnh hợp đồng khách đã ký."}</Alert>
          ) : (<>
          <RadioGroup row value={method} onChange={(e) => setMethod(e.target.value)}>
            <FormControlLabel value="Cash" control={<Radio id="depositCash" />} label="Tiền mặt" />
            <FormControlLabel value="Bank" control={<Radio id="depositBank" />} label="Chuyển khoản" />
          </RadioGroup>
          {method === "Cash" ? (
            <Alert severity="info">Bạn là người thu và chịu trách nhiệm với số tiền này. Khách trả một phần chuyển khoản, một phần tiền mặt cũng ghi là tiền mặt.</Alert>
          ) : (
            <Alert severity="warning">Hãy kiểm tra tiền đã vào tài khoản (nội dung <strong>{code}</strong>) trước khi xác nhận. Khoản này ghi là chờ đối chiếu với SePay.</Alert>
          )}
          </>)}
          {hasSignedContract
            ? <Alert severity="info" icon={false} id="signedContractStored">Ảnh hợp đồng đã ký đã được tải lên khi tạo phiếu.</Alert>
            : <FilePick id="signedContractFile" label="Ảnh hợp đồng khách đã ký" file={signedContract} onPick={setSignedContract} required />}
          {!bankPaid && method === "Bank" && <FilePick id="transferProofFile" label="Ảnh xác nhận chuyển khoản" file={transferProof} onPick={setTransferProof} required />}
          <Typography variant="caption" color="text.secondary">{FILE_TYPES_LABEL}.</Typography>
          <TextField id="depositNote" label="Ghi chú" multiline minRows={2} value={note} onChange={(e) => setNote(e.target.value)} slotProps={{ htmlInput: { maxLength: 500 } }} />
          <Alert severity="success" icon={false}>Xác nhận xong: sự kiện được tạo và giao cho quản lý đã chọn, khách nhận email tài khoản đăng nhập (nếu chưa có).</Alert>
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={busy}>Hủy</Button>
        <Button id="confirmDepositSubmit" variant="contained" disabled={!ready || busy}
          onClick={() => onConfirm({ method: bankPaid ? "Bank" : method, note: note.trim(), signedContract, transferProof: !bankPaid && method === "Bank" ? transferProof : null })}>
          {bankPaid ? "Tạo sự kiện" : "Xác nhận đã nhận cọc"}
        </Button>
      </DialogActions>
    </Dialog>
  );
}
