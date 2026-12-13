import { Box, Typography } from "@mui/material";
import BarChart from "../../../../components/reports/BarChart";
import { ChartWithTable } from "../../../../components/reports/ReportLayout";
import { money, monthVi, shortMoney } from "../../../../utils/format";

const sum = (key) => (rows) => money(rows.reduce((s, r) => s + (Number(r[key]) || 0), 0));
const profitColor = (value) => (value >= 0 ? "success.main" : "error.main");

// Contract value, addons, supplier cost and net profit follow the wedding date; "Đã thu" follows the day the money came in.
const COLUMNS = [
  { label: "Tháng", value: (r) => monthVi(r.month) },
  { label: "Giá trị hợp đồng", align: "right", value: (r) => money(r.contractValue), total: sum("contractValue") },
  { label: "Phát sinh đã xác nhận", align: "right", value: (r) => money(r.addonValue), total: sum("addonValue") },
  { label: "Đã thu (theo ngày thu)", align: "right", value: (r) => money(r.received), total: sum("received") },
  { label: "Còn phải thu", align: "right", value: (r) => money(r.outstanding), total: sum("outstanding") },
  { label: "Chi phí nhà cung cấp", align: "right", value: (r) => money(r.supplierCost), total: sum("supplierCost") },
  {
    label: "Lợi nhuận dự kiến", align: "right",
    value: (r) => <Box component="span" sx={{ fontWeight: 600, color: profitColor(r.netProfit) }}>{money(r.netProfit)}</Box>,
    total: (rows) => {
      const value = rows.reduce((s, r) => s + (Number(r.netProfit) || 0), 0);
      return <Box component="span" sx={{ color: profitColor(value) }}>{money(value)}</Box>;
    },
  },
];

export default function NetRevenueReport({ report }) {
  return (
    <>
      <ChartWithTable
        chartTitle="Doanh thu đã thu theo tháng"
        chart={<BarChart label="Doanh thu đã thu theo tháng" bars={report.revenue.map((r) => ({ label: monthVi(r.month), value: r.received }))} format={shortMoney} />}
        columns={COLUMNS}
        rows={report.revenue}
        total
      />
      <Typography variant="body2" color="text.secondary" sx={{ mt: 1 }}>
        Giá trị hợp đồng, phát sinh, chi phí nhà cung cấp và lợi nhuận dự kiến tính theo ngày cưới; "Đã thu" tính theo ngày nhận tiền
        (tiền cọc thu trước nằm ở tháng thu). Chi phí nhà cung cấp gồm cả khoản đã chi và chưa chi (Due), không phải dòng tiền thực tế
        theo ngày chi — lợi nhuận dự kiến có thể âm nếu chi phí vượt doanh thu.
      </Typography>
    </>
  );
}
