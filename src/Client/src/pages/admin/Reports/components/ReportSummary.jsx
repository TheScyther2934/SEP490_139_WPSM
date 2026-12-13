import { Box } from "@mui/material";
import StatCard from "../../../../components/StatCard";
import useOfficePaths from "../../../../hooks/useOfficePaths";
import { percent, shortMoney } from "../../../../utils/format";

// A-09 headline numbers; each tile opens its detailed report with the same range.
export default function ReportSummary({ report, query }) {
  const A = useOfficePaths();
  return (
    <Box sx={{ display: "grid", gap: 2, gridTemplateColumns: { sm: "repeat(2, 1fr)", lg: "repeat(4, 1fr)" } }}>
      <StatCard label="Công suất sảnh" value={percent(report.utilization)} to={`${A.hallUtilization}${query}`} />
      <StatCard label="Doanh thu thuần (đã thu)" value={shortMoney(report.netRevenue)} to={`${A.netRevenue}${query}`} />
      <StatCard label="Phát sinh khách đã xác nhận" value={report.addonsConfirmed} to={`${A.addonStatistics}${query}`} />
      <StatCard label="Lợi nhuận dự kiến" value={shortMoney(report.netProfit)} to={`${A.netRevenue}${query}`} />
    </Box>
  );
}
