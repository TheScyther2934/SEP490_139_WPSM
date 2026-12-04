import { ThemeProvider } from "@mui/material/styles";
import DashboardIcon from "@mui/icons-material/Dashboard";
import CategoryIcon from "@mui/icons-material/Category";
import PriceChangeIcon from "@mui/icons-material/PriceChange";
import GavelIcon from "@mui/icons-material/Gavel";
import AssessmentIcon from "@mui/icons-material/Assessment";
import FolderSharedIcon from "@mui/icons-material/FolderShared";
import WarningIcon from "@mui/icons-material/Warning";
import ReportProblemIcon from "@mui/icons-material/ReportProblem";
import RuleIcon from "@mui/icons-material/Rule";
import ManageAccountsIcon from "@mui/icons-material/ManageAccounts";
import HistoryIcon from "@mui/icons-material/History";
import MeetingRoomIcon from "@mui/icons-material/MeetingRoom";
import Inventory2Icon from "@mui/icons-material/Inventory2";
import AccountBalanceIcon from "@mui/icons-material/AccountBalance";
import LinkIcon from "@mui/icons-material/Link";
import DescriptionIcon from "@mui/icons-material/Description";
import ReceiptLongIcon from "@mui/icons-material/ReceiptLong";
import { useSelector } from "react-redux";
import { selectUser } from "../store/authSlice";
import TopNavShell from "./TopNavShell";
import adminTheme, { NAVY } from "../adminTheme";
import { PATHS } from "../routes/paths";

const A = PATHS.admin;
// Order of the A-01 navigation (SRS 10.1): catalog → price frames → policies → reports → monitoring screens.
const ITEMS = [
  { label: "Tổng quan", icon: DashboardIcon, to: A.dashboard },
  { label: "Hợp đồng", icon: DescriptionIcon, to: A.contracts },
  { label: "Sự kiện", icon: FolderSharedIcon, to: A.projects },
  { label: "Sảnh tiệc", icon: MeetingRoomIcon, to: A.halls },
  { label: "Bảng dịch vụ", icon: CategoryIcon, to: A.catalog },
  { label: "Combo", icon: Inventory2Icon, to: A.packages },
  { label: "Khung giá", icon: PriceChangeIcon, to: A.priceFrames },
  { label: "Chính sách", icon: GavelIcon, to: A.policies },
  { label: "Báo cáo", icon: AssessmentIcon, to: A.reports },
  {
    label: "Giám sát", icon: WarningIcon, children: [
      { label: "Việc trễ hạn", icon: WarningIcon, to: A.overdueAlerts },
      { label: "Khiếu nại", icon: ReportProblemIcon, to: A.complaints },
      { label: "Yêu cầu đặc biệt", icon: RuleIcon, to: A.exceptionRequests },
    ],
  },
  {
    label: "Thanh toán", icon: ReceiptLongIcon, children: [
      { label: "Nhật ký thanh toán", icon: ReceiptLongIcon, to: A.paymentLogs },
      { label: "Tài khoản nhận tiền", icon: AccountBalanceIcon, to: A.paymentAccount },
      { label: "Kết nối SePay", icon: LinkIcon, to: A.sepayConnection, superAdmin: true },
    ],
  },
  // Super Admin only (the API refuses the others too).
  {
    label: "Hệ thống", icon: ManageAccountsIcon, superAdmin: true, children: [
      { label: "Tài khoản", icon: ManageAccountsIcon, to: A.accounts },
      { label: "Nhật ký hệ thống", icon: HistoryIcon, to: A.auditLogs },
    ],
  },
];

export default function AdminLayout() {
  const user = useSelector(selectUser);
  // Super Admin entries are hidden from accountants, as whole groups or single children.
  const allowed = (item) => !item.superAdmin || user?.isSuperAdmin;
  const items = ITEMS.filter(allowed).map((item) => (item.children ? { ...item, children: item.children.filter(allowed) } : item));
  return (
    <ThemeProvider theme={adminTheme}>
      <TopNavShell brand="WPSM" items={items} barColor={NAVY} />
    </ThemeProvider>
  );
}
