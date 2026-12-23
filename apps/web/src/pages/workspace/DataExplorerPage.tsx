import React, { useEffect, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { Download, Search, SearchCode } from 'lucide-react';
import { Bar, BarChart, CartesianGrid, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts';
import { useAuth } from '../../app/AuthContext';
import { useToast } from '../../app/ToastContext';
import { apiDownload, apiRequest } from '../../lib/api';
import { formatNumber } from '../../lib/format';
import type { DatasetDto, ExploreResponse, PagedResult } from '../../types/api';
import { Button, EmptyState, ErrorBanner, PageHeader, SkeletonRows } from '../../components/ui';

export function DataExplorerPage() {
  const { activeOrganization } = useAuth();
  const { notify } = useToast();
  const [params] = useSearchParams();
  const [datasets, setDatasets] = useState<DatasetDto[]>([]);
  const [datasetId, setDatasetId] = useState(params.get('datasetId') || '');
  const [search, setSearch] = useState('');
  const [sortBy, setSortBy] = useState('');
  const [sortDir, setSortDir] = useState<'asc' | 'desc'>('asc');
  const [page, setPage] = useState(1);
  const [selectedHistCol, setSelectedHistCol] = useState('');
  const [result, setResult] = useState<ExploreResponse | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    void (async () => {
      try {
        const res = await apiRequest<PagedResult<DatasetDto>>('/datasets?page=1&pageSize=50&status=Ready');
        setDatasets(res.items);
        if (!datasetId && res.items[0]) setDatasetId(res.items[0].id);
      } catch (err) {
        setError(err instanceof Error ? err.message : 'Failed to load datasets.');
      }
    })();
  }, [activeOrganization?.id]);

  const runExplore = async (targetPage = page) => {
    if (!datasetId) return;
    setLoading(true);
    setError(null);
    try {
      const qs = new URLSearchParams({
        page: String(targetPage),
        pageSize: '20',
        sortDir,
        includeStats: 'true',
      });
      if (search.trim()) qs.set('search', search.trim());
      if (sortBy) qs.set('sortBy', sortBy);
      const res = await apiRequest<ExploreResponse>(`/datasets/${datasetId}/preview?${qs}`);
      setResult(res);
      const numCols = res.stats?.numeric_columns ?? [];
      if (numCols.length > 0 && !numCols.includes(selectedHistCol)) {
        setSelectedHistCol(numCols[0]);
      }
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to preview dataset.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    if (datasetId) void runExplore(page);
  }, [datasetId, page, sortBy, sortDir]);

  const handleSort = (col: string) => {
    if (sortBy === col) {
      setSortDir((d) => (d === 'asc' ? 'desc' : 'asc'));
    } else {
      setSortBy(col);
      setSortDir('asc');
    }
    setPage(1);
  };

  const handleExport = async () => {
    if (!datasetId) return;
    try {
      const qs = new URLSearchParams({ sortDir });
      if (search.trim()) qs.set('search', search.trim());
      if (sortBy) qs.set('sortBy', sortBy);
      await apiDownload(`/datasets/${datasetId}/export?${qs}`, 'filtered_dataset.csv');
      notify('success', 'CSV export started');
    } catch (err) {
      notify('error', 'Export failed', err instanceof Error ? err.message : undefined);
    }
  };

  const histData = (selectedHistCol && result?.stats?.histograms?.[selectedHistCol])
    ? result.stats.histograms[selectedHistCol].map((b) => ({
        range: `${b.bin_start.toFixed(0)}–${b.bin_end.toFixed(0)}`,
        count: b.count,
      }))
    : [];

  const corrCols = Object.keys(result?.stats?.correlations ?? {}).slice(0, 6);

  return (
    <div>
      <PageHeader
        title="Data Explorer"
        description="Inspect rows, search, sort, analyze numeric distributions, check correlations, and export filtered CSV slices."
        actions={
          <>
            <select
              value={datasetId}
              onChange={(e) => { setDatasetId(e.target.value); setPage(1); }}
              className="dl-input py-1.5 text-xs w-52"
            >
              {datasets.map((d) => (
                <option key={d.id} value={d.id}>{d.name}</option>
              ))}
            </select>
            <Button variant="secondary" size="sm" onClick={handleExport} disabled={!datasetId}>
              <Download className="h-3.5 w-3.5" /> Export CSV
            </Button>
          </>
        }
      />

      {error && <div className="mb-4"><ErrorBanner message={error} onRetry={() => runExplore(page)} /></div>}

      {datasets.length === 0 ? (
        <EmptyState
          icon={SearchCode}
          title="No ready datasets to explore"
          description="Upload and finish processing a dataset first, then return here to filter and inspect column statistics."
        />
      ) : (
        <div className="space-y-5">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <div className="flex items-center gap-2">
              <div className="relative">
                <Search className="h-3.5 w-3.5 text-ink-muted absolute left-2.5 top-1/2 -translate-y-1/2" />
                <input
                  value={search}
                  onChange={(e) => setSearch(e.target.value)}
                  onKeyDown={(e) => { if (e.key === 'Enter') { setPage(1); void runExplore(1); } }}
                  placeholder="Search across all columns..."
                  className="dl-input pl-8 py-1.5 text-xs w-64"
                />
              </div>
              <Button variant="secondary" size="sm" onClick={() => { setPage(1); void runExplore(1); }}>Apply</Button>
            </div>
            {result && (
              <p className="text-xs text-ink-muted tabular-nums">
                Showing {formatNumber(result.rows.length)} of {formatNumber(result.filtered_rows)} filtered rows ({formatNumber(result.total_rows)} total)
              </p>
            )}
          </div>

          {loading ? (
            <SkeletonRows rows={6} />
          ) : result && (
            <>
              <div className="dl-card overflow-x-auto">
                <table className="w-full text-left border-collapse text-xs">
                  <thead>
                    <tr className="bg-canvas border-b border-line text-ink-muted">
                      {result.columns.map((col) => (
                        <th
                          key={col}
                          onClick={() => handleSort(col)}
                          className="py-2.5 px-3 font-medium cursor-pointer hover:text-ink whitespace-nowrap select-none"
                        >
                          {col} {sortBy === col ? (sortDir === 'asc' ? '↑' : '↓') : ''}
                        </th>
                      ))}
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-line">
                    {result.rows.map((row, rIdx) => (
                      <tr key={rIdx} className="hover:bg-stone-50/70">
                        {result.columns.map((col) => (
                          <td key={col} className="py-2 px-3 whitespace-nowrap tabular-nums text-ink-secondary">
                            {row[col] === null || row[col] === undefined ? <span className="text-ink-muted italic">null</span> : String(row[col])}
                          </td>
                        ))}
                      </tr>
                    ))}
                  </tbody>
                </table>
                <div className="flex items-center justify-between px-4 py-2.5 border-t border-line bg-canvas text-xs">
                  <Button variant="secondary" size="sm" disabled={page <= 1} onClick={() => setPage((p) => p - 1)}>Previous</Button>
                  <span className="text-ink-muted tabular-nums">Page {page}</span>
                  <Button
                    variant="secondary"
                    size="sm"
                    disabled={page * result.page_size >= result.filtered_rows}
                    onClick={() => setPage((p) => p + 1)}
                  >
                    Next
                  </Button>
                </div>
              </div>

              {result.stats && (
                <div className="grid lg:grid-cols-2 gap-5">
                  <div className="dl-card p-5">
                    <div className="flex items-center justify-between gap-2 mb-3">
                      <h2 className="text-sm font-semibold text-ink">Distribution Histogram</h2>
                      <select
                        value={selectedHistCol}
                        onChange={(e) => setSelectedHistCol(e.target.value)}
                        className="dl-input py-1 text-xs w-40"
                      >
                        {result.stats.numeric_columns.map((c) => <option key={c} value={c}>{c}</option>)}
                      </select>
                    </div>
                    <div className="h-56">
                      <ResponsiveContainer width="100%" height="100%">
                        <BarChart data={histData}>
                          <CartesianGrid stroke="#E7E5E4" strokeDasharray="3 3" vertical={false} />
                          <XAxis dataKey="range" fontSize={10} stroke="#78716C" tickLine={false} axisLine={false} />
                          <YAxis fontSize={10} stroke="#78716C" tickLine={false} axisLine={false} />
                          <Tooltip contentStyle={{ fontSize: 12, borderRadius: 8, border: '1px solid #E7E5E4' }} />
                          <Bar dataKey="count" fill="#0F766E" radius={[4, 4, 0, 0]} />
                        </BarChart>
                      </ResponsiveContainer>
                    </div>
                  </div>

                  <div className="dl-card p-5 overflow-x-auto">
                    <h2 className="text-sm font-semibold text-ink mb-3">Correlation Matrix (Pearson r)</h2>
                    {corrCols.length < 2 ? (
                      <p className="text-xs text-ink-muted">At least two numeric columns are required.</p>
                    ) : (
                      <table className="w-full text-[11px] border-collapse">
                        <thead>
                          <tr>
                            <th className="p-1.5 text-left text-ink-muted"></th>
                            {corrCols.map((c) => (
                              <th key={c} className="p-1.5 font-medium text-ink-muted text-right truncate max-w-[80px]">{c}</th>
                            ))}
                          </tr>
                        </thead>
                        <tbody>
                          {corrCols.map((r) => (
                            <tr key={r}>
                              <td className="p-1.5 font-medium text-ink whitespace-nowrap">{r}</td>
                              {corrCols.map((c) => {
                                const val = result.stats?.correlations[r]?.[c];
                                const alpha = val !== null && val !== undefined ? Math.min(0.45, Math.abs(val) * 0.45) : 0;
                                const bg = val !== null && val !== undefined
                                  ? val >= 0 ? `rgba(15, 118, 110, ${alpha})` : `rgba(225, 29, 72, ${alpha})`
                                  : 'transparent';
                                return (
                                  <td key={c} className="p-1.5 text-right tabular-nums border border-line/60" style={{ background: bg }}>
                                    {val !== null && val !== undefined ? val.toFixed(2) : '—'}
                                  </td>
                                );
                              })}
                            </tr>
                          ))}
                        </tbody>
                      </table>
                    )}
                  </div>
                </div>
              )}
            </>
          )}
        </div>
      )}
    </div>
  );
}
