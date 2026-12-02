import ReportLayout from "../../../components/reports/ReportLayout";
import { useReportRange } from "../../../components/reports/useReportRange";
import NetRevenueReport from "./components/NetRevenueReport";
import CustomerRevenueTable from "./components/CustomerRevenueTable";

// A-11: monthly net revenue, then what each customer owes for the weddings in the range.
export default function NetRevenue() {
  const { from, to, valid } = useReportRange();
  return (
    <ReportLayout code="A-11" title="Doanh thu thuần" render={(report) => (
      <>
        <NetRevenueReport report={report} />
        {valid && <CustomerRevenueTable from={from} to={to} />}
      </>
    )} />
  );
}
