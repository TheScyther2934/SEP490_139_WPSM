import { isoDate, money, moneyInput } from "../../../utils/format";
import { PHONE_MESSAGE, isValidPhone } from "../../../utils/phone";

const EMAIL = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
export const RECEIPT_MAX_BYTES = 10 * 1024 * 1024;

const addDays = (days) => { const d = new Date(); d.setDate(d.getDate() + days); return isoDate(d); };
// Stage 1: the wedding must be between BookingMinDays and BookingMaxDays away (15–90 by default).
export const bookingWindow = (policy) => ({ min: addDays(policy?.bookingMinDays ?? 15), max: addDays(policy?.bookingMaxDays ?? 90) });

// The hall rent is always part of the contract: the API adds one line at the hall's price (Hall.BasePrice), the form shows it read-only.
export const HALL_CATEGORY = "Sảnh";
export const hallPriceOf = (halls, name) => Number(halls.find((h) => h.name === name)?.basePrice ?? 0);
export const contractValue = (lines, hallPrice = 0) =>
  Number(hallPrice || 0) + lines.reduce((sum, l) => sum + Number(l.quantity || 0) * Number(l.unitPrice || 0), 0);
export const requiredDeposit = (lines, policy, hallPrice = 0) => Math.round((contractValue(lines, hallPrice) * (policy?.depositRatio ?? 30)) / 100);

// Tables follow the hall capacity at 10 guests a table (the API sends minTables / maxTables with each hall).
export const tableRange = (hall) => (hall ? { min: hall.minTables, max: hall.maxTables } : null);
export const tablesValid = (hall, tables) => {
  const range = tableRange(hall);
  const n = Number(tables);
  return !!range && Number.isInteger(n) && n >= range.min && n <= range.max;
};

// The lines of a combo for a number of tables: per-table lines multiply, prices are today's default prices. Every line starts ticked
// (included); unticking keeps it on screen, struck through, so it can be ticked again.
export const packageLines = (pkg, tables) => pkg.items.map((i) => ({
  catalogItemId: i.catalogItemId, name: i.name, category: i.category, unit: i.unit, description: i.name,
  quantity: i.perTable ? i.quantity * tables : i.quantity, unitPrice: i.unitPrice, perTable: i.perTable, baseQuantity: i.quantity,
  fromPackage: true, included: true, edited: false,
}));
// The lines that are signed: everything except the combo lines unticked.
export const signedLines = (lines) => lines.filter((l) => l.included !== false);
// What the Manager changed from the combo: services dropped, services added.
export const comboChanges = (lines) => ({ dropped: lines.filter((l) => l.fromPackage && l.included === false).length, added: lines.filter((l) => !l.fromPackage).length });
// When the tables change, per-table lines follow unless the Manager edited them.
export const retable = (lines, tables) => lines.map((l) => (l.perTable && !l.edited && l.baseQuantity ? { ...l, quantity: l.baseQuantity * tables } : l));

export function validateReceipt(file) {
  if (!file) return null;
  if (file.size <= 0 || file.size > RECEIPT_MAX_BYTES || !/\.(pdf|jpe?g|png|heic|heif|webp|avif)$/i.test(file.name))
    return "Biên nhận phải là PDF hoặc ảnh (JPG, PNG, HEIC của iPhone, WebP), tối đa 10 MB.";
  return null;
}

export const lineProblem = (line, frames) => {
  if (!Number.isInteger(Number(line.quantity)) || Number(line.quantity) < 1) return "Số lượng phải là số nguyên dương.";
  const frame = frames.find((f) => Number(f.catalogItemId) === Number(line.catalogItemId));
  if (frame && (line.unitPrice < frame.minPrice || line.unitPrice > frame.maxPrice)) return `Đơn giá trong khoảng ${money(frame.minPrice)} – ${money(frame.maxPrice)}.`;
  return null;
};

// New event (stage 1): customer, hall / date / slot inside the booking window, chosen services, deposit and receipt.
export function validateProject(form, policy, slots, frames, hallPrice = 0, hall = null) {
  const errors = {};
  if (!form.coupleName.trim()) errors.coupleName = "Trường Họ và tên là bắt buộc.";
  else if (form.coupleName.trim().length > 100) errors.coupleName = "Họ và tên tối đa 100 ký tự.";
  if (!form.customerEmail.trim()) errors.customerEmail = "Trường Email là bắt buộc.";
  else if (!EMAIL.test(form.customerEmail.trim())) errors.customerEmail = "Email không đúng định dạng.";
  if (!form.customerPhone.trim()) errors.customerPhone = "Trường Số điện thoại là bắt buộc.";
  else if (!isValidPhone(form.customerPhone)) errors.customerPhone = PHONE_MESSAGE;
  if (!form.hall) errors.hall = "Trường Sảnh là bắt buộc.";
  else if (!String(form.tableCount).trim()) errors.tableCount = "Trường Số bàn là bắt buộc.";
  else if (!tablesValid(hall, form.tableCount)) errors.tableCount = `Số bàn phải từ ${hall?.minTables} đến ${hall?.maxTables} (10 khách một bàn).`;
  const window = bookingWindow(policy);
  if (!form.eventDate) errors.eventDate = "Trường Ngày cưới là bắt buộc.";
  else if (form.eventDate < window.min) errors.eventDate = `Ngày cưới phải cách hôm nay ít nhất ${policy?.bookingMinDays ?? 15} ngày.`;
  else if (form.eventDate > window.max) errors.eventDate = `Chỉ nhận ký hợp đồng trước ngày cưới tối đa ${policy?.bookingMaxDays ?? 90} ngày.`;
  if (!form.slot) errors.slot = "Vui lòng chọn ca tiệc còn trống.";
  else if (!slots.some((s) => s.slotName === form.slot && s.available)) errors.slot = "Ca tiệc này đã được đặt vào ngày đã chọn.";
  const lines = signedLines(form.lines);
  if (lines.some((l) => lineProblem(l, frames))) errors.lines = "Có dòng dịch vụ chưa hợp lệ.";
  const value = contractValue(lines, hallPrice);
  const minimum = requiredDeposit(lines, policy, hallPrice);
  const deposit = moneyInput(form.depositAmount);
  if (value <= 0) errors.lines = errors.lines ?? "Giá trị hợp đồng phải lớn hơn 0.";
  else if (deposit < minimum) errors.depositAmount = `Tiền đặt cọc tối thiểu ${money(minimum)}.`;
  else if (deposit > value) errors.depositAmount = "Tiền đặt cọc không được vượt giá trị hợp đồng.";
  if (form.paymentMethod === "Bank" && !form.receipt) errors.receipt = "Vui lòng chọn biên nhận chuyển khoản.";
  else if (validateReceipt(form.receipt)) errors.receipt = validateReceipt(form.receipt);
  return errors;
}
