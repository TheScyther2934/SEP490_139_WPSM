import { lazy } from "react";
import { Navigate, Route, Routes } from "react-router-dom";
import { useSelector } from "react-redux";
import RequireRole from "./RequireRole";
import { PATHS, ROLES, homeFor } from "./paths";
import { selectAuth } from "../store/authSlice";
import AuthLayout from "../layouts/AuthLayout";
import Login from "../pages/auth/Login";

const AdminLayout = lazy(() => import("../layouts/AdminLayout"));
const AccountantLayout = lazy(() => import("../layouts/AccountantLayout"));
const ManagerLayout = lazy(() => import("../layouts/ManagerLayout"));
const CustomerLayout = lazy(() => import("../layouts/CustomerLayout"));
const ProjectLayout = lazy(() => import("../layouts/ProjectLayout"));
const RoleLayout = lazy(() => import("../layouts/RoleLayout"));

const Profile = lazy(() => import("../pages/auth/Profile"));
const ChangePassword = lazy(() => import("../pages/auth/ChangePassword"));
const Notifications = lazy(() => import("../pages/common/Notifications"));
const Forbidden = lazy(() => import("../pages/errors/Forbidden"));
const NotFound = lazy(() => import("../pages/errors/NotFound"));

const AdminDashboard = lazy(() => import("../pages/admin/Dashboard"));
const Catalog = lazy(() => import("../pages/admin/Catalog"));
const Accounts = lazy(() => import("../pages/admin/Accounts"));
const Halls = lazy(() => import("../pages/admin/Halls"));
const Resources = lazy(() => import("../pages/admin/Resources"));
const AdminSuppliers = lazy(() => import("../pages/admin/Suppliers"));
const SupplierPayments = lazy(() => import("../pages/admin/SupplierPayments"));
const Packages = lazy(() => import("../pages/admin/Packages"));
const ServiceCategories = lazy(() => import("../pages/admin/ServiceCategories"));
const CoordinationTaskRules = lazy(() => import("../pages/admin/CoordinationTaskRules"));
const PriceFrames = lazy(() => import("../pages/admin/PriceFrames"));
const Policies = lazy(() => import("../pages/admin/Policies"));
const Reports = lazy(() => import("../pages/admin/Reports"));
const HallUtilization = lazy(() => import("../pages/admin/HallUtilization"));
const NetRevenue = lazy(() => import("../pages/admin/NetRevenue"));
const AdminProjects = lazy(() => import("../pages/admin/Projects"));
const AdminProjectDetail = lazy(() => import("../pages/admin/ProjectDetail"));
const AuditLogs = lazy(() => import("../pages/admin/AuditLogs"));
const PaymentAccount = lazy(() => import("../pages/admin/PaymentAccount"));
const PaymentLogs = lazy(() => import("../pages/admin/PaymentLogs"));
const Contracts = lazy(() => import("../pages/admin/Contracts"));
const ContractEditor = lazy(() => import("../pages/admin/ContractEditor"));
const ContractDetail = lazy(() => import("../pages/admin/ContractDetail"));
const Settlements = lazy(() => import("../pages/admin/Settlements"));
const SettlementDetail = lazy(() => import("../pages/admin/SettlementDetail"));
const PaymentIssues = lazy(() => import("../pages/admin/PaymentIssues"));
const Assignments = lazy(() => import("../pages/admin/Assignments"));
const PaymentIssueDetail = lazy(() => import("../pages/admin/PaymentIssueDetail"));
const SepayConnection = lazy(() => import("../pages/admin/SepayConnection"));
const PhotoAudit = lazy(() => import("../pages/admin/PhotoAudit"));
const AdminOverdueAlerts = lazy(() => import("../pages/admin/OverdueAlerts"));
const EscalatedComplaints = lazy(() => import("../pages/admin/EscalatedComplaints"));
const ExceptionRequests = lazy(() => import("../pages/admin/ExceptionRequests"));

const ManagerDashboard = lazy(() => import("../pages/manager/Dashboard"));
const Projects = lazy(() => import("../pages/manager/Projects"));
const CreateProject = lazy(() => import("../pages/manager/CreateProject"));
const ProjectHub = lazy(() => import("../pages/manager/ProjectHub"));
const ProjectResources = lazy(() => import("../pages/manager/ProjectResources"));
const Addons = lazy(() => import("../pages/manager/Addons"));
const Suppliers = lazy(() => import("../pages/manager/Suppliers"));
const BookedEvent = lazy(() => import("../pages/customer/BookedEvent"));
const AddonStatistics = lazy(() => import("../pages/admin/AddonStatistics"));
const Specification = lazy(() => import("../pages/manager/Specification"));
const Beo = lazy(() => import("../pages/manager/Beo"));
const DepartmentSheets = lazy(() => import("../pages/manager/DepartmentSheets"));
const ManagerPayments = lazy(() => import("../pages/manager/Payments"));
const SettlementReceipt = lazy(() => import("../pages/manager/SettlementReceipt"));
const DayOfBoard = lazy(() => import("../pages/manager/DayOfBoard"));
const ManagerComplaints = lazy(() => import("../pages/manager/Complaints"));
const ComplaintDetail = lazy(() => import("../pages/manager/ComplaintDetail"));
const ResourceCalendar = lazy(() => import("../pages/manager/ResourceCalendar"));
const ConflictDetail = lazy(() => import("../pages/manager/ConflictDetail"));
const ManagerOverdueAlerts = lazy(() => import("../pages/manager/OverdueAlerts"));

const Overview = lazy(() => import("../pages/customer/Overview"));
const PendingContracts = lazy(() => import("../pages/customer/PendingContracts"));
const CustomerPayments = lazy(() => import("../pages/customer/Payments"));
const LivePhotos = lazy(() => import("../pages/customer/LivePhotos"));
const PostEvent = lazy(() => import("../pages/customer/PostEvent"));
const Ratings = lazy(() => import("../pages/customer/Ratings"));
const CustomerComplaints = lazy(() => import("../pages/customer/Complaints"));
const CreateComplaint = lazy(() => import("../pages/customer/CreateComplaint"));
const ComplaintStatus = lazy(() => import("../pages/customer/ComplaintStatus"));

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
        <Route path="supplier-payments" element={<SupplierPayments />} />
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
        <Route path="policies" element={<Policies />} />
        <Route path="suppliers" element={<AdminSuppliers />} />
        <Route path="service-categories" element={<ServiceCategories />} />
        <Route path="resources" element={<Resources />} />
        <Route path="supplier-payments" element={<SupplierPayments />} />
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
