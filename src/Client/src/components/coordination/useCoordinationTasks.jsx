import { useCallback, useMemo, useReducer } from "react";
import TaskCard from "./TaskCard";
import TaskDialog from "./TaskDialog";
import ProofUploadDialog from "./ProofUploadDialog";
import PhotoViewer from "./PhotoViewer";
import TextDialog from "../TextDialog";
import { useAsync } from "../../hooks/useAsync";
import { useAction } from "../../hooks/useAction";
import { dayOfService } from "../../services/operationsService";

const initialState = {
  proof: null,        // { task, mode: "complete" | "add" }
  editing: undefined, // undefined = closed, null = new, task = edit
  newDepartment: "Decor",
  deleting: null,
  reopening: null,
  viewer: null,       // { title, photos, index }
};

function coordinationReducer(state, action) {
  switch (action.type) {
    case "SET_PROOF": return { ...state, proof: action.payload };
    case "ADD_TASK": return { ...state, newDepartment: action.department || "Decor", editing: null };
    case "SET_EDITING": return { ...state, editing: action.payload };
    case "SET_DELETING": return { ...state, deleting: action.payload };
    case "SET_REOPENING": return { ...state, reopening: action.payload };
    case "OPEN_VIEWER": return { ...state, viewer: action.payload };
    case "MOVE_VIEWER": return { ...state, viewer: state.viewer ? { ...state.viewer, index: action.index } : state.viewer };
    default: return state;
  }
}

// Coordination tasks of one event and everything done with them: complete with proof, add proof, add / edit / delete a task,
// generate the tasks from the locked services, view photos. Shared by the department sheets and the event-day board.
export function useCoordinationTasks(code) {
  const board = useAsync(() => dayOfService.get(code), [code]);
  const { busy, run } = useAction();
  const [state, dispatchState] = useReducer(coordinationReducer, initialState);
  const data = board.data;

  const setBoardData = board.setData;
  const refresh = useCallback((result) => {
    if (result && result !== true) setBoardData(result);
    return result;
  }, [setBoardData]);

  const submitProof = useCallback(async (files, note) => {
    if (!state.proof) return;
    const { task, mode } = state.proof;
    const result = mode === "add"
      ? await run(() => dayOfService.addPhotos(code, task.taskId, files), `Đã tải ${files.length} minh chứng cho "${task.taskName}".`)
      : await run(() => dayOfService.complete(code, task.taskId, files, note), `Đã hoàn thành "${task.taskName}".`);
    if (refresh(result)) dispatchState({ type: "SET_PROOF", payload: null });
  }, [state.proof, run, code, refresh]);

  const saveTask = useCallback(async (form) => {
    const result = state.editing
      ? await run(() => dayOfService.updateTask(code, state.editing.taskId, form), "Đã lưu nhiệm vụ.")
      : await run(() => dayOfService.createTask(code, form), `Đã thêm nhiệm vụ "${form.taskName}".`);
    if (refresh(result)) dispatchState({ type: "SET_EDITING", payload: undefined });
  }, [state.editing, run, code, refresh]);

  const deleteTask = useCallback(async () => {
    if (!state.deleting) return;
    if (refresh(await run(() => dayOfService.deleteTask(code, state.deleting.taskId), "Đã xóa nhiệm vụ."))) {
      dispatchState({ type: "SET_DELETING", payload: null });
    }
  }, [state.deleting, refresh, run, code]);

  const reopenTask = useCallback(async () => {
    if (!state.reopening) return;
    if (refresh(await run(() => dayOfService.reopen(code, state.reopening.taskId), `Đã mở lại "${state.reopening.taskName}".`))) {
      dispatchState({ type: "SET_REOPENING", payload: null });
    }
  }, [state.reopening, refresh, run, code]);

  const generate = useCallback(
    async () => refresh(await run(() => dayOfService.load(code), "Đã tạo nhiệm vụ điều phối từ các dịch vụ đã khóa.")),
    [refresh, run, code]
  );
  const addTask = useCallback((department) => dispatchState({ type: "ADD_TASK", department }), []);
  const moveViewer = useCallback((index) => dispatchState({ type: "MOVE_VIEWER", index }), []);

  const handleComplete = useCallback((t) => dispatchState({ type: "SET_PROOF", payload: { task: t, mode: "complete" } }), []);
  const handleAddPhotos = useCallback((t) => dispatchState({ type: "SET_PROOF", payload: { task: t, mode: "add" } }), []);
  const handleOpenPhoto = useCallback((t, index) => dispatchState({
    type: "OPEN_VIEWER",
    payload: { title: t.taskName, photos: t.photos.filter((p) => p.isImage), index },
  }), []);
  const handleEdit = useCallback((t) => dispatchState({ type: "SET_EDITING", payload: t }), []);
  const handleDelete = useCallback((t) => dispatchState({ type: "SET_DELETING", payload: t }), []);
  const handleReopen = useCallback((t) => dispatchState({ type: "SET_REOPENING", payload: t }), []);

  const closeProof = useCallback(() => dispatchState({ type: "SET_PROOF", payload: null }), []);
  const closeEditing = useCallback(() => dispatchState({ type: "SET_EDITING", payload: undefined }), []);
  const closeDeleting = useCallback(() => dispatchState({ type: "SET_DELETING", payload: null }), []);
  const closeReopening = useCallback(() => dispatchState({ type: "SET_REOPENING", payload: null }), []);
  const closeViewer = useCallback(() => dispatchState({ type: "OPEN_VIEWER", payload: null }), []);

  // One task card wired to the dialogs.
  const renderTask = useCallback((task, options = {}) => (
    <TaskCard key={task.taskId} task={task} canAct={data?.canAddPhotos} maxPhotos={data?.maxPhotosPerTask ?? 6} {...options}
      onComplete={handleComplete}
      onAddPhotos={handleAddPhotos}
      onOpenPhoto={handleOpenPhoto}
      onEdit={handleEdit}
      onDelete={handleDelete}
      onReopen={handleReopen} />
  ), [data?.canAddPhotos, data?.maxPhotosPerTask, handleComplete, handleAddPhotos, handleOpenPhoto, handleEdit, handleDelete, handleReopen]);

  const dialogs = useMemo(() => (
    <>
      <ProofUploadDialog task={state.proof?.task} mode={state.proof?.mode} maxPhotos={data?.maxPhotosPerTask ?? 6} busy={busy}
        onClose={closeProof} onSubmit={submitProof} />
      <TaskDialog task={state.editing} department={state.newDepartment} eventDate={data?.eventDate} busy={busy} onClose={closeEditing} onSave={saveTask} />
      <TextDialog open={!!state.deleting} title="Xóa nhiệm vụ" color="error" confirmText="Xóa" busy={busy}
        description={`Xóa nhiệm vụ "${state.deleting?.taskName ?? ""}"? Thao tác không hoàn tác được.`}
        onClose={closeDeleting} onConfirm={deleteTask} />
      <TextDialog open={!!state.reopening} title="Hủy hoàn thành nhiệm vụ" confirmText="Mở lại" busy={busy}
        description={`Mở lại nhiệm vụ "${state.reopening?.taskName ?? ""}" để làm tiếp? Minh chứng đã tải vẫn được giữ.`}
        onClose={closeReopening} onConfirm={reopenTask} />
      <PhotoViewer viewer={state.viewer} onClose={closeViewer} onMove={moveViewer} />
    </>
  ), [
    state.proof, state.editing, state.newDepartment, state.deleting, state.reopening, state.viewer,
    data?.maxPhotosPerTask, data?.eventDate, busy,
    closeProof, submitProof, closeEditing, saveTask, closeDeleting, deleteTask, closeReopening, reopenTask, closeViewer, moveViewer,
  ]);

  const tasks = useMemo(() => data?.tasks ?? [], [data?.tasks]);
  return { board, data, tasks, busy, generate, addTask, renderTask, dialogs };
}
