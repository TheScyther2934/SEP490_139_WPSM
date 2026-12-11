import { Suspense, useEffect } from "react";
import { useDispatch, useSelector } from "react-redux";
import { useLocation } from "react-router-dom";
import { Box, CircularProgress } from "@mui/material";
import AppRoutes from "./routes/AppRoutes";
import AppSnackbar from "./components/AppSnackbar";
import { PATHS } from "./routes/paths";
import { refreshSession, selectAuth } from "./store/authSlice";

const PageSpinner = () => (
  <Box sx={{ minHeight: "100vh", display: "flex", alignItems: "center", justifyContent: "center" }}>
    <CircularProgress aria-label="Đang tải trang" />
  </Box>
);

// The access token is not kept across reloads; ask the refresh cookie for a new one before routing protected screens.
// Public login renders immediately so initial paint is not blocked on a 401 refresh check.
export default function App() {
  const dispatch = useDispatch();
  const location = useLocation();
  const { status } = useSelector(selectAuth);
  const isLoginRoute = location.pathname === PATHS.login;

  useEffect(() => {
    if (status === "unknown" && !isLoginRoute) dispatch(refreshSession());
  }, [status, isLoginRoute, dispatch]);

  if (status === "unknown" && !isLoginRoute) return <PageSpinner />;

  return (
    <>
      <Suspense fallback={<PageSpinner />}>
        <AppRoutes />
      </Suspense>
      <AppSnackbar />
    </>
  );
}
