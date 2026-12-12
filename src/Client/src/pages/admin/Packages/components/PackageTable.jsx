import { Button, Chip, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, Typography } from "@mui/material";
import ContentCopyIcon from "@mui/icons-material/ContentCopy";
import { comboFormula, suggestedFor } from "../../../../utils/combo";
import { money } from "../../../../utils/format";

function formatFormula(items) {
  const { perTable, fixed } = comboFormula(items);
  if (perTable > 0 && fixed > 0) return `${money(perTable)}/bàn + ${money(fixed)}`;
  if (perTable > 0) return `${money(perTable)}/bàn`;
  if (fixed > 0) return money(fixed);
  return "—";
}

// A-21 rows: order, name, suggested threshold & matching halls, price formula, service count, status, actions.
export default function PackageTable({ items = [], halls = [], readOnly = false, onEdit, onCopy }) {
  return (
    <TableContainer>
      <Table id="packageTable" size="small" sx={{ "& td, & th": { py: 1.25 } }}>
        <TableHead>
          <TableRow>
            <TableCell sx={{ width: 70 }}>Thứ tự</TableCell>
            <TableCell>Tên combo</TableCell>
            <TableCell>Công thức giá</TableCell>
            <TableCell>Gợi ý theo sảnh</TableCell>
            <TableCell align="center">Dịch vụ</TableCell>
            <TableCell align="center">Trạng thái</TableCell>
            {!readOnly && <TableCell align="right">Thao tác</TableCell>}
          </TableRow>
        </TableHead>
        <TableBody>
          {items.length === 0 ? (
            <TableRow>
              <TableCell colSpan={readOnly ? 6 : 7} align="center">
                Chưa có combo dịch vụ nào.
              </TableCell>
            </TableRow>
          ) : (
            items.map((pkg) => {
              const suggestedHalls = halls.filter((h) => h.active && suggestedFor(items, h.maxCapacity) === pkg.packageId);
              const inactiveCount = pkg.items.filter((i) => i.catalogActive === false).length;
              return (
                <TableRow key={pkg.packageId} hover data-package={pkg.name}>
                  <TableCell>{pkg.sortOrder}</TableCell>
                  <TableCell>
                    <Typography variant="body2" sx={{ fontWeight: 600 }}>
                      {pkg.name}
                    </Typography>
                    {pkg.description && (
                      <Typography variant="caption" color="text.secondary" display="block">
                        {pkg.description}
                      </Typography>
                    )}
                  </TableCell>
                  <TableCell sx={{ fontWeight: 500, whiteSpace: "nowrap" }}>
                    {formatFormula(pkg.items)}
                  </TableCell>
                  <TableCell>
                    <Typography variant="body2">Từ {pkg.suggestedFromGuests} khách</Typography>
                    <Typography variant="caption" color="text.secondary" display="block">
                      {suggestedHalls.length > 0 ? suggestedHalls.map((h) => h.name).join(", ") : "Không gợi ý mặc định"}
                    </Typography>
                  </TableCell>
                  <TableCell align="center">
                    <Typography variant="body2">{pkg.items.length} dịch vụ</Typography>
                    {inactiveCount > 0 && (
                      <Chip size="small" color="warning" label={`${inactiveCount} ngừng dùng`} sx={{ mt: 0.5, height: 20, fontSize: 11 }} />
                    )}
                  </TableCell>
                  <TableCell align="center">
                    <Chip
                      size="small"
                      data-status
                      label={pkg.active ? "Đang dùng" : "Ngừng dùng"}
                      sx={pkg.active ? { bgcolor: "success.light", color: "success.main" } : { bgcolor: "#eceff3", color: "text.secondary" }}
                    />
                  </TableCell>
                  {!readOnly && (
                    <TableCell align="right">
                      <Stack direction="row" spacing={0.5} justifyContent="flex-end">
                        <Button size="small" data-action="edit" onClick={() => onEdit(pkg)}>
                          Sửa
                        </Button>
                        <Button size="small" data-action="copy" startIcon={<ContentCopyIcon fontSize="small" />} onClick={() => onCopy(pkg)}>
                          Sao chép
                        </Button>
                      </Stack>
                    </TableCell>
                  )}
                </TableRow>
              );
            })
          )}
        </TableBody>
      </Table>
    </TableContainer>
  );
}
