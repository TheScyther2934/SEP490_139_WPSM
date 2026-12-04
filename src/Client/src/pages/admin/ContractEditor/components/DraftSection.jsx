import { Alert, Card, CardContent, MenuItem, Stack, TextField, Typography } from "@mui/material";
import { money } from "../../../../utils/format";

// Deposit asked for, the Manager who will operate the event once paid, and a note. Nothing is collected here: the deposit request comes next.
export default function DraftSection({ form, errors, onChange, minimum, ratio, managers, disabled }) {
  return (
    <Card>
      <CardContent>
        <Typography variant="h6">4. Cọc và người điều hành</Typography>
        <Typography variant="body2" color="text.secondary" sx={{ mb: 2 }}>
          Cọc {ratio ?? 30}% giá trị hợp đồng: tối thiểu {money(minimum)}. Lưu nháp chưa giữ sảnh; bấm "Tạo phiếu cọc" ở bước sau thì giữ sảnh 3 ngày.
        </Typography>
        <Alert severity="warning" sx={{ mb: 2 }}>Khách hủy sự kiện thì không hoàn tiền đặt cọc. Hãy nói rõ với khách trước khi ký.</Alert>
        <Stack spacing={2}>
          <TextField id="depositAmount" label="Số tiền cọc (VND)" inputMode="numeric" value={form.depositAmount} disabled={disabled}
            onChange={(e) => onChange("depositAmount", e.target.value)} error={!!errors.depositAmount}
            helperText={errors.depositAmount ?? "Để trống sẽ lấy đúng mức tối thiểu."} />
          <TextField id="draftManager" select label="Quản lý điều hành sau khi cọc" required value={form.managerId ?? ""} disabled={disabled}
            onChange={(e) => onChange("managerId", Number(e.target.value))} error={!!errors.managerId}
            helperText={errors.managerId ?? "Quản lý chỉ thấy sự kiện khi khách đã cọc."}>
            {managers.map((m) => <MenuItem key={m.id} value={m.id}>{m.name} · {m.email}</MenuItem>)}
          </TextField>
          <TextField id="draftNote" label="Ghi chú cho hợp đồng" multiline minRows={2} value={form.note} disabled={disabled}
            onChange={(e) => onChange("note", e.target.value)} slotProps={{ htmlInput: { maxLength: 1000 } }} />
        </Stack>
      </CardContent>
    </Card>
  );
}
