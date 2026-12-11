import { createAsyncThunk, createSlice } from "@reduxjs/toolkit";
import { notificationService } from "../services/notificationService";
import { logout } from "./authSlice";

export const fetchUnreadCount = createAsyncThunk(
  "notify/fetchUnreadCount",
  async () => notificationService.getUnreadCount(),
  {
    condition: (_, { getState }) => !getState().notify.unreadLoading,
  }
);

// One toast at a time (MSG03 "Lưu thành công" and similar) plus shared unread badge count; AppSnackbar & PortalShell read it.
const notifySlice = createSlice({
  name: "notify",
  initialState: { key: 0, message: "", severity: "success", open: false, unreadCount: 0, unreadLoading: false },
  reducers: {
    notify: (state, { payload }) => {
      const { message, severity = "success" } = typeof payload === "string" ? { message: payload } : payload;
      state.key += 1;
      state.message = message;
      state.severity = severity;
      state.open = true;
    },
    closeNotify: (state) => { state.open = false; },
    setUnreadCount: (state, { payload }) => { state.unreadCount = Math.max(0, Number(payload) || 0); },
    decrementUnreadCount: (state) => { state.unreadCount = Math.max(0, state.unreadCount - 1); },
    clearUnreadCount: (state) => { state.unreadCount = 0; },
  },
  extraReducers: (builder) => {
    builder
      .addCase(fetchUnreadCount.pending, (state) => { state.unreadLoading = true; })
      .addCase(fetchUnreadCount.fulfilled, (state, { payload }) => {
        state.unreadLoading = false;
        state.unreadCount = Math.max(0, Number(payload) || 0);
      })
      .addCase(fetchUnreadCount.rejected, (state) => { state.unreadLoading = false; })
      .addCase(logout.fulfilled, (state) => { state.unreadCount = 0; state.unreadLoading = false; });
  },
});

export const { notify, closeNotify, setUnreadCount, decrementUnreadCount, clearUnreadCount } = notifySlice.actions;
export const selectUnreadCount = (state) => state.notify.unreadCount;
export default notifySlice.reducer;
