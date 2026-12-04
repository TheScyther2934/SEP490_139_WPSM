import { useState } from "react";
import { Alert, Box, Button, Card, CardContent, Chip, Stack, TextField, Typography } from "@mui/material";
import PageHeader from "../../../components/PageHeader";
import DataState from "../../../components/DataState";
import { useAsync } from "../../../hooks/useAsync";
import { useAction } from "../../../hooks/useAction";
import { adminService } from "../../../services/adminService";
import { dateTimeVi } from "../../../utils/format";
import SepayAccountsTable from "./components/SepayAccountsTable";

const SOURCE = { Screen: "Nhập trên màn hình này", Env: "Lấy từ file .env của máy chủ", None: "Chưa có" };

// Super Admin: the SePay connection that watches incoming money. Secrets are encrypted on the server and only shown masked.
export default function SepayConnection() {
  const { data, loading, error, reload, setData } = useAsync(() => adminService.getSepayConnection());
  const { busy, run } = useAction();
  const [form, setForm] = useState({ apiToken: "", webhookSecret: "" });
  const [accounts, setAccounts] = useState(null);

  const save = () => run(async () => {
    const result = await adminService.setSepayConnection(form);
    setData(result.connection);
    setAccounts(result.accounts);
    setForm({ apiToken: "", webhookSecret: "" });
    return result;
  }, "Đã lưu kết nối SePay.");
  const test = () => run(async () => {
    const list = await adminService.testSepayConnection();
    setAccounts(list);
    return list;
  }, "SePay trả lời bình thường.");

  return (
    <>
      <PageHeader title="Kết nối SePay" subtitle="SePay theo dõi tài khoản nhận tiền và báo về khi khách chuyển khoản. Chỉ Super Admin thấy màn này." />
      <DataState loading={loading} error={error} onRetry={reload}>
        {data && (
          <Stack spacing={2}>
            <Card id="sepayStatus">
              <CardContent>
                <Stack direction={{ xs: "column", md: "row" }} spacing={3}>
                  <Box sx={{ flex: 1 }}>
                    <Typography variant="overline" color="text.secondary">Token API</Typography>
                    <Stack direction="row" spacing={1} alignItems="center">
                      <Chip size="small" label={data.tokenSet ? "Đã có" : "Chưa có"} color={data.tokenSet ? "success" : "error"} />
                      <Typography sx={{ fontFamily: "monospace" }} data-field="tokenMasked">{data.tokenMasked || "—"}</Typography>
                    </Stack>
                    <Typography variant="body2" color="text.secondary">{SOURCE[data.tokenSource] ?? data.tokenSource}</Typography>
                  </Box>
                  <Box sx={{ flex: 1 }}>
                    <Typography variant="overline" color="text.secondary">Khóa bí mật webhook</Typography>
                    <Stack direction="row" spacing={1} alignItems="center">
                      <Chip size="small" label={data.webhookSecretSet ? "Đã có" : "Chưa có"} color={data.webhookSecretSet ? "success" : "warning"} />
                    </Stack>
                    <Typography variant="body2" color="text.secondary">{SOURCE[data.webhookSecretSource] ?? data.webhookSecretSource}</Typography>
                  </Box>
                  <Box sx={{ flex: 1 }}>
                    <Typography variant="overline" color="text.secondary">Lần đổi gần nhất</Typography>
                    <Typography>{data.updatedAt ? `${dateTimeVi(data.updatedAt)} · ${data.updatedByName ?? "—"}` : "—"}</Typography>
                  </Box>
                </Stack>
                {!data.tokenSet && <Alert severity="error" sx={{ mt: 2 }}>Chưa kết nối SePay: tiền về sẽ không được xác nhận tự động, và tài khoản nhận tiền không được đối chiếu.</Alert>}
                {data.storedButUnreadable && (
                  <Alert severity="warning" sx={{ mt: 2 }}>
                    Có khóa đã lưu nhưng máy chủ này không giải mã được (khác khóa mã hóa Payments__SecretsKey với máy đã lưu). Hãy dùng chung một khóa cho cả nhóm, hoặc nhập lại.
                  </Alert>
                )}
                <Button id="sepayTest" variant="outlined" sx={{ mt: 2 }} disabled={busy || !data.tokenSet} onClick={test}>Kiểm tra kết nối</Button>
              </CardContent>
            </Card>

            <Card>
              <CardContent>
                <Typography variant="h6" gutterBottom>Đổi khóa SePay</Typography>
                {!data.encryptionReady ? (
                  <Alert severity="warning">Máy chủ chưa có khóa mã hóa (Payments__SecretsKey trong .env) nên chưa lưu được khóa SePay từ màn hình.</Alert>
                ) : (
                  <>
                    <Alert severity="info" sx={{ mb: 2 }}>
                      Token lấy ở my.sepay.vn → Cấu hình công ty → API Access. Token mới được thử với SePay trước khi lưu; khóa được mã hóa và chỉ hiện dạng che.
                      Để trống ô nào thì giữ giá trị cũ của ô đó.
                    </Alert>
                    <Stack direction={{ xs: "column", md: "row" }} spacing={2}>
                      <TextField id="sepayToken" type="password" label="Token API mới" value={form.apiToken} autoComplete="off" sx={{ flex: 1 }}
                        onChange={(e) => setForm({ ...form, apiToken: e.target.value })} />
                      <TextField id="sepayWebhookSecret" type="password" label="Khóa bí mật webhook mới" value={form.webhookSecret} autoComplete="off" sx={{ flex: 1 }}
                        onChange={(e) => setForm({ ...form, webhookSecret: e.target.value })} />
                    </Stack>
                    <Stack direction="row" justifyContent="flex-end" sx={{ mt: 2 }}>
                      <Button id="sepaySave" variant="contained" disabled={busy || (!form.apiToken.trim() && !form.webhookSecret.trim())} onClick={save}>Lưu kết nối</Button>
                    </Stack>
                  </>
                )}
              </CardContent>
            </Card>

            {accounts && (
              <Card>
                <CardContent sx={{ pb: 0 }}>
                  <Typography variant="h6">Tài khoản SePay đang theo dõi</Typography>
                  <Typography variant="body2" color="text.secondary">Chỉ những tài khoản này mới chọn làm tài khoản nhận tiền được.</Typography>
                </CardContent>
                <SepayAccountsTable accounts={accounts} />
              </Card>
            )}
          </Stack>
        )}
      </DataState>
    </>
  );
}
