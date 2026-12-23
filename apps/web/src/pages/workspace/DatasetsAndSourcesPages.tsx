import React, { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { Database, FileSpreadsheet, Search, ShieldCheck, Trash2, UploadCloud } from 'lucide-react';
import { useAuth } from '../../app/AuthContext';
import { useToast } from '../../app/ToastContext';
import { apiRequest } from '../../lib/api';
import { formatBytes, formatDate, formatNumber, safeJsonParse } from '../../lib/format';
import type { ColumnProfile, DatasetDto, DatasetQualityDto, PagedResult, QualityIssue } from '../../types/api';
import { Button, ConfirmDialog, EmptyState, ErrorBanner, Modal, PageHeader, SkeletonRows, StatusBadge } from '../../components/ui';

export function DataSourcesPage() {
  const { workspaces, canEdit } = useAuth();
  const { notify } = useToast();
  const [file, setFile] = useState<File | null>(null);
  const [name, setName] = useState('');
  const [description, setDescription] = useState('');
  const [workspaceId, setWorkspaceId] = useState(workspaces[0]?.id || '');
  const [uploading, setUploading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [lastUpload, setLastUpload] = useState<{ datasetId: string; jobId: string; name: string } | null>(null);

  useEffect(() => {
    if (!workspaceId && workspaces[0]?.id) setWorkspaceId(workspaces[0].id);
  }, [workspaces, workspaceId]);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    if (!file) return setError('Please select a CSV, XLSX, or JSON file to upload.');

    const ext = file.name.split('.').pop()?.toLowerCase();
    if (!ext || !['csv', 'xlsx', 'json'].includes(ext)) {
      return setError('Only CSV, XLSX, and JSON files are supported.');
    }

    const fd = new FormData();
    fd.append('file', file);
    fd.append('name', name.trim() || file.name.replace(/\.[^.]+$/, ''));
    if (description.trim()) fd.append('description', description.trim());
    if (workspaceId) fd.append('workspaceId', workspaceId);

    setUploading(true);
    try {
      const res = await apiRequest<{ datasetId: string; jobId: string; name: string }>('/datasets/upload', {
        method: 'POST',
        body: fd,
      });
      setLastUpload(res);
      setFile(null);
      setName('');
      setDescription('');
      notify('success', 'Dataset uploaded', 'Background profiling & quality validation queued.');
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Upload failed.');
    } finally {
      setUploading(false);
    }
  };

  return (
    <div>
      <PageHeader
        title="Data Sources"
        description="Import operational business data securely. Files are validated, checksummed, profiled, and normalized in the background."
      />

      {!canEdit ? (
        <ErrorBanner message="Your Viewer role has read-only access and cannot upload new datasets." />
      ) : (
        <div className="grid lg:grid-cols-3 gap-6">
          <form onSubmit={handleSubmit} className="dl-card p-6 lg:col-span-2 space-y-4">
            {error && <ErrorBanner message={error} />}
            {lastUpload && (
              <div className="rounded-lg border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-900 flex items-center justify-between gap-3">
                <span>
                  <strong>{lastUpload.name}</strong> queued for processing (Job ID: <code className="text-xs">{lastUpload.jobId.slice(0, 8)}</code>).
                </span>
                <Link to="/app/datasets" className="text-xs font-medium text-emerald-800 underline">
                  Track status
                </Link>
              </div>
            )}

            <div className="border-2 border-dashed border-line rounded-lg p-6 text-center bg-canvas">
              <UploadCloud className="h-8 w-8 text-brand mx-auto mb-2" />
              <p className="text-sm font-medium text-ink">
                {file ? file.name : 'Choose a CSV, XLSX, or JSON file'}
              </p>
              <p className="text-xs text-ink-muted mt-1">
                {file ? formatBytes(file.size) : 'Maximum file size: 50 MB'}
              </p>
              <input
                type="file"
                accept=".csv,.xlsx,.json"
                onChange={(e) => setFile(e.target.files?.[0] || null)}
                className="mt-3 text-xs text-ink-secondary file:mr-3 file:py-1.5 file:px-3 file:rounded-md file:border file:border-line file:bg-surface file:text-xs file:font-medium file:text-ink hover:file:bg-stone-50"
              />
            </div>

            <div className="grid sm:grid-cols-2 gap-4">
              <div>
                <label className="dl-label">Dataset name</label>
                <input className="dl-input" value={name} onChange={(e) => setName(e.target.value)} placeholder="FY2025 Retail Sales" />
              </div>
              <div>
                <label className="dl-label">Workspace</label>
                <select className="dl-input" value={workspaceId} onChange={(e) => setWorkspaceId(e.target.value)}>
                  {workspaces.map((w) => (
                    <option key={w.id} value={w.id}>{w.name}</option>
                  ))}
                </select>
              </div>
            </div>

            <div>
              <label className="dl-label">Description (optional)</label>
              <textarea className="dl-input min-h-[72px]" value={description} onChange={(e) => setDescription(e.target.value)} placeholder="Source system, date coverage, or notes..." />
            </div>

            <div className="flex justify-end">
              <Button type="submit" loading={uploading}>
                <UploadCloud className="h-4 w-4" /> Upload & validate dataset
              </Button>
            </div>
          </form>

          <div className="dl-card p-5 space-y-4 h-fit">
            <h2 className="text-sm font-semibold text-ink flex items-center gap-2">
              <FileSpreadsheet className="h-4 w-4 text-brand" /> Recommended Retail Schema
            </h2>
            <p className="text-xs text-ink-secondary leading-relaxed">
              Any tabular CSV/XLSX/JSON can be profiled and explored. To unlock SQL BI dashboards, product/store rankings, and inventory risk, include columns matching:
            </p>
            <div className="text-xs font-mono bg-canvas border border-line rounded-md p-3 space-y-1 text-ink-secondary">
              <div><strong className="text-ink">order_date</strong> (YYYY-MM-DD)</div>
              <div><strong className="text-ink">revenue</strong> (or quantity + unit_price)</div>
              <div>store_id, store_name, region</div>
              <div>product_id, product_name, category</div>
              <div>quantity, unit_price, discount, cost</div>
            </div>
            <p className="text-[11px] text-ink-muted">
              A reproducible sample file is available in <code className="bg-stone-100 px-1 rounded">data/sample/retail_sales_demo.csv</code>.
            </p>
          </div>
        </div>
      )}
    </div>
  );
}

export function DatasetsPage() {
  const { isAdmin, activeOrganization } = useAuth();
  const { notify } = useToast();
  const [data, setData] = useState<PagedResult<DatasetDto> | null>(null);
  const [search, setSearch] = useState('');
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [qualityModal, setQualityModal] = useState<DatasetQualityDto | null>(null);
  const [qualityDatasetName, setQualityDatasetName] = useState('');
  const [deleteTarget, setDeleteTarget] = useState<DatasetDto | null>(null);
  const [deleting, setDeleting] = useState(false);

  const load = async () => {
    setLoading(true);
    setError(null);
    try {
      const qs = new URLSearchParams({ page: '1', pageSize: '50' });
      if (search.trim()) qs.set('search', search.trim());
      setData(await apiRequest<PagedResult<DatasetDto>>(`/datasets?${qs}`));
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load datasets.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void load();
  }, [activeOrganization?.id]);

  const openQuality = async (ds: DatasetDto) => {
    try {
      const q = await apiRequest<DatasetQualityDto>(`/datasets/${ds.id}/quality`);
      setQualityDatasetName(ds.name);
      setQualityModal(q);
    } catch (err) {
      notify('error', 'Quality report unavailable', err instanceof Error ? err.message : undefined);
    }
  };

  const handleDelete = async () => {
    if (!deleteTarget) return;
    setDeleting(true);
    try {
      await apiRequest(`/datasets/${deleteTarget.id}`, { method: 'DELETE' });
      notify('success', 'Dataset deleted', deleteTarget.name);
      setDeleteTarget(null);
      void load();
    } catch (err) {
      notify('error', 'Could not delete dataset', err instanceof Error ? err.message : undefined);
    } finally {
      setDeleting(false);
    }
  };

  const profiles = qualityModal ? safeJsonParse<ColumnProfile[]>(qualityModal.columnProfilesJson, []) : [];
  const issues = qualityModal ? safeJsonParse<QualityIssue[]>(qualityModal.issuesJson, []) : [];

  return (
    <div>
      <PageHeader
        title="Datasets"
        description="Manage imported datasets, review background processing status, and inspect data quality reports."
        actions={
          <div className="flex items-center gap-2">
            <div className="relative">
              <Search className="h-3.5 w-3.5 text-ink-muted absolute left-2.5 top-1/2 -translate-y-1/2" />
              <input
                value={search}
                onChange={(e) => setSearch(e.target.value)}
                onKeyDown={(e) => e.key === 'Enter' && void load()}
                placeholder="Search datasets..."
                className="dl-input pl-8 py-1.5 text-xs w-48"
              />
            </div>
            <Button variant="secondary" size="sm" onClick={load}>Refresh</Button>
            <Link to="/app/data-sources"><Button size="sm"><UploadCloud className="h-3.5 w-3.5" /> Upload</Button></Link>
          </div>
        }
      />

      {error && <div className="mb-4"><ErrorBanner message={error} onRetry={load} /></div>}

      {loading ? (
        <SkeletonRows rows={5} />
      ) : !data || data.items.length === 0 ? (
        <EmptyState
          icon={Database}
          title="No datasets found"
          description="Upload a CSV, XLSX, or JSON file from Data Sources to begin exploring and forecasting."
          action={<Link to="/app/data-sources"><Button>Go to Data Sources</Button></Link>}
        />
      ) : (
        <div className="dl-card overflow-x-auto">
          <table className="w-full text-left border-collapse">
            <thead>
              <tr className="border-b border-line bg-canvas text-[11px] uppercase tracking-wider text-ink-muted">
                <th className="py-2.5 px-4 font-medium">Dataset</th>
                <th className="py-2.5 px-4 font-medium">Format</th>
                <th className="py-2.5 px-4 font-medium text-right">Rows</th>
                <th className="py-2.5 px-4 font-medium text-right">Quality</th>
                <th className="py-2.5 px-4 font-medium">Status</th>
                <th className="py-2.5 px-4 font-medium">Uploaded</th>
                <th className="py-2.5 px-4 font-medium text-right">Actions</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-line text-sm">
              {data.items.map((ds) => (
                <tr key={ds.id} className="hover:bg-stone-50/70">
                  <td className="py-3 px-4">
                    <div className="font-medium text-ink flex items-center gap-1.5">
                      {ds.name}
                      {ds.isDemo && <span className="text-[10px] px-1.5 py-0.5 rounded bg-stone-100 text-ink-secondary">DEMO</span>}
                    </div>
                    <div className="text-xs text-ink-muted">{ds.originalFileName} • {formatBytes(ds.fileSizeBytes)}</div>
                    {ds.errorMessage && <div className="text-xs text-rose-700 mt-0.5">{ds.errorMessage}</div>}
                  </td>
                  <td className="py-3 px-4 text-xs text-ink-secondary">{ds.fileFormat}</td>
                  <td className="py-3 px-4 text-xs text-right tabular-nums text-ink">{formatNumber(ds.rowCount)}</td>
                  <td className="py-3 px-4 text-xs text-right tabular-nums font-medium text-ink">
                    {ds.qualityScore !== null && ds.qualityScore !== undefined ? `${ds.qualityScore.toFixed(1)}/100` : '—'}
                  </td>
                  <td className="py-3 px-4"><StatusBadge status={ds.status} /></td>
                  <td className="py-3 px-4 text-xs text-ink-muted">{formatDate(ds.createdAt)}</td>
                  <td className="py-3 px-4 text-right whitespace-nowrap space-x-1">
                    {ds.status === 'Ready' && (
                      <>
                        <Button variant="ghost" size="sm" onClick={() => openQuality(ds)}>
                          <ShieldCheck className="h-3.5 w-3.5" /> Quality
                        </Button>
                        <Link to={`/app/explorer?datasetId=${ds.id}`}>
                          <Button variant="ghost" size="sm">Explore</Button>
                        </Link>
                      </>
                    )}
                    {isAdmin && (
                      <Button variant="ghost" size="sm" onClick={() => setDeleteTarget(ds)} aria-label="Delete dataset">
                        <Trash2 className="h-3.5 w-3.5 text-rose-600" />
                      </Button>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      <Modal
        open={!!qualityModal}
        title={`Data Quality Report — ${qualityDatasetName}`}
        description={
          qualityModal
            ? `Score: ${qualityModal.qualityScore.toFixed(1)}/100 • ${formatNumber(qualityModal.rawRowCount)} raw rows • ${formatNumber(qualityModal.duplicateRows)} duplicates • ${formatNumber(qualityModal.missingCellCount)} missing cells`
            : undefined
        }
        onClose={() => setQualityModal(null)}
      >
        <div className="space-y-4">
          <div>
            <h3 className="text-xs font-semibold uppercase tracking-wider text-ink-muted mb-2">Detected Issues</h3>
            <div className="space-y-1.5">
              {issues.map((iss, i) => (
                <div key={i} className="rounded-md border border-line bg-canvas px-3 py-2 text-xs text-ink-secondary flex items-start justify-between gap-2">
                  <span>{iss.message}</span>
                  <StatusBadge status={iss.severity} />
                </div>
              ))}
            </div>
          </div>
          <div>
            <h3 className="text-xs font-semibold uppercase tracking-wider text-ink-muted mb-2">Column Profiles</h3>
            <div className="border border-line rounded-md overflow-hidden">
              <table className="w-full text-xs text-left">
                <thead className="bg-canvas border-b border-line text-ink-muted">
                  <tr>
                    <th className="py-1.5 px-2.5">Column</th>
                    <th className="py-1.5 px-2.5">Type</th>
                    <th className="py-1.5 px-2.5 text-right">Missing</th>
                    <th className="py-1.5 px-2.5 text-right">Unique</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-line">
                  {profiles.map((p) => (
                    <tr key={p.name}>
                      <td className="py-1.5 px-2.5 font-medium text-ink">{p.name}</td>
                      <td className="py-1.5 px-2.5 text-ink-secondary">{p.inferred_type}</td>
                      <td className="py-1.5 px-2.5 text-right tabular-nums">{(p.missing_ratio * 100).toFixed(1)}%</td>
                      <td className="py-1.5 px-2.5 text-right tabular-nums">{formatNumber(p.unique_count)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        </div>
      </Modal>

      <ConfirmDialog
        open={!!deleteTarget}
        title="Delete dataset?"
        description={`This permanently removes "${deleteTarget?.name}", its normalized records, and associated forecasts/reports.`}
        confirmLabel="Delete"
        loading={deleting}
        onCancel={() => setDeleteTarget(null)}
        onConfirm={handleDelete}
      />
    </div>
  );
}
