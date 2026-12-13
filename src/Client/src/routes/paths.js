// Every client URL in one place; pages build links from these, never by hand.
// Screen codes are kept so routes can be traced back to the SRS.
const seg = (value) => encodeURIComponent(value);
const project = (code) => `/manager/projects/${seg(code)}`;

export const ROLES = { ADMIN: "Admin", ACCOUNTANT: "Accountant", MANAGER: "Manager", CUSTOMER: "Customer" };

// Screens the Admin and the Accountant share (contracts, events, reports, payment log), under their own root so each keeps its menu.
// Shared pages build links with useOfficePaths(), which picks the root of the signed-in role.
const office = (root) => ({
  root,
  reports: `${root}/reports`, // A-09
  hallUtilization: `${root}/reports/hall-utilization`, // A-10
  netRevenue: `${root}/reports/net-revenue`, // A-11
  addonStatistics: `${root}/reports/addons`, // addon contracts and events by status
  projects: `${root}/projects`, // every event
  project: (code, tab) => `${root}/projects/${seg(code)}${tab ? `?tab=${tab}` : ""}`,
  photo: (photoId) => `${root}/photos/${seg(photoId)}`, // A-14, opened from the project evidence tab
  contracts: `${root}/contracts`, // contracts before the deposit (outside the SRS: payment flow step 2); the Admin only reads
  contractNew: `${root}/contracts/new`,
  contract: (id) => `${root}/contracts/${seg(id)}`,
  contractEdit: (id) => `${root}/contracts/${seg(id)}/edit`,
  settlements: `${root}/settlements`, // settlement requests (payment flow step 7): the Accountant approves and collects, the Admin reads
  settlement: (id) => `${root}/settlements/${seg(id)}`,
  assignments: `${root}/assignments`, // events waiting for their Manager to accept (step 5): the Accountant reassigns, the Admin reads
  paymentIssues: `${root}/payment-issues`, // payment issues (payment flow step 4): the Accountant handles, the Admin reads
  paymentIssue: (id) => `${root}/payment-issues/${seg(id)}`,
  paymentAccount: `${root}/payment-account`, // receiving bank account: the Admin edits, the Accountant reads
  paymentLogs: `${root}/payment-logs`, // every step from request to SePay webhook
  catalog: `${root}/catalog`, // A-02, A-03: the Admin edits, the Accountant only reads (ACC-CATALOG-ACCESS)
  packages: `${root}/packages`, // A-21 (outside the SRS: service combos); the Admin edits, the Accountant only reads
  priceFrames: `${root}/price-frames`, // A-04, A-05: the Admin edits, the Accountant only reads
  halls: `${root}/halls`, // A-20 (outside the SRS: halls, prices and slots); the Admin edits, the Accountant only reads
  policies: `${root}/policies`, // A-06..A-08; the Admin edits, the Accountant only reads
  suppliers: `${root}/suppliers`, // SUPPLIER-PAYMENT (outside the SRS: shared supplier catalog); the Admin edits, the Accountant only reads
  serviceCategories: `${root}/service-categories`, // A-22 (outside the SRS: categories of the catalog); the Admin edits, the Accountant only reads
  resources: `${root}/resources`, // RESOURCE-STATUS (outside the SRS: the shared equipment pool itself); the Admin edits, the Accountant only reads
  supplierPayments: `${root}/supplier-payments`, // SUPPLIER-PAYMENT: cross-event list; the Accountant pays, the Admin only reads
});

export const PATHS = {
  login: "/login", // G-01
  profile: "/profile", // G-02 (G-03 dialog)
  changePassword: "/change-password", // G-03 forced on first login
  notifications: "/notifications", // G-04
  forbidden: "/403",

  admin: {
    ...office("/admin"),
    dashboard: "/admin/dashboard", // A-01
    coordinationTaskRules: "/admin/coordination-task-rules", // COORD-RULES (outside the SRS: rules that auto-generate coordination tasks per category)
    overdueAlerts: "/admin/overdue-alerts", // A-15
    complaints: "/admin/complaints", // A-16, A-17
    exceptionRequests: "/admin/exception-requests", // A-18
    accounts: "/admin/accounts", // A-19 (outside the SRS: account management)
    auditLogs: "/admin/audit-logs", // Audit log (outside the SRS: who changed what)
    sepayConnection: "/admin/sepay-connection", // SePay token and webhook secret (outside the SRS)
  },

  // The Accountant: contracts, deposits, settlements, payment issues; reads events and reports.
  accountant: {
    ...office("/accountant"),
    dashboard: "/accountant/contracts",
  },

  manager: {
    root: "/manager",
    dashboard: "/manager/dashboard", // M-01
    projects: "/manager/projects", // M-02
    newProject: "/manager/projects/new", // M-03
    project, // M-04
    specification: (code) => `${project(code)}/specification`, // services booked, adjusted in stage 2
    addons: (code) => `${project(code)}/addons`, // addon contracts (after the lock)
    suppliers: (code) => `${project(code)}/suppliers`, // supplier evidence (stage 3)
    beo: (code) => `${project(code)}/beo`, // M-10, M-12
    departmentSheets: (code) => `${project(code)}/beo/department-sheets`, // M-11
    payments: (code) => `${project(code)}/payments`, // M-13, M-14
    settlementReceipt: (code) => `${project(code)}/payments/settlement-receipt`, // M-15
    dayOf: (code) => `${project(code)}/day-of`, // M-16, M-17
    resources: (code) => `${project(code)}/resources`, // resources and personnel of the event (outside M-21's calendar)
    complaints: (code) => `${project(code)}/complaints`, // M-18
    complaint: (code, complaintCode) => `${project(code)}/complaints/${seg(complaintCode)}`, // M-19, M-20
    resourceCalendar: "/manager/resource-calendar", // M-21
    conflict: (allocationId) => `/manager/resource-calendar/conflicts/${seg(allocationId)}`, // M-22
    overdueAlerts: "/manager/overdue-alerts", // M-23
  },

  // The API resolves the customer's own events, so no :projectCode here.
  customer: {
    root: "/customer",
    overview: "/customer/overview", // C-01
    contracts: "/customer/contracts", // contracts awaiting the deposit transferred from home (before the event exists)
    event: "/customer/event", // booked services, stages, addon contracts to confirm, contacts
    payments: "/customer/payments", // C-10
    livePhotos: "/customer/live-photos", // C-11
    postEvent: "/customer/post-event", // C-12
    ratings: "/customer/post-event/ratings", // C-13
    complaints: "/customer/complaints", // C-14
    newComplaint: "/customer/complaints/new", // C-15
    complaint: (complaintCode) => `/customer/complaints/${seg(complaintCode)}`, // C-16
  },
};

export const HOME_BY_ROLE = {
  [ROLES.ADMIN]: PATHS.admin.dashboard,
  [ROLES.ACCOUNTANT]: PATHS.accountant.dashboard,
  [ROLES.MANAGER]: PATHS.manager.dashboard,
  [ROLES.CUSTOMER]: PATHS.customer.overview,
};

export const homeFor = (role) => HOME_BY_ROLE[role] ?? PATHS.login;
