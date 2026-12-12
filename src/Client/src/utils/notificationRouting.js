import { PATHS, ROLES } from "../routes/paths";

const ADMIN_ROUTE_PATTERNS = [
  /^\/admin\/dashboard$/,
  /^\/admin\/catalog$/,
  /^\/admin\/service-categories$/,
  /^\/admin\/coordination-task-rules$/,
  /^\/admin\/packages$/,
  /^\/admin\/price-frames$/,
  /^\/admin\/policies$/,
  /^\/admin\/reports(\/(hall-utilization|net-revenue|addons))?$/,
  /^\/admin\/contracts(\/[^/?#]+)?$/,
  /^\/admin\/settlements(\/[^/?#]+)?$/,
  /^\/admin\/payment-issues(\/[^/?#]+)?$/,
  /^\/admin\/assignments$/,
  /^\/admin\/projects(\/[^/?#]+)?$/,
  /^\/admin\/photos\/[^/?#]+$/,
  /^\/admin\/overdue-alerts$/,
  /^\/admin\/complaints$/,
  /^\/admin\/exception-requests$/,
  /^\/admin\/accounts$/,
  /^\/admin\/halls$/,
  /^\/admin\/resources$/,
  /^\/admin\/suppliers$/,
  /^\/admin\/audit-logs$/,
  /^\/admin\/payment-account$/,
  /^\/admin\/payment-logs$/,
  /^\/admin\/sepay-connection$/,
];

function isValidAdminRoute(url) {
  const pathname = url.split(/[?#]/)[0];
  return ADMIN_ROUTE_PATTERNS.some((pattern) => pattern.test(pathname));
}

/**
 * Resolves a safe internal application route for a notification based on the user's role,
 * the notification's type, linkUrl and entity references. Never navigates to external URLs.
 *
 * @param {Object} notification
 * @param {string} role "Customer" | "Manager" | "Accountant" | "Admin"
 * @returns {string | null} Target route or null if not navigable.
 */
export function resolveNotificationRoute(notification, role) {
  if (!notification) return null;
  const { type, linkUrl, relatedEntityId } = notification;

  if (linkUrl && typeof linkUrl === "string") {
    const trimmed = linkUrl.trim();
    if (trimmed.startsWith("http://") || trimmed.startsWith("https://") || trimmed.startsWith("//")) return null;
    // Links of removed screens (roadmap, change requests, addenda) open the booked event / event overview instead.
    if (/\/(roadmap|change-requests|contract\/addenda)/.test(trimmed)) {
      if (role === ROLES.CUSTOMER) return PATHS.customer.event;
      const code = extractProjectCode(trimmed);
      if (role === ROLES.ADMIN) return code ? PATHS.admin.project(code) : PATHS.admin.projects;
      if (role === ROLES.ACCOUNTANT) return code ? PATHS.accountant.project(code) : PATHS.accountant.projects;
      return code ? PATHS.manager.project(code) : PATHS.manager.projects;
    }
    if (role === ROLES.CUSTOMER) {
      if (trimmed.startsWith("/C01")) return PATHS.customer.overview;
      if (trimmed.startsWith("/C02") || trimmed.startsWith("/C03") || trimmed.startsWith("/C05")) return PATHS.customer.event;
      if (trimmed.startsWith("/C10")) return PATHS.customer.payments;
      if (trimmed.startsWith("/C14")) return PATHS.customer.complaints;
      if (trimmed.startsWith("/customer/")) return trimmed;
    } else if (role === ROLES.MANAGER) {
      if (trimmed.startsWith("/M04") || trimmed.startsWith("/M06") || trimmed.startsWith("/M10")) {
        const match = trimmed.match(/[?&]id=([^&#]+)/i);
        const code = match ? decodeURIComponent(match[1]) : null;
        return code ? PATHS.manager.project(code) : PATHS.manager.projects;
      }
      if (trimmed.startsWith("/manager/")) return trimmed;
    } else if (role === ROLES.ACCOUNTANT) {
      if (trimmed.startsWith("/accountant/")) return trimmed;
      // Payment notifications are shared with the Admin: office screens exist under both roots.
      const office = trimmed.match(/^\/admin\/((contracts|projects|photos|reports|payment-account|payment-logs)(\/.*)?)$/);
      if (office) return `/accountant/${office[1]}`;
      if (trimmed.startsWith("/admin/")) return PATHS.accountant.dashboard;
    } else if (role === ROLES.ADMIN) {
      // Legacy overdue alert link (/admin/photo-feed?projectCode=...) points to A-15 Overdue Alerts.
      if (trimmed.startsWith("/admin/photo-feed")) return PATHS.admin.overdueAlerts;
      if (trimmed.startsWith("/admin/complaints/")) return PATHS.admin.complaints;
      if (trimmed.startsWith("/accountant/")) {
        const editContract = trimmed.match(/^\/accountant\/contracts\/([^/?#]+)\/edit$/);
        if (editContract) return PATHS.admin.contract(decodeURIComponent(editContract[1]));
        const shared = trimmed.match(/^\/accountant\/((contracts|settlements|payment-issues|assignments|projects|photos|reports|payment-account|payment-logs|catalog|packages|price-frames|halls)(\/.*)?)$/);
        if (shared) return `/admin/${shared[1]}`;
        return PATHS.admin.dashboard;
      }
      if (trimmed.startsWith("/admin/") && isValidAdminRoute(trimmed)) return trimmed;
    }
  }

  const normalizedType = (type || "").toLowerCase().trim();
  const projectCode = relatedEntityId || extractProjectCode(linkUrl);

  if (role === ROLES.CUSTOMER) {
    switch (normalizedType) {
      case "stage reminder":
      case "addon contract":
      case "beo":
        return PATHS.customer.event;
      case "payment":
        return PATHS.customer.payments;
      case "complaint":
        return PATHS.customer.complaints;
      default:
        return PATHS.customer.overview;
    }
  }

  if (role === ROLES.MANAGER) {
    const event = (to) => (projectCode ? to(projectCode) : PATHS.manager.projects);
    switch (normalizedType) {
      case "stage reminder":
        return event(PATHS.manager.project);
      case "addon contract":
        return event(PATHS.manager.addons);
      case "payment":
        return event(PATHS.manager.payments);
      case "beo":
        return event(PATHS.manager.beo);
      case "overdue alert":
        return projectCode ? PATHS.manager.dayOf(projectCode) : PATHS.manager.overdueAlerts;
      case "complaint":
        return event(PATHS.manager.complaints);
      case "delegation":
        return event(PATHS.manager.project);
      default:
        return PATHS.manager.dashboard;
    }
  }

  if (role === ROLES.ADMIN) {
    switch (normalizedType) {
      case "overdue alert":
        return PATHS.admin.overdueAlerts;
      case "complaint":
        return PATHS.admin.complaints;
      case "payment":
        return PATHS.admin.paymentLogs;
      case "delegation":
        return PATHS.admin.assignments;
      case "stage reminder":
      case "addon contract":
      case "beo":
        return projectCode ? PATHS.admin.project(projectCode) : PATHS.admin.projects;
      default:
        return PATHS.admin.dashboard;
    }
  }

  if (role === ROLES.ACCOUNTANT) return PATHS.accountant.dashboard;
  return null;
}

function extractProjectCode(linkUrl) {
  if (!linkUrl) return null;
  const match = linkUrl.match(/\/projects\/([^/?#]+)/i) || linkUrl.match(/[?&]id=([^&#]+)/i);
  return match ? decodeURIComponent(match[1]) : null;
}
