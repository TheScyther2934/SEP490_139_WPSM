import { useState } from "react";
import {
  Alert, Box, Button, Card, CardActionArea, CardContent, Checkbox, Chip, IconButton, MenuItem, Stack, Table, TableBody, TableCell, TableContainer,
  TableFooter, TableHead, TableRow, TextField, Typography,
} from "@mui/material";
import AddIcon from "@mui/icons-material/Add";
import CheckIcon from "@mui/icons-material/Check";
import DeleteIcon from "@mui/icons-material/Delete";
import EditIcon from "@mui/icons-material/Edit";
import StarIcon from "@mui/icons-material/Star";
import { HALL_CATEGORY, comboChanges, contractValue, lineProblem, signedLines } from "../validation";
import { comboEstimate } from "../../../../utils/combo";
import { money, moneyInput } from "../../../../utils/format";

// Section 3: one combo per contract, any hall (the hall's size only suggests one), or services one by one. A combo fills the lines
// read-only; "Chỉnh sửa" unlocks them: untick a service to drop it (it stays struck through and can be ticked again), change quantity
// or price, add services outside the combo. With the hall rent (first row) the total is the contract value signed in stage 1.
export default function ServicesSection({ hall, hallPrice, tables, tablesOk, lines, catalog, frames, combos, error, packageId, editing, onChange, onChoosePackage, onEditing, disabled }) {
  const [pick, setPick] = useState("");
  const suggested = hall?.suggestedPackageId ?? null;
  // The suggested combo first, then the Admin's order.
  const ordered = [...combos].sort((a, b) => (b.packageId === suggested) - (a.packageId === suggested) || a.sortOrder - b.sortOrder);
  const chosen = combos.find((p) => p.packageId === packageId);
  const canEdit = !disabled && (!chosen || editing);
  const changes = comboChanges(lines);
  const available = catalog.filter((c) => c.active && c.category !== HALL_CATEGORY && !lines.some((l) => Number(l.catalogItemId) === Number(c.id)));
  const add = () => {
    const item = catalog.find((c) => String(c.id) === String(pick));
    if (!item) return;
    onChange([...lines, { catalogItemId: Number(item.id), name: item.name, category: item.category, unit: item.unit, description: item.name, quantity: 1, unitPrice: item.basePrice, fromPackage: false, included: true }]);
    setPick("");
  };
  const patch = (id, values) => onChange(lines.map((l) => (l.catalogItemId === id ? { ...l, ...values, edited: !!chosen && l.fromPackage } : l)));
  const tick = (id, included) => onChange(lines.map((l) => (l.catalogItemId === id ? { ...l, included } : l)));

  return (
    <Card>
      <CardContent>
        <Typography variant="h6">3. Combo và các dịch vụ khách đặt</Typography>
        <Typography variant="body2" color="text.secondary" sx={{ mb: 2 }}>
          Chọn một combo (sảnh nào cũng chọn được, hệ thống gợi ý theo cỡ sảnh), rồi bấm "Chỉnh sửa" để bỏ hoặc thêm dịch vụ; hoặc tự chọn từng dịch vụ.
          Tiền sảnh tự tính theo sảnh đã chọn ở mục 2.
        </Typography>

        <Box id="packageChoices" sx={{ display: "grid", gap: 1.5, gridTemplateColumns: { sm: "repeat(2, 1fr)", md: `repeat(${Math.min(ordered.length + 1, 4)}, 1fr)` }, mb: 2 }}>
          {ordered.map((p) => {
            const selected = p.packageId === packageId;
            const isSuggested = p.packageId === suggested;
            return (
              <Card key={p.packageId} variant="outlined" data-package={p.name}
                sx={{ borderColor: selected ? "primary.main" : "divider", borderWidth: selected ? 2 : 1, opacity: tablesOk ? 1 : 0.6 }}>
                <CardActionArea disabled={disabled || !tablesOk} onClick={() => onChoosePackage(p)} sx={{ height: "100%", alignItems: "flex-start" }}>
                  <CardContent>
                    <Stack direction="row" spacing={1} sx={{ justifyContent: "space-between", alignItems: "flex-start" }}>
                      <Typography fontWeight={700}>{p.name}</Typography>
                      {selected && <Chip size="small" color="primary" label="Đã chọn" />}
                    </Stack>
                    {isSuggested && <Chip size="small" color="warning" icon={<StarIcon />} label="Gợi ý" title="Gợi ý cho cỡ sảnh này" data-suggested sx={{ mt: 0.5 }} />}
                    <Typography variant="caption" color="text.secondary" sx={{ display: "block", my: 1 }}>{p.items.length} dịch vụ</Typography>
                    <Typography variant="body2" sx={{ display: "-webkit-box", WebkitLineClamp: 4, WebkitBoxOrient: "vertical", overflow: "hidden", minHeight: 80 }}>
                      {p.items.map((i) => i.name).join(" · ")}
                    </Typography>
                    <Typography fontWeight={700} sx={{ mt: 1 }} data-estimate>
                      {tablesOk ? `≈ ${money(comboEstimate(p.items, Number(tables)))}` : "Nhập số bàn để xem giá"}
                    </Typography>
                  </CardContent>
                </CardActionArea>
              </Card>
            );
          })}
          <Card variant="outlined" data-package="custom" sx={{ borderColor: !chosen ? "primary.main" : "divider", borderWidth: !chosen ? 2 : 1 }}>
            <CardActionArea disabled={disabled} onClick={() => onChoosePackage(null)} sx={{ height: "100%", alignItems: "flex-start" }}>
              <CardContent>
                <Stack direction="row" sx={{ justifyContent: "space-between", alignItems: "center" }}>
                  <Typography fontWeight={700}>Tự chọn dịch vụ</Typography>
                  {!chosen && <Chip size="small" color="primary" label="Đang dùng" />}
                </Stack>
                <Typography variant="body2" color="text.secondary" sx={{ mt: 1 }}>Không theo combo: thêm từng dịch vụ từ danh mục.</Typography>
              </CardContent>
            </CardActionArea>
          </Card>
        </Box>
        {!hall && <Alert severity="info" sx={{ mb: 2 }}>Chọn sảnh và nhập số bàn ở mục 2 để chọn combo.</Alert>}

        {chosen && (
          <Stack direction={{ xs: "column", sm: "row" }} spacing={1} sx={{ mb: 2, alignItems: { sm: "center" }, justifyContent: "space-between" }}>
            <Typography variant="body2" id="comboStatus">
              Đang dùng <b>{chosen.name}</b> cho {tables} bàn
              {changes.dropped || changes.added ? ` · bỏ ${changes.dropped} dịch vụ · thêm ${changes.added} dịch vụ` : ""}.{" "}
              {editing ? "Bỏ tick để bỏ dịch vụ, sửa số lượng hoặc đơn giá, thêm dịch vụ ngoài combo." : "Danh sách đang khóa theo combo."}
            </Typography>
            <Button id="editPackageLines" variant={editing ? "contained" : "outlined"} startIcon={editing ? <CheckIcon /> : <EditIcon />} disabled={disabled}
              onClick={() => onEditing(!editing)}>
              {editing ? "Xong" : "Chỉnh sửa"}
            </Button>
          </Stack>
        )}

        {canEdit && (
          <Stack direction={{ xs: "column", sm: "row" }} spacing={1} sx={{ mb: 2 }}>
            <TextField select size="small" fullWidth label={chosen ? "Thêm dịch vụ ngoài combo" : "Chọn dịch vụ"} value={pick} onChange={(e) => setPick(e.target.value)}
              slotProps={{ select: { MenuProps: { slotProps: { paper: { sx: { maxHeight: 360 } } } } } }}>
              {available.map((c) => <MenuItem key={c.id} value={c.id}>{c.category} · {c.name} · {money(c.basePrice)}/{c.unit}</MenuItem>)}
            </TextField>
            <Button id="addServiceLine" variant="outlined" startIcon={<AddIcon />} disabled={!pick} onClick={add}>Thêm</Button>
          </Stack>
        )}

        <TableContainer>
          <Table size="small" id="serviceLines">
            <TableHead>
              <TableRow>
                {chosen && editing && <TableCell sx={{ width: 56 }}>Lấy</TableCell>}
                <TableCell>Dịch vụ</TableCell><TableCell>Số lượng</TableCell><TableCell>Đơn giá</TableCell><TableCell align="right">Thành tiền</TableCell><TableCell />
              </TableRow>
            </TableHead>
            <TableBody>
              {hall && (
                <TableRow id="hallContractLine" sx={{ verticalAlign: "top" }}>
                  {chosen && editing && <TableCell />}
                  <TableCell sx={{ minWidth: 160 }}><Typography fontWeight={600}>Thuê {hall.name}</Typography><Chip size="small" label={HALL_CATEGORY} /></TableCell>
                  <TableCell>1</TableCell>
                  <TableCell>{money(hallPrice)}<Typography variant="caption" color="text.secondary" component="p">Theo giá sảnh</Typography></TableCell>
                  <TableCell align="right" sx={{ whiteSpace: "nowrap" }}>{money(hallPrice)}</TableCell>
                  <TableCell />
                </TableRow>
              )}
              {lines.map((l) => {
                const dropped = l.included === false;
                const problem = dropped ? null : lineProblem(l, frames);
                const editable = canEdit && !dropped;
                return (
                  <TableRow key={l.catalogItemId} data-line={l.catalogItemId} data-dropped={dropped || undefined}
                    sx={{ verticalAlign: "top", ...(dropped ? { "& td": { color: "text.disabled" }, "& .line-name": { textDecoration: "line-through" } } : {}) }}>
                    {chosen && editing && (
                      <TableCell>
                        {l.fromPackage && <Checkbox checked={!dropped} onChange={(e) => tick(l.catalogItemId, e.target.checked)} slotProps={{ input: { "aria-label": `Lấy ${l.name}` } }} />}
                      </TableCell>
                    )}
                    <TableCell sx={{ minWidth: 160 }}>
                      <Typography fontWeight={600} className="line-name">{l.name}</Typography>
                      <Stack direction="row" spacing={0.5} sx={{ flexWrap: "wrap" }}>
                        <Chip size="small" label={l.category} />
                        {chosen && !l.fromPackage && <Chip size="small" color="success" variant="outlined" label="thêm ngoài combo" data-added />}
                        {chosen && dropped && <Chip size="small" variant="outlined" label="đã bỏ" data-dropped-chip />}
                        {chosen && l.fromPackage && !dropped && l.edited && <Chip size="small" color="warning" variant="outlined" label="đã chỉnh" data-edited />}
                      </Stack>
                    </TableCell>
                    <TableCell sx={{ width: 130 }}>
                      {editable ? (
                        <TextField size="small" type="number" value={l.quantity} helperText={l.perTable && !l.edited ? `${l.unit} · theo bàn` : l.unit}
                          slotProps={{ htmlInput: { min: 1, "aria-label": `Số lượng ${l.name}` } }} onChange={(e) => patch(l.catalogItemId, { quantity: e.target.value })} />
                      ) : (
                        <Typography variant="body2">{l.quantity} {l.unit}{l.perTable && !l.edited ? <Typography component="span" variant="caption" color="text.secondary"> ({l.baseQuantity}/bàn)</Typography> : null}</Typography>
                      )}
                    </TableCell>
                    <TableCell sx={{ width: 170 }}>
                      {editable ? (
                        <TextField size="small" value={l.unitPrice} error={!!problem} helperText={problem}
                          slotProps={{ htmlInput: { inputMode: "numeric", "aria-label": `Đơn giá ${l.name}` } }} onChange={(e) => patch(l.catalogItemId, { unitPrice: moneyInput(e.target.value) })} />
                      ) : (
                        <Typography variant="body2" color={problem ? "error" : undefined}>{money(l.unitPrice)}{problem ? ` · ${problem}` : ""}</Typography>
                      )}
                    </TableCell>
                    <TableCell align="right" sx={{ whiteSpace: "nowrap" }}>{dropped ? "—" : money(Number(l.quantity) * Number(l.unitPrice))}</TableCell>
                    <TableCell>
                      {canEdit && !l.fromPackage && <IconButton color="error" aria-label={`Bỏ ${l.name}`} onClick={() => onChange(lines.filter((x) => x !== l))}><DeleteIcon /></IconButton>}
                    </TableCell>
                  </TableRow>
                );
              })}
              {!hall && lines.length === 0 && <TableRow><TableCell colSpan={6} align="center" sx={{ py: 3 }}>Chưa chọn sảnh và dịch vụ.</TableCell></TableRow>}
            </TableBody>
            <TableFooter>
              <TableRow>
                <TableCell colSpan={chosen && editing ? 4 : 3} align="right"><b>Giá trị hợp đồng</b></TableCell>
                <TableCell align="right" id="contractValueTotal"><b>{money(contractValue(signedLines(lines), hallPrice))}</b></TableCell><TableCell />
              </TableRow>
            </TableFooter>
          </Table>
        </TableContainer>
        {error && <Alert severity="error" sx={{ mt: 1 }}>{error}</Alert>}
      </CardContent>
    </Card>
  );
}
