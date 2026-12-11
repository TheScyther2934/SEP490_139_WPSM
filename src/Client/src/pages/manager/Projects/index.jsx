import { useCallback, useMemo } from "react";
import { useSearchParams } from "react-router-dom";
import PageHeader from "../../../components/PageHeader";
import DataState from "../../../components/DataState";
import ProjectFilters from "./components/ProjectFilters";
import ProjectTable from "./components/ProjectTable";
import { useAsync } from "../../../hooks/useAsync";
import { projectService } from "../../../services/projectService";

const PAGE_SIZE = 10;
const KEYS = ["q", "status", "hall", "month"];

// M-02: the Manager's own projects; filters and page live on the query string.
export default function Projects() {
  const [params, setParams] = useSearchParams();
  const filters = useMemo(
    () => Object.fromEntries(KEYS.map((k) => [k, params.get(k) || ""])),
    [params]
  );
  const page = Math.max(0, Number(params.get("page") || 1) - 1);
  const { data, loading, error, reload } = useAsync(() => projectService.getProjects());

  const update = useCallback(
    (next, nextPage = 0) =>
      setParams({ ...Object.fromEntries(Object.entries(next).filter(([, v]) => v)), ...(nextPage ? { page: String(nextPage + 1) } : {}) }, { replace: true }),
    [setParams]
  );

  const projects = useMemo(() => data ?? [], [data]);
  const filtered = useMemo(() => {
    const q = filters.q.trim().toLowerCase();
    return projects
      .filter((p) => (!q || [p.id, p.coupleName, p.customerEmail].some((v) => (v || "").toLowerCase().includes(q)))
        && (!filters.status || p.status === filters.status)
        && (!filters.hall || p.hall === filters.hall)
        && (!filters.month || p.eventDate.startsWith(filters.month)))
      .sort((a, b) => a.eventDate.localeCompare(b.eventDate));
  }, [projects, filters]);

  const halls = useMemo(() => [...new Set(projects.map((p) => p.hall))].sort(), [projects]);
  const months = useMemo(() => [...new Set(projects.map((p) => p.eventDate.slice(0, 7)))].sort(), [projects]);
  const safePage = Math.min(page, Math.max(0, Math.ceil(filtered.length / PAGE_SIZE) - 1));

  const handleFilterChange = useCallback((key, value) => update({ ...filters, [key]: value }), [update, filters]);
  const handleReset = useCallback(() => update({}), [update]);
  const handlePageChange = useCallback((next) => update(filters, next), [update, filters]);

  return (
    <>
      <PageHeader code="M-02" title="Sự kiện đám cưới" subtitle={data ? `${projects.length} sự kiện được phân công` : "Danh sách đám cưới bạn đang phụ trách."}
        // New events are signed by the accountant once the deposit is paid; the Manager receives them here.
        actions={null} />
      <ProjectFilters filters={filters} halls={halls} months={months}
        onChange={handleFilterChange} onReset={handleReset} />
      <DataState loading={loading} error={error} onRetry={reload}>
        {data && <ProjectTable projects={filtered} page={safePage} rowsPerPage={PAGE_SIZE} onPageChange={handlePageChange} />}
      </DataState>
    </>
  );
}
