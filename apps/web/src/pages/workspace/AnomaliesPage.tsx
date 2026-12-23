import React, { useEffect, useState } from 'react';
import { AlertTriangle, Play } from 'lucide-react';
import { useAuth } from '../../app/AuthContext';
import { useToast } from '../../app/ToastContext';
import { apiRequest } from '../../lib/api';
import { formatNumber, formatPercent } from '../../lib/format';
import type { AnomalyEventDto, DatasetDto, PagedResult } from '../../types/api';
import { Button, EmptyState, ErrorBanner, PageHeader, SkeletonRows, StatusBadge } from '../../components/ui';

export function AnomaliesPage() {
  const { canEdit, activeOrganization } = useAuth();
  const { notify } = useToast();
  const [datasets, setDatasets] = useState<DatasetDto[]>([]);
  const [datasetId, setDatasetId] = useState('');
  const [detector, setDetector] = useState('IsolationForest');
  const [events, setEvents] = useState<AnomalyEventDto[]>([]);
  const [severityFilter, setSeverityFilter] = useState('');
  const [loading, setLoading] = useState(true);
  const [running, setRunning] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const load = async () => {
    setLoading(true);
    setError(null);
    try {
      const qs = new URLSearchParams();
      if (severityFilter) qs.set('severity', severityFilter);
      const [ds, ev] = await Promise.all([
        apiRequest<PagedResult<DatasetDto>>('/datasets?page=1&pageSize=50&status=Ready'),
        apiRequest<AnomalyEventDto[]>(`/anomalies?${qs}`),
      ]);
      setDatasets(ds.items);
      if (!datasetId && ds.items[0]) setDatasetId(ds.items[0].id);
      setEvents(ev);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load anomalies.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void load();
  }, [activeOrganization?.id, severityFilter]);

  const runDetection = async () => {
    if (!datasetId) return;
    setRunning(true);
    try {
      await apiRequest('/anomalies/detect', {
        method: 'POST',
        body: JSON.stringify({ datasetId, dateColumn: 'order_date', metric: 'revenue', detector, contamination: 0.03, groupBy: 'store_id' }),
      });
      notify('success', 'Anomaly detection queued', `${detector} scan initiated.`);
      await load();
    } catch (err) {
      notify('error', 'Failed to run detection', err instanceof Error ? err.message : undefined);
    } finally {
      setRunning(false);
    }
  };

  const updateStatus = async (id: string, status: 'Open' | 'Acknowledged' | 'Resolved') => {
    try {
      await apiRequest(`/anomalies/${id}/status`, {
        method: 'PATCH',
        body: JSON.stringify({ status }),
      });
      notify('success', `Marked as ${status}`);
      await load();
    } catch (err) {
      notify('error', 'Status update failed', err instanceof Error ? err.message : undefined);
    }
  };

  return (
    <div>
      <PageHeader
        title="Anomaly Detection"
        description="Identify unusual spikes and drops using Isolation Forest or robust MAD Z-score baselines with traceable business recommendations."
        actions={
          <div className="flex items-center gap-2 flex-wrap">
            <select value={severityFilter} onChange={(e) => setSeverityFilter(e.target.value)} className="dl-input py-1.5 text-xs w-36">
              <option value="">All severities</option>
              <option value="Critical">Critical</option>
              <option value="High">High</option>
              <option value="Medium">Medium</option>
              <option value="Low">Low</option>
            </select>
            {canEdit && datasets.length > 0 && (
              <>
                <select value={datasetId} onChange={(e) => setDatasetId(e.target.value)} className="dl-input py-1.5 text-xs w-44">
                  {datasets.map((d) => <option key={d.id} value={d.id}>{d.name}</option>)}
                </select>
                <select value={detector} onChange={(e) => setDetector(e.target.value)} className="dl-input py-1.5 text-xs w-36">
                  <option value="IsolationForest">Isolation Forest</option>
                  <option value="ZScore">MAD Z-Score</option>
                </select>
                <Button size="sm" loading={running} onClick={runDetection}>
                  <Play className="h-3.5 w-3.5" /> Scan
                </Button>
              </>
            )}
          </div>
        }
      />

      {error && <div className="mb-4"><ErrorBanner message={error} onRetry={load} /></div>}

      {loading ? (
        <SkeletonRows rows={5} />
      ) : events.length === 0 ? (
        <EmptyState
          icon={AlertTriangle}
          title="No anomaly events recorded"
          description="Run an Isolation Forest or MAD Z-Score scan on a ready dataset to surface unusual revenue spikes and stockout dips."
        />
      ) : (
        <div className="space-y-3">
          {events.map((ev) => (
            <div key={ev.id} className="dl-card p-4 flex flex-col lg:flex-row lg:items-start justify-between gap-4">
              <div className="space-y-1.5 flex-1 min-w-0">
                <div className="flex items-center gap-2 flex-wrap">
                  <StatusBadge status={ev.severity} />
                  <StatusBadge status={ev.status} />
                  <span className="text-xs font-semibold text-ink">{ev.detectedDate}</span>
                  <span className="text-xs text-ink-muted">• {ev.segmentKey} • {ev.detector}</span>
                </div>
                <p className="text-sm text-ink">{ev.explanation}</p>
                <p className="text-xs text-ink-secondary bg-canvas border border-line rounded-md px-3 py-2">
                  <strong className="text-ink">Recommended action:</strong> {ev.recommendation}
                </p>
              </div>
              <div className="flex lg:flex-col items-end justify-between gap-2 shrink-0">
                <div className="text-right tabular-nums">
                  <p className="text-sm font-semibold text-ink">{formatNumber(ev.observedValue, 2)}</p>
                  <p className="text-[11px] text-ink-muted">Expected {formatNumber(ev.expectedValue, 2)} ({formatPercent(ev.deviationPct, true)})</p>
                </div>
                {canEdit && (
                  <div className="flex gap-1.5">
                    {ev.status === 'Open' && (
                      <Button variant="secondary" size="sm" onClick={() => updateStatus(ev.id, 'Acknowledged')}>Acknowledge</Button>
                    )}
                    {ev.status !== 'Resolved' && (
                      <Button variant="ghost" size="sm" onClick={() => updateStatus(ev.id, 'Resolved')}>Resolve</Button>
                    )}
                  </div>
                )}
              </div>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
