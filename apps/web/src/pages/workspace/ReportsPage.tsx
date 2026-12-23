import React, { useEffect, useState } from 'react';
import { Download, FileText, Plus } from 'lucide-react';
import { useAuth } from '../../app/AuthContext';
import { useToast } from '../../app/ToastContext';
import { apiDownload, apiRequest } from '../../lib/api';
import { formatBytes, formatDate } from '../../lib/format';
import type { DatasetDto, PagedResult, ReportDto } from '../../types/api';
import { Button, EmptyState, ErrorBanner, PageHeader, SkeletonRows, StatusBadge } from '../../components/ui';

export function ReportsPage() {
  const { canEdit, activeOrganization } = useAuth();
  const { notify } = useToast();
  const [datasets, setDatasets] = useState<DatasetDto[]>([]);
  const [reports, setReports] = useState<ReportDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [creating, setCreating] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const [datasetId, setDatasetId] = useState('');
  const [title, setTitle] = useState('Executive Performance Summary');
  const [reportType, setReportType] = useState('ExecutiveSummary');
  const [format, setFormat] = useState<'PDF' | 'CSV'>('PDF');

  const load = async () => {
    setLoading(true);
    setError(null);
    try {
      const [ds, rpt] = await Promise.all([
        apiRequest<PagedResult<DatasetDto>>('/datasets?page=1&pageSize=50&status=Ready'),
        apiRequest<ReportDto[]>('/reports'),
      ]);
      setDatasets(ds.items);
      if (!datasetId && ds.items[0]) setDatasetId(ds.items[0].id);
      setReports(rpt);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load reports.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void load();
  }, [activeOrganization?.id]);

  const handleGenerate = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!datasetId || !title.trim()) return;
    setCreating(true);
    try {
      await apiRequest('/reports', {
        method: 'POST',
        body: JSON.stringify({ datasetId, title: title.trim(), reportType, format }),
      });
      notify('success', 'Report generation queued', `${title.trim()} (${format})`);
      await load();
    } catch (err) {
      notify('error', 'Failed to request report', err instanceof Error ? err.message : undefined);
    } finally {
      setCreating(false);
    }
  };

  const handleDownload = async (r: ReportDto) => {
    try {
      await apiDownload(`/reports/${r.id}/download`, `${r.title}.${r.format.toLowerCase()}`);
    } catch (err) {
      notify('error', 'Download failed', err instanceof Error ? err.message : undefined);
    }
  };

  return (
    <div>
      <PageHeader
        title="Reports & Exports"
        description="Generate executive PDF and structured CSV reports from live verified metrics and maintain full report history."
        actions={<Button variant="secondary" size="sm" onClick={load}>Refresh</Button>}
      />

      {error && <div className="mb-4"><ErrorBanner message={error} onRetry={load} /></div>}

      {canEdit && datasets.length > 0 && (
        <form onSubmit={handleGenerate} className="dl-card p-4 mb-6 grid sm:grid-cols-2 lg:grid-cols-5 gap-3 items-end">
          <div>
            <label className="dl-label">Report title</label>
            <input className="dl-input py-1.5 text-xs" value={title} onChange={(e) => setTitle(e.target.value)} required />
          </div>
          <div>
            <label className="dl-label">Dataset</label>
            <select className="dl-input py-1.5 text-xs" value={datasetId} onChange={(e) => setDatasetId(e.target.value)}>
              {datasets.map((d) => <option key={d.id} value={d.id}>{d.name}</option>)}
            </select>
          </div>
          <div>
            <label className="dl-label">Type</label>
            <select className="dl-input py-1.5 text-xs" value={reportType} onChange={(e) => setReportType(e.target.value)}>
              <option value="ExecutiveSummary">Executive Summary</option>
              <option value="RevenueAnalysis">Revenue Analysis</option>
              <option value="ProductPerformance">Product Performance</option>
              <option value="StorePerformance">Store Performance</option>
              <option value="InventoryRisk">Inventory Risk</option>
            </select>
          </div>
          <div>
            <label className="dl-label">Format</label>
            <select className="dl-input py-1.5 text-xs" value={format} onChange={(e) => setFormat(e.target.value as 'PDF' | 'CSV')}>
              <option value="PDF">PDF Executive Report</option>
              <option value="CSV">CSV Data Table</option>
            </select>
          </div>
          <Button type="submit" loading={creating} size="sm" className="h-[34px]">
            <Plus className="h-3.5 w-3.5" /> Generate
          </Button>
        </form>
      )}

      {loading ? (
        <SkeletonRows rows={4} />
      ) : reports.length === 0 ? (
        <EmptyState
          icon={FileText}
          title="No reports generated yet"
          description="Generate a PDF or CSV report above. Completed reports are stored securely and scoped to your organization."
        />
      ) : (
        <div className="dl-card overflow-x-auto">
          <table className="w-full text-left border-collapse text-xs">
            <thead>
              <tr className="bg-canvas border-b border-line text-ink-muted uppercase tracking-wider text-[11px]">
                <th className="py-2.5 px-4 font-medium">Report</th>
                <th className="py-2.5 px-4 font-medium">Type</th>
                <th className="py-2.5 px-4 font-medium">Format</th>
                <th className="py-2.5 px-4 font-medium">Status</th>
                <th className="py-2.5 px-4 font-medium text-right">Size</th>
                <th className="py-2.5 px-4 font-medium">Created</th>
                <th className="py-2.5 px-4 font-medium text-right">Download</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-line">
              {reports.map((r) => (
                <tr key={r.id} className="hover:bg-stone-50/70">
                  <td className="py-3 px-4 font-medium text-ink">
                    {r.title}
                    <div className="text-[11px] font-normal text-ink-muted">{r.datasetName}</div>
                  </td>
                  <td className="py-3 px-4 text-ink-secondary">{r.reportType}</td>
                  <td className="py-3 px-4 text-ink-secondary">{r.format}</td>
                  <td className="py-3 px-4"><StatusBadge status={r.status} /></td>
                  <td className="py-3 px-4 text-right tabular-nums text-ink-secondary">{r.fileSizeBytes > 0 ? formatBytes(r.fileSizeBytes) : '—'}</td>
                  <td className="py-3 px-4 text-ink-muted">{formatDate(r.createdAt)}</td>
                  <td className="py-3 px-4 text-right">
                    <Button variant="secondary" size="sm" disabled={r.status !== 'Completed'} onClick={() => handleDownload(r)}>
                      <Download className="h-3.5 w-3.5" /> Download
                    </Button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}
