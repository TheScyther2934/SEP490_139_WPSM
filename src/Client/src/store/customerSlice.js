import { createAsyncThunk, createSlice } from "@reduxjs/toolkit";
import { customerService } from "../services/customerService";
import { logout } from "./authSlice";
import { errorMessage } from "../utils/format";

// Lightweight customer event summary for CustomerLayout & LivePhotos (replaces full /bootstrap snapshot).
export const loadCustomerProject = createAsyncThunk(
  "customer/load",
  async (_, { rejectWithValue }) => {
    try {
      const events = await customerService.getEvents();
      const first = Array.isArray(events) && events.length > 0 ? events[0] : null;
      return {
        project: first
          ? {
              id: first.eventCode,
              hall: first.hall,
              eventDate: first.eventDate,
              status: first.status,
              statusLabel: first.statusLabel,
            }
          : null,
        projects: events ?? [],
      };
    } catch (error) {
      return rejectWithValue(errorMessage(error));
    }
  },
  {
    condition: (_, { getState }) => getState().customer.status !== "loading",
  }
);

const initialState = { status: "idle", error: null, snapshot: null };

const customerSlice = createSlice({
  name: "customer",
  initialState,
  reducers: {},
  extraReducers: (builder) => {
    builder
      .addCase(loadCustomerProject.pending, (state) => { state.status = "loading"; state.error = null; })
      .addCase(loadCustomerProject.fulfilled, (state, { payload }) => { state.status = "ready"; state.snapshot = payload; })
      .addCase(loadCustomerProject.rejected, (state, { payload }) => { state.status = "error"; state.error = payload; })
      .addCase(logout.fulfilled, () => initialState);
  },
});

export const selectCustomerState = (state) => state.customer;
export default customerSlice.reducer;
