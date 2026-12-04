import { useSelector } from "react-redux";
import { Link as RouterLink } from "react-router-dom";
import { PATHS } from "../../../routes/paths";
import { Alert, Button, Card, CardContent, Chip, Link, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, Typography } from "@mui/material";
import PageHeader from "../../../components/PageHeader";
import DataState from "../../../components/DataState";
import { useAsync } from "../../../hooks/useAsync";
import { useAction } from "../../../hooks/useAction";
import { adminService } from "../../../services/adminService";
import { selectUser } from "../../../store/authSlice";
import { dateTimeVi } from "../../../utils/format";
import PaymentAccountForm from "./components/PaymentAccountForm";

// Receiving bank account: the accountant reads it, only the Super Admin changes it (the old one is kept in the history).
export default function PaymentAccount() {
  const user = useSelector(selectUser);
  const { data, loading, error, reload, setData } = useAsync(() => adminService.getPaymentAccounts());
  const { busy, run } = useAction();
  const save = (body) => run(async () => {
    const next = await adminService.setPaymentAccount(body);
    setData(next);
    return next;
  }, "Đã đổi tài khoản nhận tiền.");
  // An account saved before SePay was connected is checked in place, without re-entering it.
  const verify = () => run(async () => {
    const next = await adminService.verifyPaymentAccount();
    setData(next);
    return next;
  }, "Đã đối chiếu tài khoản với SePay.");
  const active = data?.active;

  return (
    <>
      <PageHeader title="Tài khoản nhận tiền" subtitle="Tài khoản ngân hàng in trên mã QR của phiếu đề nghị thanh toán." />
      <DataState loading={loading} error={error} onRetry={reload}>
        {data && (
          <Stack spacing={2}>
            <Alert id="paymentMonitoring" severity={data.monitoring?.connected ? "success" : "error"}>
              <strong>Theo dõi tiền về: {data.monitoring?.provider ?? "SePay"}</strong>
              {" — "}
              {data.monitoring?.connected
                ? "đã kết nối. Tài khoản nhận tiền phải là tài khoản SePay đang theo dõi; khách chuyển khoản sẽ được SePay báo về tự động."
                : "chưa kết nối. Tiền về sẽ không được xác nhận tự động và tài khoản nhận tiền không được đối chiếu."}
              {user?.isSuperAdmin && <> <Link component={RouterLink} to={PATHS.admin.sepayConnection}>Mở Kết nối SePay</Link></>}
            </Alert>
            <Card id="activePaymentAccount">
              <CardContent>
                {active ? (
                  <Stack direction={{ xs: "column", sm: "row" }} spacing={3} alignItems={{ sm: "center" }}>
                    <Stack spacing={0.5} alignItems="flex-start">
                      <Chip label="Đang dùng" color="success" />
                      <Chip size="small" variant="outlined" color={active.providerVerifiedAt ? "success" : "warning"}
                        label={active.providerVerifiedAt ? "Đã đối chiếu SePay" : "Chưa đối chiếu SePay"} />
                    </Stack>
                    <Stack>
                      <Typography variant="h6">{active.bankName} · <span data-field="accountNumber">{active.accountNumber}</span></Typography>
                      <Typography color="text.secondary">{active.accountHolder}</Typography>
                    </Stack>
                    <Stack sx={{ ml: { sm: "auto" } }} alignItems={{ sm: "flex-end" }} spacing={1}>
                      <Typography variant="body2" color="text.secondary">
                        Đặt bởi {active.createdByName || "—"} lúc {dateTimeVi(active.createdAt)}
                        {active.providerVerifiedAt && <> · đối chiếu SePay lúc {dateTimeVi(active.providerVerifiedAt)}</>}
                      </Typography>
                      {user?.isSuperAdmin && data.monitoring?.connected && !active.providerVerifiedAt && (
                        <Button id="verifyPaymentAccount" size="small" variant="contained" color="warning" disabled={busy} onClick={verify}>
                          Đối chiếu với SePay
                        </Button>
                      )}
                    </Stack>
                  </Stack>
                ) : (
                  <Alert severity="warning">Chưa có tài khoản nhận tiền. Chưa thể phát hành phiếu có mã QR. Super Admin nhập tài khoản ở khung bên dưới.</Alert>
                )}
              </CardContent>
            </Card>

            {user?.isSuperAdmin
              ? <PaymentAccountForm banks={data.banks} busy={busy} onSave={save} hasActive={!!active} sepayConnected={!!data.monitoring?.connected} />
              : <Alert severity="info">Chỉ Super Admin được đổi tài khoản nhận tiền.</Alert>}

            <Card>
              <CardContent sx={{ pb: 0 }}><Typography variant="h6">Tài khoản đã dùng trước đây</Typography></CardContent>
              <TableContainer>
                <Table size="small" id="paymentAccountHistory">
                  <TableHead>
                    <TableRow><TableCell>Ngân hàng</TableCell><TableCell>Số tài khoản</TableCell><TableCell>Chủ tài khoản</TableCell>
                      <TableCell>Đặt lúc</TableCell><TableCell>Thôi dùng lúc</TableCell><TableCell>Người đổi</TableCell></TableRow>
                  </TableHead>
                  <TableBody>
                    {data.history.length === 0 ? (
                      <TableRow><TableCell colSpan={6} align="center" sx={{ py: 3 }}>Chưa đổi lần nào.</TableCell></TableRow>
                    ) : data.history.map((a) => (
                      <TableRow key={a.paymentAccountId}>
                        <TableCell>{a.bankName}</TableCell><TableCell>{a.accountNumber}</TableCell><TableCell>{a.accountHolder}</TableCell>
                        <TableCell>{dateTimeVi(a.createdAt)}</TableCell><TableCell>{a.retiredAt ? dateTimeVi(a.retiredAt) : "—"}</TableCell>
                        <TableCell>{a.retiredByName ?? "—"}</TableCell>
                      </TableRow>
                    ))}
                  </TableBody>
                </Table>
              </TableContainer>
            </Card>
          </Stack>
        )}
      </DataState>
    </>
  );
}
