import { useState } from "react";
import { NavLink, Outlet, useLocation, useNavigate } from "react-router-dom";
import { useDispatch, useSelector } from "react-redux";
import {
  AppBar, Box, Button, Divider, Drawer, IconButton, List, ListItemButton, ListItemIcon, ListItemText, ListSubheader, Menu, MenuItem, Toolbar, Tooltip,
  Typography,
} from "@mui/material";
import MenuIcon from "@mui/icons-material/Menu";
import NotificationsNoneIcon from "@mui/icons-material/NotificationsNone";
import ArrowDropDownIcon from "@mui/icons-material/ArrowDropDown";
import { logout, selectUser } from "../store/authSlice";
import { PATHS } from "../routes/paths";
import { roleLabel, roleOption } from "../utils/format";

// Frame with the navigation as one horizontal bar (mockups A-01..A-08); below `lg` the same items open in a drawer.
// `items` = [{ label, icon, to, end? }] or a group [{ label, icon, children: [{ label, icon, to }] }] shown as a drop-down
// (the drawer lists its children under the group name). Buttons never shrink: a long bar scrolls instead of overlapping.
export default function TopNavShell({ brand, items, barColor }) {
  const [drawerOpen, setDrawerOpen] = useState(false);
  const [menuAnchor, setMenuAnchor] = useState(null);
  const [group, setGroup] = useState(null); // { label, anchor }
  const { pathname } = useLocation();
  const inGroup = (children) => children.some((c) => pathname === c.to || pathname.startsWith(`${c.to}/`));
  const barButton = {
    px: 1.5, py: 0.75, whiteSpace: "nowrap", flexShrink: 0, fontWeight: 500, color: "rgba(255,255,255,0.85)", borderRadius: 1,
    "&:hover": { bgcolor: "rgba(255,255,255,0.12)" },
    "&.active": { bgcolor: "#fff", color: barColor, fontWeight: 700 },
  };
  const user = useSelector(selectUser);
  const dispatch = useDispatch();
  const navigate = useNavigate();

  const go = (to) => { setMenuAnchor(null); navigate(to); };
  const signOut = async () => {
    setMenuAnchor(null);
    await dispatch(logout());
    navigate(PATHS.login, { replace: true });
  };

  return (
    <Box sx={{ minHeight: "100vh", bgcolor: "background.default" }}>
      <AppBar position="sticky" elevation={0} sx={{ bgcolor: barColor, color: "#fff" }}>
        <Toolbar variant="dense" sx={{ minHeight: 56, gap: 1, maxWidth: 1440, width: "100%", mx: "auto", px: { xs: 1.5, md: 3 } }}>
          <IconButton color="inherit" edge="start" aria-label="Mở menu" onClick={() => setDrawerOpen(true)} sx={{ display: { lg: "none" } }}>
            <MenuIcon />
          </IconButton>
          <Typography component={NavLink} to={items[0].to} sx={{ color: "inherit", textDecoration: "none", fontWeight: 800, letterSpacing: 0.5, mr: 2 }}>
            {brand}
          </Typography>

          <Box component="nav" aria-label="Điều hướng chính"
            sx={{ display: { xs: "none", lg: "flex" }, flex: 1, gap: 0.5, overflowX: "auto", scrollbarWidth: "none" }}>
            {items.map(({ label, to, end, children }) => (children ? (
              <Button key={label} color="inherit" size="small" endIcon={<ArrowDropDownIcon />} className={inGroup(children) ? "active" : undefined}
                aria-haspopup="menu" onClick={(e) => setGroup({ label, anchor: e.currentTarget })} sx={barButton}>
                {label}
              </Button>
            ) : (
              <Button key={to} component={NavLink} to={to} end={end} color="inherit" size="small" sx={barButton}>
                {label}
              </Button>
            )))}
          </Box>
          <Menu anchorEl={group?.anchor} open={!!group} onClose={() => setGroup(null)}>
            {items.find((i) => i.label === group?.label)?.children?.map(({ label, icon: Icon, to }) => (
              <MenuItem key={to} component={NavLink} to={to} onClick={() => setGroup(null)} selected={pathname.startsWith(to)}>
                <ListItemIcon><Icon fontSize="small" /></ListItemIcon>
                <ListItemText>{label}</ListItemText>
              </MenuItem>
            ))}
          </Menu>
          <Box sx={{ flex: { xs: 1, lg: "0 0 auto" } }} />

          <Tooltip title="Thông báo">
            <IconButton color="inherit" component={NavLink} to={PATHS.notifications} aria-label="Thông báo"><NotificationsNoneIcon /></IconButton>
          </Tooltip>
          <Button color="inherit" endIcon={<ArrowDropDownIcon />} onClick={(e) => setMenuAnchor(e.currentTarget)} aria-label="Tài khoản"
            sx={{ fontWeight: 600, whiteSpace: "nowrap" }}>
            {roleLabel(roleOption(user))}
          </Button>
          <Menu anchorEl={menuAnchor} open={!!menuAnchor} onClose={() => setMenuAnchor(null)} anchorOrigin={{ vertical: "bottom", horizontal: "right" }}
            transformOrigin={{ vertical: "top", horizontal: "right" }}>
            <Box sx={{ px: 2, py: 1, minWidth: 220 }}>
              <Typography fontWeight={600}>{user?.fullName}</Typography>
              <Typography variant="body2" color="text.secondary">{user?.email}</Typography>
            </Box>
            <Divider />
            <MenuItem onClick={() => go(PATHS.profile)}>Hồ sơ cá nhân</MenuItem>
            <MenuItem onClick={() => go(PATHS.notifications)}>Thông báo</MenuItem>
            <MenuItem onClick={signOut} sx={{ color: "error.main" }}>Đăng xuất</MenuItem>
          </Menu>
        </Toolbar>
      </AppBar>

      <Drawer open={drawerOpen} onClose={() => setDrawerOpen(false)} sx={{ display: { lg: "none" }, "& .MuiDrawer-paper": { width: 264 } }}>
        <Toolbar sx={{ bgcolor: barColor, color: "#fff" }}><Typography fontWeight={800}>{brand}</Typography></Toolbar>
        <List component="nav" aria-label="Điều hướng chính">
          {items.flatMap((item) => (item.children
            ? [<ListSubheader key={item.label}>{item.label}</ListSubheader>, ...item.children]
            : [item])).map((entry) => (entry.to ? (
            <ListItemButton key={entry.to} component={NavLink} to={entry.to} end={entry.end} onClick={() => setDrawerOpen(false)}
              sx={{ mx: 1, borderRadius: 1, "&.active": { bgcolor: barColor, color: "#fff", "& .MuiListItemIcon-root": { color: "inherit" } } }}>
              <ListItemIcon sx={{ minWidth: 40 }}>{entry.icon ? <entry.icon fontSize="small" /> : null}</ListItemIcon>
              <ListItemText primary={entry.label} />
            </ListItemButton>
          ) : entry))}
        </List>
      </Drawer>

      <Box component="main" sx={{ maxWidth: 1440, mx: "auto", px: { xs: 2, md: 4 }, py: { xs: 2, md: 4 } }}>
        <Outlet />
      </Box>
    </Box>
  );
}
