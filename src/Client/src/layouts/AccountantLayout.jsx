import { ThemeProvider } from "@mui/material/styles";
import DescriptionIcon from "@mui/icons-material/Description";
import FolderSharedIcon from "@mui/icons-material/FolderShared";
import AssessmentIcon from "@mui/icons-material/Assessment";
import ReceiptLongIcon from "@mui/icons-material/ReceiptLong";
import AccountBalanceIcon from "@mui/icons-material/AccountBalance";
import PriceCheckIcon from "@mui/icons-material/PriceCheck";
import ReportProblemIcon from "@mui/icons-material/ReportProblem";
import AssignmentIndIcon from "@mui/icons-material/AssignmentInd";
import TopNavShell from "./TopNavShell";
import adminTheme, { NAVY } from "../adminTheme";
import { PATHS } from "../routes/paths";

const A = PATHS.accountant;
// The Accountant: contracts and deposits first, then the events and money they follow.
const ITEMS = [
  { label: "Hợp đồng", icon: DescriptionIcon, to: A.contracts },
  { label: "Tất toán", icon: PriceCheckIcon, to: A.settlements },
  { label: "Vấn đề thanh toán", icon: ReportProblemIcon, to: A.paymentIssues },
  { label: "Sự kiện", icon: FolderSharedIcon, to: A.projects },
  { label: "Phân công", icon: AssignmentIndIcon, to: A.assignments },
  { label: "Báo cáo", icon: AssessmentIcon, to: A.reports },
  {
    label: "Thanh toán", icon: ReceiptLongIcon, children: [
      { label: "Nhật ký thanh toán", icon: ReceiptLongIcon, to: A.paymentLogs },
      { label: "Tài khoản nhận tiền", icon: AccountBalanceIcon, to: A.paymentAccount },
    ],
  },
];

export default function AccountantLayout() {
  return (
    <ThemeProvider theme={adminTheme}>
      <TopNavShell brand="WPSM · Kế toán" items={ITEMS} barColor={NAVY} />
    </ThemeProvider>
  );
}
