import { useEffect, useState } from "react";
import {
  Alert, Button, Dialog, DialogActions, DialogContent, DialogTitle, FormControlLabel, Radio, RadioGroup, Stack, TextField, Typography,
} from "@mui/material";
import { FILE_TYPES_LABEL } from "../../../../utils/files";
import { money } from "../../../../utils/format";
import FilePick, { MAX_FILE } from "./FilePick";

const OPTIONS = [
  { value: "Cash", label: "Tiền mặt tại quầy", help: () => "Khách trả tiền mặt cho kế toán ngay. Sảnh giữ đến hết hôm nay." },
  { value: "CounterTransfer", label: "Chuyển khoản tại quầy", help: () => "Màn hình hiện mã QR, khách quét và chuyển ngay. Sảnh giữ đến hết hôm nay." },
  {
    value: "LaterTransfer", label: "Về nhà chuyển khoản",
    help: (days) => `Tạo tài khoản cho khách ngay, khách đăng nhập để xem QR và chuyển trong ${days} ngày (không quá mốc khóa dịch vụ). Tiền về thì sự kiện tự được tạo.`,
  },
];

/**
 * Issue the deposit request (mode "issue") or change its way to pay (mode "change", with a reason). Transfer from home needs the photo of
 * the signed contract now, unless it is already stored (hasSignedContract).
 */
export default function DepositOptionDialog({ open, mode, amount, transferDays, current, hasSignedContract = false, busy, onClose, onSubmit }) {
  const [option, setOption] = useState("CounterTransfer");
  const [signedContract, setSignedContract] = useState(null);
  const [text, setText] = useState("");
  useEffect(() => {
    if (!open) return;
    setOption(mode === "change" ? OPTIONS.find((o) => o.value !== current)?.value : "CounterTransfer");
    setSignedContract(null);
    setText("");
  }, [open, mode, current]);

  const needsFile = option === "LaterTransfer" && !hasSignedContract;
  const reasonOk = mode !== "change" || text.trim().length >= 5;
  const ready = option && option !== current && (!needsFile || signedContract) && !(signedContract && signedContract.size > MAX_FILE) && reasonOk;

  return (
    <Dialog open={open} onClose={() => !busy && onClose()} maxWidth="sm" fullWidth>
      <DialogTitle>{mode === "change" ? "Đổi cách đặt cọc" : `Tạo phiếu cọc ${money(amount)}`}</DialogTitle>
      <DialogContent>
        <Stack spacing={2} sx={{ mt: 1 }}>
          {mode === "change" && (
            <Alert severity="info">Giữ nguyên mã phiếu và mã QR. Hạn giữ sảnh tính lại từ lúc tạo phiếu theo cách mới. Chỉ đổi được khi tiền chưa về.</Alert>
          )}
          <RadioGroup value={option} onChange={(e) => setOption(e.target.value)}>
            {OPTIONS.map((o) => (
              <FormControlLabel key={o.value} value={o.value} disabled={o.value === current} sx={{ alignItems: "flex-start", mb: 1 }}
                control={<Radio id={`option-${o.value}`} sx={{ pt: 0.5 }} />}
                label={<><Typography fontWeight={600}>{o.label}{o.value === current ? " (đang dùng)" : ""}</Typography>
                  <Typography variant="body2" color="text.secondary">{o.help(transferDays)}</Typography></>} />
            ))}
          </RadioGroup>
          {option === "LaterTransfer" && (hasSignedContract
            ? <Alert severity="info" icon={false}>Ảnh hợp đồng đã ký đã có.</Alert>
            : <>
                <FilePick id="issueSignedContractFile" label="Ảnh hợp đồng khách đã ký" file={signedContract} onPick={setSignedContract} required />
                <Typography variant="caption" color="text.secondary">{FILE_TYPES_LABEL}. Khách về nhà chuyển khoản nên hợp đồng phải ký và chụp ngay tại quầy.</Typography>
              </>)}
          <TextField id={mode === "change" ? "changeReason" : "issueNote"} label={mode === "change" ? "Lý do đổi" : "Ghi chú"} multiline minRows={2}
            value={text} onChange={(e) => setText(e.target.value)} helperText={mode === "change" ? "5 đến 500 ký tự" : ""} slotProps={{ htmlInput: { maxLength: 500 } }} />
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={busy}>Hủy</Button>
        <Button id={mode === "change" ? "changeOptionSubmit" : "issueDepositSubmit"} variant="contained" disabled={!ready || busy}
          onClick={() => onSubmit({ option, signedContract: option === "LaterTransfer" ? signedContract : null, note: text.trim(), reason: text.trim() })}>
          {mode === "change" ? "Đổi cách đặt cọc" : "Tạo phiếu cọc"}
        </Button>
      </DialogActions>
    </Dialog>
  );
}
