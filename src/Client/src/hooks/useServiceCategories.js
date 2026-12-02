import { useAsync } from "./useAsync";
import { configurationService } from "../services/configurationService";

// Active service categories (A-22) for the pickers, in the Admin's order. The API maps a display name back to its stored code.
export function useServiceCategories() {
  const { data } = useAsync(() => configurationService.getServiceCategories());
  return (data ?? []).map((c) => c.name);
}
