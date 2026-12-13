import { ThemeProvider } from "@mui/material/styles";
import DashboardIcon from "@mui/icons-material/Dashboard";
import CategoryIcon from "@mui/icons-material/Category";
import PriceChangeIcon from "@mui/icons-material/PriceChange";
import GavelIcon from "@mui/icons-material/Gavel";
import AssessmentIcon from "@mui/icons-material/Assessment";
import FolderSharedIcon from "@mui/icons-material/FolderShared";
import WarningIcon from "@mui/icons-material/Warning";
import ReportProblemIcon from "@mui/icons-material/ReportProblem";
import AssignmentIndIcon from "@mui/icons-material/AssignmentInd";
import RuleIcon from "@mui/icons-material/Rule";
import ManageAccountsIcon from "@mui/icons-material/ManageAccounts";
import HistoryIcon from "@mui/icons-material/History";
import MeetingRoomIcon from "@mui/icons-material/MeetingRoom";
import MenuBookIcon from "@mui/icons-material/MenuBook";
import Inventory2Icon from "@mui/icons-material/Inventory2";
import BuildIcon from "@mui/icons-material/Build";
import LocalShippingIcon from "@mui/icons-material/LocalShipping";
import AccountBalanceIcon from "@mui/icons-material/AccountBalance";
import LinkIcon from "@mui/icons-material/Link";
import LabelIcon from "@mui/icons-material/Label";
import PaidIcon from "@mui/icons-material/Paid";
import DescriptionIcon from "@mui/icons-material/Description";
import ReceiptLongIcon from "@mui/icons-material/ReceiptLong";
import TopNavShell from "./TopNavShell";
import adminTheme, { NAVY } from "../adminTheme";
import { PATHS } from "../routes/paths";

const A = PATHS.admin;
// Order of the A-01 navigation (SRS 10.1): catalog → price frames → policies → reports → monitoring screens.
// "Danh mục" matches the Accountant menu's own "Danh mục" group label-for-label and icon-for-icon (same 8 read-only
// screens there) so both navbars look alike wherever they share a screen.
const ITEMS = [
  { label: "Tổng quan", icon: DashboardIcon, to: A.dashboard },
  { label: "Hợp đồng", icon: DescriptionIcon, to: A.contracts },
  { label: "Sự kiện", icon: FolderSharedIcon, to: A.projects },
  {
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
  { label: "Báo cáo", icon: AssessmentIcon, to: A.reports },
  {
    label: "Giám sát", icon: WarningIcon, children: [
      { label: "Việc trễ hạn", icon: WarningIcon, to: A.overdueAlerts },
      { label: "Khiếu nại", icon: ReportProblemIcon, to: A.complaints },
      { label: "Yêu cầu đặc biệt", icon: RuleIcon, to: A.exceptionRequests },
      { label: "Phân công quản lý", icon: AssignmentIndIcon, to: A.assignments },
    ],
  },
  {
    label: "Thanh toán", icon: ReceiptLongIcon, children: [
      { label: "Tất toán", icon: ReceiptLongIcon, to: A.settlements },
      { label: "Vấn đề thanh toán", icon: ReportProblemIcon, to: A.paymentIssues },
      { label: "Chi phí nhà cung cấp", icon: PaidIcon, to: A.supplierPayments },
      { label: "Nhật ký thanh toán", icon: ReceiptLongIcon, to: A.paymentLogs },
      { label: "Tài khoản nhận tiền", icon: AccountBalanceIcon, to: A.paymentAccount },
      { label: "Kết nối SePay", icon: LinkIcon, to: A.sepayConnection },
    ],
  },
  {
    label: "Hệ thống", icon: ManageAccountsIcon, children: [
      { label: "Tài khoản", icon: ManageAccountsIcon, to: A.accounts },
      { label: "Nhật ký hệ thống", icon: HistoryIcon, to: A.auditLogs },
    ],
  },
];

export default function AdminLayout() {
  return (
    <ThemeProvider theme={adminTheme}>
      <TopNavShell brand="WPSM" items={ITEMS} barColor={NAVY} />
    </ThemeProvider>
  );
}
