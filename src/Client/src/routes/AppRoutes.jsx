import { Navigate, Route, Routes } from "react-router-dom";
import { useSelector } from "react-redux";
import RequireRole from "./RequireRole";
import { PATHS, ROLES, homeFor } from "./paths";
import { selectAuth } from "../store/authSlice";
import AuthLayout from "../layouts/AuthLayout";
import AdminLayout from "../layouts/AdminLayout";
import AccountantLayout from "../layouts/AccountantLayout";
import ManagerLayout from "../layouts/ManagerLayout";
import CustomerLayout from "../layouts/CustomerLayout";
import ProjectLayout from "../layouts/ProjectLayout";
import RoleLayout from "../layouts/RoleLayout";

import Login from "../pages/auth/Login";
import Profile from "../pages/auth/Profile";
import ChangePassword from "../pages/auth/ChangePassword";
import Notifications from "../pages/common/Notifications";
import Forbidden from "../pages/errors/Forbidden";
import NotFound from "../pages/errors/NotFound";

import AdminDashboard from "../pages/admin/Dashboard";
import Catalog from "../pages/admin/Catalog";
import Accounts from "../pages/admin/Accounts";
import Halls from "../pages/admin/Halls";
import Resources from "../pages/admin/Resources";
import AdminSuppliers from "../pages/admin/Suppliers";
import Packages from "../pages/admin/Packages";
import ServiceCategories from "../pages/admin/ServiceCategories";
import CoordinationTaskRules from "../pages/admin/CoordinationTaskRules";
import PriceFrames from "../pages/admin/PriceFrames";
import Policies from "../pages/admin/Policies";
import Reports from "../pages/admin/Reports";
import HallUtilization from "../pages/admin/HallUtilization";
import NetRevenue from "../pages/admin/NetRevenue";
import AdminProjects from "../pages/admin/Projects";
import AdminProjectDetail from "../pages/admin/ProjectDetail";
import AuditLogs from "../pages/admin/AuditLogs";
import PaymentAccount from "../pages/admin/PaymentAccount";
import PaymentLogs from "../pages/admin/PaymentLogs";
import Contracts from "../pages/admin/Contracts";
import ContractEditor from "../pages/admin/ContractEditor";
import ContractDetail from "../pages/admin/ContractDetail";
import Settlements from "../pages/admin/Settlements";
import SettlementDetail from "../pages/admin/SettlementDetail";
import PaymentIssues from "../pages/admin/PaymentIssues";
import Assignments from "../pages/admin/Assignments";
import PaymentIssueDetail from "../pages/admin/PaymentIssueDetail";
import SepayConnection from "../pages/admin/SepayConnection";
import PhotoAudit from "../pages/admin/PhotoAudit";
import AdminOverdueAlerts from "../pages/admin/OverdueAlerts";
import EscalatedComplaints from "../pages/admin/EscalatedComplaints";
import ExceptionRequests from "../pages/admin/ExceptionRequests";

import ManagerDashboard from "../pages/manager/Dashboard";
import Projects from "../pages/manager/Projects";
import CreateProject from "../pages/manager/CreateProject";
import ProjectHub from "../pages/manager/ProjectHub";
import ProjectResources from "../pages/manager/ProjectResources";
import Addons from "../pages/manager/Addons";
import Suppliers from "../pages/manager/Suppliers";
import BookedEvent from "../pages/customer/BookedEvent";
import AddonStatistics from "../pages/admin/AddonStatistics";
import Specification from "../pages/manager/Specification";
import Beo from "../pages/manager/Beo";
import DepartmentSheets from "../pages/manager/DepartmentSheets";
import ManagerPayments from "../pages/manager/Payments";
import SettlementReceipt from "../pages/manager/SettlementReceipt";
import DayOfBoard from "../pages/manager/DayOfBoard";
import ManagerComplaints from "../pages/manager/Complaints";
import ComplaintDetail from "../pages/manager/ComplaintDetail";
import ResourceCalendar from "../pages/manager/ResourceCalendar";
import ConflictDetail from "../pages/manager/ConflictDetail";
import ManagerOverdueAlerts from "../pages/manager/OverdueAlerts";

import Overview from "../pages/customer/Overview";
import PendingContracts from "../pages/customer/PendingContracts";
import CustomerPayments from "../pages/customer/Payments";
import LivePhotos from "../pages/customer/LivePhotos";
import PostEvent from "../pages/customer/PostEvent";
import Ratings from "../pages/customer/Ratings";
import CustomerComplaints from "../pages/customer/Complaints";
import CreateComplaint from "../pages/customer/CreateComplaint";
import ComplaintStatus from "../pages/customer/ComplaintStatus";

function Home() {
  const { status, user } = useSelector(selectAuth);
  return <Navigate to={status === "authenticated" ? homeFor(user.role) : PATHS.login} replace />;
}

// One branch per role: each has its own layout and is guarded by RequireRole.
// Dialogs open on their parent page and have no URL.
export default function AppRoutes() {
  return (
    <Routes>
      <Route path="/" element={<Home />} />

      <Route element={<AuthLayout />}>
        <Route path="/login" element={<Login />} />
        <Route path="/change-password" element={<RequireRole allowPasswordChange><ChangePassword /></RequireRole>} />
      </Route>

      <Route element={<RequireRole><RoleLayout /></RequireRole>}>
        <Route path="/profile" element={<Profile />} />
        <Route path="/notifications" element={<RequireRole roles={[ROLES.ADMIN, ROLES.ACCOUNTANT, ROLES.MANAGER, ROLES.CUSTOMER]}><Notifications /></RequireRole>} />
        <Route path="/403" element={<Forbidden />} />
      </Route>

      <Route path="/admin" element={<RequireRole roles={[ROLES.ADMIN]}><AdminLayout /></RequireRole>}>
        <Route index element={<Navigate to="dashboard" replace />} />
        <Route path="dashboard" element={<AdminDashboard />} />
        <Route path="catalog" element={<Catalog />} />
        <Route path="service-categories" element={<ServiceCategories />} />
        <Route path="coordination-task-rules" element={<CoordinationTaskRules />} />
        <Route path="packages" element={<Packages />} />
        <Route path="price-frames" element={<PriceFrames />} />
        <Route path="policies" element={<Policies />} />
        <Route path="reports">
          <Route index element={<Reports />} />
          <Route path="hall-utilization" element={<HallUtilization />} />
          <Route path="net-revenue" element={<NetRevenue />} />
          <Route path="addons" element={<AddonStatistics />} />
        </Route>
        <Route path="contracts" element={<Contracts />} />
        <Route path="contracts/:id" element={<ContractDetail />} />
        <Route path="settlements" element={<Settlements />} />
        <Route path="settlements/:id" element={<SettlementDetail />} />
        <Route path="payment-issues" element={<PaymentIssues />} />
        <Route path="assignments" element={<Assignments />} />
        <Route path="payment-issues/:id" element={<PaymentIssueDetail />} />
        <Route path="projects" element={<AdminProjects />} />
        <Route path="projects/:projectCode" element={<AdminProjectDetail />} />
        <Route path="photos/:photoId" element={<PhotoAudit />} />
        <Route path="overdue-alerts" element={<AdminOverdueAlerts />} />
        <Route path="complaints" element={<EscalatedComplaints />} />
        <Route path="exception-requests" element={<ExceptionRequests />} />
        <Route path="accounts" element={<Accounts />} />
        <Route path="halls" element={<Halls />} />
        <Route path="resources" element={<Resources />} />
        <Route path="suppliers" element={<AdminSuppliers />} />
        <Route path="audit-logs" element={<AuditLogs />} />
        <Route path="payment-account" element={<PaymentAccount />} />
        <Route path="payment-logs" element={<PaymentLogs />} />
        <Route path="sepay-connection" element={<SepayConnection />} />
        <Route path="*" element={<NotFound />} />
      </Route>

      <Route path="/accountant" element={<RequireRole roles={[ROLES.ACCOUNTANT]}><AccountantLayout /></RequireRole>}>
        <Route index element={<Navigate to="contracts" replace />} />
        <Route path="contracts" element={<Contracts />} />
        <Route path="contracts/new" element={<ContractEditor />} />
        <Route path="contracts/:id" element={<ContractDetail />} />
        <Route path="contracts/:id/edit" element={<ContractEditor />} />
        <Route path="settlements" element={<Settlements />} />
        <Route path="settlements/:id" element={<SettlementDetail />} />
        <Route path="payment-issues" element={<PaymentIssues />} />
        <Route path="assignments" element={<Assignments />} />
        <Route path="payment-issues/:id" element={<PaymentIssueDetail />} />
        <Route path="projects" element={<AdminProjects />} />
        <Route path="projects/:projectCode" element={<AdminProjectDetail />} />
        <Route path="photos/:photoId" element={<PhotoAudit />} />
        <Route path="reports">
          <Route index element={<Reports />} />
          <Route path="hall-utilization" element={<HallUtilization />} />
          <Route path="net-revenue" element={<NetRevenue />} />
          <Route path="addons" element={<AddonStatistics />} />
        </Route>
        <Route path="payment-account" element={<PaymentAccount />} />
        <Route path="payment-logs" element={<PaymentLogs />} />
        <Route path="catalog" element={<Catalog />} />
        <Route path="packages" element={<Packages />} />
        <Route path="price-frames" element={<PriceFrames />} />
        <Route path="halls" element={<Halls />} />
        <Route path="*" element={<NotFound />} />
      </Route>

      <Route path="/manager" element={<RequireRole roles={[ROLES.MANAGER]}><ManagerLayout /></RequireRole>}>
        <Route index element={<Navigate to="dashboard" replace />} />
        <Route path="dashboard" element={<ManagerDashboard />} />
        <Route path="projects" element={<Projects />} />
        <Route path="projects/new" element={<CreateProject />} />
        <Route path="projects/:projectCode" element={<ProjectLayout />}>
          <Route index element={<ProjectHub />} />
          <Route path="specification" element={<Specification />} />
          <Route path="addons" element={<Addons />} />
          <Route path="suppliers" element={<Suppliers />} />
          <Route path="beo" element={<Beo />} />
          <Route path="beo/department-sheets" element={<DepartmentSheets />} />
          <Route path="payments" element={<ManagerPayments />} />
          <Route path="payments/settlement-receipt" element={<SettlementReceipt />} />
          <Route path="day-of" element={<DayOfBoard />} />
          <Route path="resources" element={<ProjectResources />} />
          <Route path="complaints" element={<ManagerComplaints />} />
          <Route path="complaints/:complaintCode" element={<ComplaintDetail />} />
        </Route>
        <Route path="resource-calendar" element={<ResourceCalendar />} />
        <Route path="resource-calendar/conflicts/:allocationId" element={<ConflictDetail />} />
        <Route path="overdue-alerts" element={<ManagerOverdueAlerts />} />
        <Route path="*" element={<NotFound />} />
      </Route>

      <Route path="/customer" element={<RequireRole roles={[ROLES.CUSTOMER]}><CustomerLayout /></RequireRole>}>
        <Route index element={<Navigate to="overview" replace />} />
        <Route path="overview" element={<Overview />} />
        <Route path="contracts" element={<PendingContracts />} />
        <Route path="event" element={<BookedEvent />} />
        <Route path="contract" element={<Navigate to="/customer/event" replace />} />
        <Route path="payments" element={<CustomerPayments />} />
        <Route path="live-photos" element={<LivePhotos />} />
        <Route path="post-event" element={<PostEvent />} />
        <Route path="post-event/ratings" element={<Ratings />} />
        <Route path="complaints" element={<CustomerComplaints />} />
        <Route path="complaints/new" element={<CreateComplaint />} />
        <Route path="complaints/:complaintCode" element={<ComplaintStatus />} />
        <Route path="*" element={<NotFound />} />
      </Route>

      <Route path="*" element={<NotFound />} />
    </Routes>
  );
}
