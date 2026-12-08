import { useSelector } from "react-redux";
import { selectUser } from "../store/authSlice";
import { PATHS, ROLES } from "../routes/paths";

// Links of the screens the Admin and the Accountant share: the root of the signed-in role, so each stays in its own menu.
export default function useOfficePaths() {
  const role = useSelector(selectUser)?.role;
  return role === ROLES.ACCOUNTANT ? PATHS.accountant : PATHS.admin;
}

// True for the Accountant: only they act on contracts, deposits and settlements; the Admin reads the same screens.
export function useIsAccountant() {
  return useSelector(selectUser)?.role === ROLES.ACCOUNTANT;
}
