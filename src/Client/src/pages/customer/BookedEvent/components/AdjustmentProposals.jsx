import { useState } from "react";
import { Alert, Box, Button, Card, CardContent, Chip, Stack, Typography } from "@mui/material";
import AdjustmentLines, { adjustmentStatus } from "../../../../components/AdjustmentLines";
import TextDialog from "../../../../components/TextDialog";
import { useAction } from "../../../../hooks/useAction";
import { customerService } from "../../../../services/customerService";
import { dateTimeVi, dateVi, money } from "../../../../utils/format";

// Stage-2 changes the operator proposed after talking with the customer: nothing changes until the customer confirms here, before the lock
// date. Refusing needs a reason for the operator. Past proposals are listed below, newest first.
export default function AdjustmentProposals({ adjustments, onChanged }) {
  const { busy, run } = useAction();
  const [rejecting, setRejecting] = useState(false);
  const pending = adjustments.find((a) => a.status === "Pending");
  const past = adjustments.filter((a) => a.status !== "Pending");
  if (adjustments.length === 0) return null;

  const confirm = async () => {
    if (await run(() => customerService.confirmAdjustment(pending.id), "Đã xác nhận. Dịch vụ của sự kiện đã được cập nhật.")) onChanged();
  };
  const reject = async (reason) => {
    if (await run(() => customerService.rejectAdjustment(pending.id, reason), "Đã gửi lý do cho người phụ trách.")) { setRejecting(false); onChanged(); }
  };

  return (
    <Card id="adjustmentProposals" sx={pending ? { borderColor: "warning.main", borderWidth: 2, borderStyle: "solid" } : undefined}>
      <CardContent>
        <Typography variant="h6" sx={{ mb: 1 }}>Đề xuất điều chỉnh dịch vụ</Typography>
        {pending && (
          <Box id="pendingAdjustment" data-adjustment={pending.id} sx={{ mb: past.length ? 2 : 0 }}>
            <Alert severity="warning" sx={{ mb: 1 }}>
              {pending.proposedByName} đề xuất lúc {dateTimeVi(pending.proposedAt)}. Thay đổi chỉ có hiệu lực khi bạn xác nhận, trước ngày {dateVi(pending.expiresOn)}.
            </Alert>
            <Typography variant="body2" sx={{ mb: 1 }}>Ghi chú: {pending.note}</Typography>
            <AdjustmentLines adjustment={pending} />
            <Stack direction="row" spacing={1} sx={{ justifyContent: "flex-end", mt: 1.5 }}>
              <Button id="rejectAdjustment" color="error" disabled={busy} onClick={() => setRejecting(true)}>Không đồng ý</Button>
              <Button id="confirmAdjustment" variant="contained" disabled={busy} onClick={confirm}>Tôi đồng ý điều chỉnh</Button>
            </Stack>
          </Box>
        )}
        {past.map((a) => {
          const s = adjustmentStatus(a.status);
          return (
            <Stack key={a.id} direction={{ xs: "column", sm: "row" }} spacing={1} sx={{ py: 0.75, borderTop: 1, borderColor: "divider", alignItems: { sm: "center" } }} data-adjustment={a.id}>
              <Chip size="small" label={s.text} color={s.color} data-status={a.status} />
              <Typography variant="body2" sx={{ flex: 1 }}>{dateTimeVi(a.proposedAt)} · {a.note}{a.responseNote ? ` · ${a.responseNote}` : ""}</Typography>
              <Typography variant="body2" color="text.secondary" sx={{ whiteSpace: "nowrap" }}>{money(a.totalBefore)} → {money(a.totalAfter)}</Typography>
            </Stack>
          );
        })}
      </CardContent>
      <TextDialog open={rejecting} busy={busy} title="Không đồng ý điều chỉnh" color="error" required label="Lý do"
        description="Người phụ trách nhận lý do và trao đổi lại với bạn. Dịch vụ giữ như hiện tại." confirmText="Gửi lý do"
        onClose={() => setRejecting(false)} onConfirm={reject} />
    </Card>
  );
}
