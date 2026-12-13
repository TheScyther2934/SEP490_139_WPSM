import { ThemeProvider } from "@mui/material/styles";
import DescriptionIcon from "@mui/icons-material/Description";
import FolderSharedIcon from "@mui/icons-material/FolderShared";
import AssessmentIcon from "@mui/icons-material/Assessment";
import ReceiptLongIcon from "@mui/icons-material/ReceiptLong";
import AccountBalanceIcon from "@mui/icons-material/AccountBalance";
import ReportProblemIcon from "@mui/icons-material/ReportProblem";
import AssignmentIndIcon from "@mui/icons-material/AssignmentInd";
import MenuBookIcon from "@mui/icons-material/MenuBook";
import CategoryIcon from "@mui/icons-material/Category";
import LabelIcon from "@mui/icons-material/Label";
import Inventory2Icon from "@mui/icons-material/Inventory2";
import PriceChangeIcon from "@mui/icons-material/PriceChange";
import MeetingRoomIcon from "@mui/icons-material/MeetingRoom";
import GavelIcon from "@mui/icons-material/Gavel";
import LocalShippingIcon from "@mui/icons-material/LocalShipping";
import BuildIcon from "@mui/icons-material/Build";
import PaidIcon from "@mui/icons-material/Paid";
import TopNavShell from "./TopNavShell";
import adminTheme, { NAVY } from "../adminTheme";
import { PATHS } from "../routes/paths";

const A = PATHS.accountant;
// The Accountant: contracts and deposits first, then the events and money they follow.
// "Danh mục" matches the Admin menu's own "Danh mục" group label-for-label and icon-for-icon (same 8 screens there,
// just read-only here) so both navbars look alike wherever they share a screen.
const ITEMS = [
  { label: "Hợp đồng", icon: DescriptionIcon, to: A.contracts },
  { label: "Sự kiện", icon: FolderSharedIcon, to: A.projects },
  { label: "Phân công", icon: AssignmentIndIcon, to: A.assignments },
  { label: "Báo cáo", icon: AssessmentIcon, to: A.reports },
  {
    // Read-only for the Accountant (ACC-CATALOG-ACCESS, HALLS-ACCOUNTANT-ACCESS, ACC-POLICIES-SUPPLIERS-ACCESS). The Admin edits them.
    label: "Danh mục", icon: MenuBookIcon, children: [
      { label: "Bảng dịch vụ", icon: CategoryIcon, to: A.catalog },
      { label: "Loại dịch vụ", icon: LabelIcon, to: A.serviceCategories },
      { label: "Combo dịch vụ", icon: Inventory2Icon, to: A.packages },
      { label: "Khung giá", icon: PriceChangeIcon, to: A.priceFrames },
      { label: "Sảnh tiệc", icon: MeetingRoomIcon, to: A.halls },
      { label: "Nhà cung cấp", icon: LocalShippingIcon, to: A.suppliers },
      { label: "Tài nguyên", icon: BuildIcon, to: A.resources },
      { label: "Chính sách", icon: GavelIcon, to: A.policies },
    ],
  },
  {
    label: "Thanh toán", icon: ReceiptLongIcon, children: [
      { label: "Tất toán", icon: ReceiptLongIcon, to: A.settlements },
      { label: "Vấn đề thanh toán", icon: ReportProblemIcon, to: A.paymentIssues },
      { label: "Chi phí nhà cung cấp", icon: PaidIcon, to: A.supplierPayments },
      { label: "Nhật ký thanh toán", icon: ReceiptLongIcon, to: A.paymentLogs },
      { label: "Tài khoản nhận tiền", icon: AccountBalanceIcon, to: A.paymentAccount },
    ],
  },
];

export default function AccountantLayout() {
  return (
    <ThemeProvider theme={adminTheme}>
      <TopNavShell brand="WPSM" items={ITEMS} barColor={NAVY} />
    </ThemeProvider>
  );
}
