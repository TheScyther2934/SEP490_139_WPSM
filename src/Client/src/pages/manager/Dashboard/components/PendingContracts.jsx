import { Card, CardContent, Chip, Stack, Table, TableBody, TableCell, TableHead, TableRow, Typography } from "@mui/material";
import { useAsync } from "../../../../hooks/useAsync";
import { usePaymentEvents } from "../../../../hooks/usePaymentEvents";
import { managerService } from "../../../../services/managerService";
import { dateTimeVi, dateVi, money } from "../../../../utils/format";

const OPTION = { Cash: "Tiền mặt tại quầy", CounterTransfer: "Chuyển khoản tại quầy", LaterTransfer: "Về nhà chuyển khoản" };

// Contracts the accountant handed to this Manager whose deposit is still awaited (read only): the event appears once paid.
// Refreshed when a payment event arrives (SignalR), no polling. Hidden when there is none.
export default function PendingContracts() {
  const { data, reload } = useAsync(() => managerService.getPendingContracts());
  usePaymentEvents(() => reload({ silent: true }));
  if (!data || data.length === 0) return null;
  return (
    <Card sx={{ mb: 2.5 }} id="managerPendingContracts">
      <CardContent sx={{ pb: 0 }}>
        <Stack direction="row" spacing={1} alignItems="center">
          <Typography variant="h6">Sắp nhận, chờ cọc</Typography>
          <Chip size="small" label={data.length} color="warning" />
        </Stack>
        <Typography variant="body2" color="text.secondary">Hợp đồng kế toán đã giao cho bạn. Sự kiện được tạo khi khách đã cọc.</Typography>
      </CardContent>
      <Table size="small">
        <TableHead>
          <TableRow><TableCell>Khách</TableCell><TableCell>Sảnh · ca · ngày cưới</TableCell><TableCell align="right">Giá trị</TableCell><TableCell>Cách đặt cọc</TableCell><TableCell>Hạn cọc</TableCell></TableRow>
        </TableHead>
        <TableBody>
          {data.map((c) => (
            <TableRow key={c.id} data-pending={c.id}>
              <TableCell>{c.coupleName}</TableCell>
              <TableCell>{c.hallName} · {c.slotName} · {dateVi(c.eventDate)}</TableCell>
              <TableCell align="right" sx={{ whiteSpace: "nowrap" }}>{money(c.contractValue)}</TableCell>
              <TableCell>{OPTION[c.paymentOption] ?? "—"}</TableCell>
              <TableCell sx={{ whiteSpace: "nowrap" }}>{c.holdUntil ? dateTimeVi(c.holdUntil) : "—"}</TableCell>
            </TableRow>
          ))}
        </TableBody>
      </Table>
    </Card>
  );
}
