import { Chip, Table, TableBody, TableCell, TableContainer, TableHead, TableRow } from "@mui/material";

// Bank accounts SePay watches for the token in force: only these can be the receiving account.
export default function SepayAccountsTable({ accounts }) {
  return (
    <TableContainer>
      <Table size="small" id="sepayAccounts">
        <TableHead>
          <TableRow><TableCell>Ngân hàng</TableCell><TableCell>Số tài khoản</TableCell><TableCell>Chủ tài khoản</TableCell>
            <TableCell>Tên gợi nhớ</TableCell><TableCell>Trạng thái</TableCell></TableRow>
        </TableHead>
        <TableBody>
          {accounts.length === 0 ? (
            <TableRow><TableCell colSpan={5} align="center" sx={{ py: 3 }}>Công ty SePay này chưa liên kết tài khoản ngân hàng nào.</TableCell></TableRow>
          ) : accounts.map((a) => (
            <TableRow key={`${a.bankBin}-${a.accountNumber}`}>
              <TableCell>{a.bankShortName}</TableCell><TableCell>{a.accountNumber}</TableCell><TableCell>{a.accountHolder}</TableCell>
              <TableCell>{a.label ?? "—"}</TableCell>
              <TableCell><Chip size="small" label={a.active ? "Đang bật" : "Đang tắt"} color={a.active ? "success" : "default"} /></TableCell>
            </TableRow>
          ))}
        </TableBody>
      </Table>
    </TableContainer>
  );
}
