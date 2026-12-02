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
import TopNavShell from "./TopNavShell";
import adminTheme, { NAVY } from "../adminTheme";
import { PATHS } from "../routes/paths";

const A = PATHS.admin;
// Order of the A-01 navigation (SRS 10.1): catalog → price frames → policies → reports → monitoring screens.
const ITEMS = [
  { label: "Tổng quan", icon: DashboardIcon, to: A.dashboard },
  { label: "Sự kiện", icon: FolderSharedIcon, to: A.projects },
  { label: "Sảnh tiệc", icon: MeetingRoomIcon, to: A.halls },
  { label: "Bảng dịch vụ", icon: CategoryIcon, to: A.catalog },
  { label: "Combo", icon: Inventory2Icon, to: A.packages },
  { label: "Khung giá", icon: PriceChangeIcon, to: A.priceFrames },
  { label: "Chính sách", icon: GavelIcon, to: A.policies },
  { label: "Báo cáo", icon: AssessmentIcon, to: A.reports },
  { label: "Việc trễ hạn", icon: WarningIcon, to: A.overdueAlerts },
  { label: "Khiếu nại", icon: ReportProblemIcon, to: A.complaints },
  { label: "Yêu cầu đặc biệt", icon: RuleIcon, to: A.exceptionRequests },
  { label: "Tài khoản", icon: ManageAccountsIcon, to: A.accounts },
  { label: "Nhật ký", icon: HistoryIcon, to: A.auditLogs },
];

export default function AdminLayout() {
  return (
    <ThemeProvider theme={adminTheme}>
      <TopNavShell brand="WPSM" items={ITEMS} barColor={NAVY} />
    </ThemeProvider>
  );
}
