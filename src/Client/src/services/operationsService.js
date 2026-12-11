// Services still used by pages: day-of photos, resources, admin configuration.
// Notifications, Manager dashboard, BEO, payments and feedback have their own services.
import axiosClient from "../api/axiosClient";
import { OPS } from "../api/operationsEndpoints";

const data = (r) => r.data;
const form = (fields) => {
  const body = new FormData();
  Object.entries(fields).forEach(([key, value]) => {
    if (value === undefined || value === null || value === "") return;
    if (Array.isArray(value)) value.forEach((v) => body.append(key, v));
    else body.append(key, value);
  });
  return body;
};

// Coordination tasks by department (preparation from the lock, event-day timeline, tasks added by hand) and their proof.
export const dayOfService = {
  get: (code) => axiosClient.get(OPS.dayOf(code)).then(data),
  load: (code) => axiosClient.post(OPS.dayOfLoad(code)).then(data),
  photos: (code) => axiosClient.get(OPS.proofPhotos(code)).then(data),
  complete: (code, taskId, photos, note) => axiosClient.post(OPS.dayOfComplete(code, taskId), form({ photos, note })).then(data),
  createTask: (code, task) => axiosClient.post(OPS.dayOfTasks(code), task).then(data),
  updateTask: (code, taskId, task) => axiosClient.put(OPS.dayOfTask(code, taskId), task).then(data),
  deleteTask: (code, taskId) => axiosClient.delete(OPS.dayOfTask(code, taskId)).then(data),
  reopen: (code, taskId) => axiosClient.post(OPS.dayOfReopen(code, taskId)).then(data),
  addPhotos: (code, taskId, photos) => axiosClient.post(OPS.dayOfPhotos(code, taskId), form({ photos })).then(data),
};

// M-21, M-22 (UC-25, UC-26). A conflict answers 409 with the clashing allocations in the body.
const allocationResult = (promise) => promise.then(data).catch((e) => {
  if (e.response?.status === 409) return e.response.data;
  throw e;
});
export const resourceService = {
  calendar: (params) => axiosClient.get(OPS.resourceCalendar, { params }).then(data),
  listResources: () => axiosClient.get(OPS.resources).then(data),
  eventAllocations: (code) => axiosClient.get(OPS.eventAllocations(code)).then(data),
  allocate: (body) => allocationResult(axiosClient.post(OPS.allocations, body)),
  update: (id, body) => allocationResult(axiosClient.put(OPS.allocation(id), body)),
  release: (id) => axiosClient.delete(OPS.allocation(id)),
  conflict: (id) => axiosClient.get(OPS.allocationConflict(id)).then(data),
  requestException: (body) => axiosClient.post(OPS.allocationException, body).then(data),
  // RESOURCE-STATUS: the Manager reports (or clears) equipment broken during an event; it never retires one (Admin only).
  reportIssue: (resourceId, broken, note) => axiosClient.post(OPS.reportResourceIssue(resourceId), { broken, note }).then(data),
};

// A-02, A-04 (UC-37, UC-38)
export const configurationAdminService = {
  updateCatalogItem: (id, item) => axiosClient.put(OPS.catalogItem(id), item).then(data),
  setCatalogStatus: (id, active) => axiosClient.post(OPS.catalogStatus(id), { active }).then(data),
  priceFrameHistory: (itemId) => axiosClient.get(OPS.priceFrameHistory(itemId)).then(data),
};

// RESOURCE-STATUS (outside the SRS): the Admin screen that manages the shared equipment pool itself (not its allocation).
export const resourceCatalogService = {
  list: () => axiosClient.get(OPS.adminResources).then(data),
  create: (body) => axiosClient.post(OPS.adminResources, body).then(data),
  update: (id, body) => axiosClient.put(OPS.adminResource(id), body).then(data),
  setStatus: (id, status, note) => axiosClient.post(OPS.adminResourceStatus(id), { status, note }).then(data),
};
