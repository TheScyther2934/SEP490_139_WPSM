import { useState } from "react";
import { Alert, Box, Button, Card, CardContent, Chip, Collapse, Stack, Typography } from "@mui/material";
import AdjustmentLines, { adjustmentStatus } from "../../../../components/AdjustmentLines";
import { dateTimeVi, dateVi, money } from "../../../../utils/format";

// The operator's view of the proposals: the pending one (waiting for the customer, can be withdrawn or replaced by saving again) and the
// answers to the earlier ones (confirmed, refused with the reason, withdrawn, expired on the lock date).
export default function ProposalPanel({ adjustments, canWithdraw, busy, onWithdraw }) {
  const [showPast, setShowPast] = useState(false);
  const pending = adjustments.find((a) => a.status === "Pending");
  const past = adjustments.filter((a) => a.status !== "Pending");
  const latest = past[0];
  if (adjustments.length === 0) return null;

  return (
    <Card sx={{ mb: 2 }} id="proposalPanel">
      <CardContent>
        {pending ? (
          <Box id="pendingProposal" data-adjustment={pending.id}>
            <Alert severity="warning" sx={{ mb: 1 }}
              action={canWithdraw && <Button id="withdrawProposal" color="inherit" size="small" disabled={busy} onClick={onWithdraw}>Rút lại</Button>}>
              Đề xuất gửi lúc {dateTimeVi(pending.proposedAt)} đang chờ khách xác nhận (hạn {dateVi(pending.expiresOn)}). Dịch vụ bên dưới vẫn là bản hiện tại;
              lưu điều chỉnh mới sẽ thay đề xuất này.
            </Alert>
            <AdjustmentLines adjustment={pending} />
          </Box>
        ) : latest && (
          <Alert severity={latest.status === "Confirmed" ? "success" : latest.status === "Rejected" ? "error" : "info"} id="latestProposal" data-status={latest.status}>
            Đề xuất gần nhất ({money(latest.totalBefore)} → {money(latest.totalAfter)}): {adjustmentStatus(latest.status).text.toLowerCase()}
            {latest.respondedAt ? ` lúc ${dateTimeVi(latest.respondedAt)}` : ""}{latest.responseNote ? `. ${latest.responseNote}` : "."}
          </Alert>
        )}
        {past.length > 0 && (
          <>
            <Button size="small" sx={{ mt: 1 }} onClick={() => setShowPast((v) => !v)}>{showPast ? "Ẩn lịch sử đề xuất" : `Lịch sử đề xuất (${past.length})`}</Button>
            <Collapse in={showPast}>
              {past.map((a) => {
                const s = adjustmentStatus(a.status);
                return (
                  <Stack key={a.id} direction={{ xs: "column", sm: "row" }} spacing={1} sx={{ py: 0.75, borderTop: 1, borderColor: "divider", alignItems: { sm: "center" } }}>
                    <Chip size="small" label={s.text} color={s.color} />
                    <Typography variant="body2" sx={{ flex: 1 }}>{dateTimeVi(a.proposedAt)} · {a.proposedByName} · {a.note}{a.responseNote ? ` · ${a.responseNote}` : ""}</Typography>
                    <Typography variant="body2" color="text.secondary" sx={{ whiteSpace: "nowrap" }}>{money(a.totalBefore)} → {money(a.totalAfter)}</Typography>
                  </Stack>
                );
              })}
            </Collapse>
          </>
        )}
      </CardContent>
    </Card>
  );
}
