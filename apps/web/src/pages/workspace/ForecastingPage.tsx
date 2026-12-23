import React, { useEffect, useState } from 'react';
import { Play, TrendingUp } from 'lucide-react';
import {
  Area,
  CartesianGrid,
  ComposedChart,
  Line,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import { useAuth } from '../../app/AuthContext';
import { useToast } from '../../app/ToastContext';
import { apiRequest } from '../../lib/api';
import { formatDate, formatNumber, safeJsonParse } from '../../lib/format';
import type { DatasetDto, ForecastRunDetail, ForecastRunSummary, PagedResult } from '../../types/api';
import { Button, EmptyState, ErrorBanner, MetricCard, PageHeader, SkeletonRows, StatusBadge } from '../../components/ui';

interface ModelEval {
  model_type: string;
  mae: number;
  rmse: number;
  mape: number | null;
  mape_excluded_zero_count: number;
  smape: number;
}

interface FeatureImp {
  feature: string;
  importance: number;
}

export function ForecastingPage() {
  const { canEdit, activeOrganization } = useAuth();
  const { notify } = useToast();
  const [datasets, setDatasets] = useState<DatasetDto[]>([]);
  const [runs, setRuns] = useState<ForecastRunSummary[]>([]);
  const [selectedRun, setSelectedRun] = useState<ForecastRunDetail | null>(null);
  const [loading, setLoading] = useState(true);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const [datasetId, setDatasetId] = useState('');
  const [targetMetric, setTargetMetric] = useState('revenue');
  const [modelType, setModelType] = useState('GradientBoosting');
  const [granularity, setGranularity] = useState('daily');
  const [horizonDays, setHorizonDays] = useState(30);

  const loadRuns = async (pickFirst = false) => {
    try {
      const list = await apiRequest<ForecastRunSummary[]>('/forecasts');
      setRuns(list);
      if (pickFirst && list[0]) {
        const detail = await apiRequest<ForecastRunDetail>(`/forecasts/${list[0].id}`);
        setSelectedRun(detail);
      }
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load forecast history.');
    }
  };

  useEffect(() => {
    void (async () => {
      setLoading(true);
      try {
        const ds = await apiRequest<PagedResult<DatasetDto>>('/datasets?page=1&pageSize=50&status=Ready');
        setDatasets(ds.items);
        if (ds.items[0]) setDatasetId(ds.items[0].id);
        await loadRuns(true);
      } finally {
        setLoading(false);
      }
    })();
  }, [activeOrganization?.id]);

  const handleSelectRun = async (id: string) => {
    try {
      const detail = await apiRequest<ForecastRunDetail>(`/forecasts/${id}`);
      setSelectedRun(detail);
    } catch (err) {
      notify('error', 'Failed to load forecast details', err instanceof Error ? err.message : undefined);
    }
  };

  const handleRunForecast = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!datasetId) return;
    setSubmitting(true);
    setError(null);
    try {
      await apiRequest('/forecasts', {
        method: 'POST',
        body: JSON.stringify({ datasetId, dateColumn: 'order_date', targetMetric, modelType, granularity, horizonDays }),
      });
      notify('success', 'Forecast run queued', `${modelType} (${horizonDays}d horizon)`);
      await loadRuns(false);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Could not queue forecast run.');
    } finally {
      setSubmitting(false);
    }
  };

  const comparison = selectedRun ? safeJsonParse<ModelEval[]>(selectedRun.metricsComparisonJson, []) : [];
  const importances = selectedRun ? safeJsonParse<FeatureImp[]>(selectedRun.featureImportanceJson, []) : [];
  const notes = selectedRun ? safeJsonParse<string[]>(selectedRun.methodologyNotesJson, []) : [];

  const chartData = (selectedRun?.predictions ?? []).map((p) => ({
    date: p.targetDate,
    actual: p.actualValue,
    predicted: p.predictedValue,
    band: [p.lowerBound, p.upperBound],
    lower: p.lowerBound,
    upper: p.upperBound,
  }));

  return (
    <div>
      <PageHeader
        title="Predictive Forecasting"
        description="Chronological train/test validation comparing Seasonal-Naive Baseline, Random Forest, and Gradient Boosting."
        actions={<Button variant="secondary" size="sm" onClick={() => loadRuns(false)}>Refresh runs</Button>}
      />

      {error && <div className="mb-4"><ErrorBanner message={error} /></div>}

      {canEdit && datasets.length > 0 && (
        <form onSubmit={handleRunForecast} className="dl-card p-4 mb-6 grid sm:grid-cols-2 lg:grid-cols-6 gap-3 items-end">
          <div>
            <label className="dl-label">Dataset</label>
            <select value={datasetId} onChange={(e) => setDatasetId(e.target.value)} className="dl-input py-1.5 text-xs">
              {datasets.map((d) => <option key={d.id} value={d.id}>{d.name}</option>)}
            </select>
          </div>
          <div>
            <label className="dl-label">Target metric</label>
            <select value={targetMetric} onChange={(e) => setTargetMetric(e.target.value)} className="dl-input py-1.5 text-xs">
              <option value="revenue">Revenue</option>
              <option value="quantity">Demand (Quantity)</option>
            </select>
          </div>
          <div>
            <label className="dl-label">Model</label>
            <select value={modelType} onChange={(e) => setModelType(e.target.value)} className="dl-input py-1.5 text-xs">
              <option value="GradientBoosting">Gradient Boosting</option>
              <option value="RandomForest">Random Forest</option>
              <option value="Baseline">Seasonal-Naive Baseline</option>
            </select>
          </div>
          <div>
            <label className="dl-label">Granularity</label>
            <select value={granularity} onChange={(e) => setGranularity(e.target.value)} className="dl-input py-1.5 text-xs">
              <option value="daily">Daily</option>
              <option value="weekly">Weekly</option>
            </select>
          </div>
          <div>
            <label className="dl-label">Horizon (days)</label>
            <input type="number" min={7} max={180} value={horizonDays} onChange={(e) => setHorizonDays(Number(e.target.value))} className="dl-input py-1.5 text-xs tabular-nums" />
          </div>
          <Button type="submit" loading={submitting} size="sm" className="h-[34px]">
            <Play className="h-3.5 w-3.5" /> Run forecast
          </Button>
        </form>
      )}

      {loading ? (
        <SkeletonRows rows={6} />
      ) : runs.length === 0 ? (
        <EmptyState
          icon={TrendingUp}
          title="No forecast runs yet"
          description="Select a ready dataset above and execute a time-validated forecasting model to evaluate MAE, RMSE, SMAPE, and future demand projections."
        />
      ) : (
        <div className="grid lg:grid-cols-4 gap-5">
          <div className="dl-card p-3 space-y-1.5 h-fit">
            <h2 className="text-xs font-semibold uppercase tracking-wider text-ink-muted px-2 py-1">Model Run History</h2>
            {runs.map((r) => (
              <button
                key={r.id}
                onClick={() => handleSelectRun(r.id)}
                className={`w-full text-left rounded-md px-2.5 py-2 border transition-colors ${
                  selectedRun?.summary.id === r.id ? 'bg-brand-soft border-brand-border' : 'bg-canvas border-transparent hover:border-line'
                }`}
              >
                <div className="flex items-center justify-between gap-2">
                  <span className="text-xs font-medium text-ink truncate">{r.modelType}</span>
                  <StatusBadge status={r.status} />
                </div>
                <p className="text-[11px] text-ink-muted mt-0.5 truncate">{r.datasetName} • {r.targetMetric}</p>
                <p className="text-[11px] text-ink-secondary tabular-nums">
                  {r.status === 'Completed' ? `MAE ${formatNumber(r.mae, 1)} • ${r.horizonDays}d` : formatDate(r.createdAt)}
                </p>
              </button>
            ))}
          </div>

          <div className="lg:col-span-3 space-y-5">
            {selectedRun && (
              <>
                <div className="grid sm:grid-cols-4 gap-3">
                  <MetricCard label="Selected MAE" value={formatNumber(selectedRun.summary.mae, 2)} sublabel={`Baseline: ${formatNumber(selectedRun.summary.baselineMae, 2)}`} />
                  <MetricCard label="RMSE" value={formatNumber(selectedRun.summary.rmse, 2)} sublabel="Penalizes large errors" />
                  <MetricCard label="SMAPE" value={`${formatNumber(selectedRun.summary.smape, 2)}%`} sublabel="Zero-safe symmetric error" />
                  <MetricCard label="MAPE" value={selectedRun.summary.mape !== null && selectedRun.summary.mape !== undefined ? `${formatNumber(selectedRun.summary.mape, 2)}%` : 'N/A'} sublabel={`${selectedRun.testPoints} holdout pts`} />
                </div>

                {selectedRun.summary.status === 'Completed' && (
                  <div className="dl-card p-5">
                    <div className="mb-3">
                      <h2 className="text-sm font-semibold text-ink">Holdout Validation & Future Forecast</h2>
                      <p className="text-xs text-ink-muted">
                        Train: {selectedRun.summary.trainStart} → {selectedRun.summary.trainEnd} ({selectedRun.trainPoints} pts) • Holdout: {selectedRun.summary.testStart} → {selectedRun.summary.testEnd} ({selectedRun.testPoints} pts)
                      </p>
                    </div>
                    <div className="h-72">
                      <ResponsiveContainer width="100%" height="100%">
                        <ComposedChart data={chartData}>
                          <CartesianGrid stroke="#E7E5E4" strokeDasharray="3 3" vertical={false} />
                          <XAxis dataKey="date" fontSize={10} stroke="#78716C" tickLine={false} axisLine={false} />
                          <YAxis fontSize={10} stroke="#78716C" tickLine={false} axisLine={false} />
                          <Tooltip contentStyle={{ fontSize: 12, borderRadius: 8, border: '1px solid #E7E5E4' }} />
                          <Area type="monotone" dataKey="upper" stroke="none" fill="#0D9488" fillOpacity={0.12} name="Upper 90%" />
                          <Line type="monotone" dataKey="actual" stroke="#1C1917" strokeWidth={2} dot={false} name="Actual" connectNulls={false} />
                          <Line type="monotone" dataKey="predicted" stroke="#0F766E" strokeWidth={2} strokeDasharray="4 4" dot={false} name="Predicted" />
                        </ComposedChart>
                      </ResponsiveContainer>
                    </div>
                  </div>
                )}

                <div className="grid md:grid-cols-2 gap-5">
                  <div className="dl-card p-4">
                    <h3 className="text-xs font-semibold uppercase tracking-wider text-ink-muted mb-2.5">Model Comparison (Same Holdout Split)</h3>
                    <table className="w-full text-xs text-left">
                      <thead className="border-b border-line text-ink-muted">
                        <tr>
                          <th className="py-1.5">Model</th>
                          <th className="py-1.5 text-right">MAE</th>
                          <th className="py-1.5 text-right">RMSE</th>
                          <th className="py-1.5 text-right">SMAPE</th>
                        </tr>
                      </thead>
                      <tbody className="divide-y divide-line tabular-nums">
                        {comparison.map((m) => (
                          <tr key={m.model_type} className={m.model_type === selectedRun.summary.modelType ? 'font-semibold text-brand' : 'text-ink-secondary'}>
                            <td className="py-1.5">{m.model_type}</td>
                            <td className="py-1.5 text-right">{formatNumber(m.mae, 2)}</td>
                            <td className="py-1.5 text-right">{formatNumber(m.rmse, 2)}</td>
                            <td className="py-1.5 text-right">{formatNumber(m.smape, 2)}%</td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>

                  <div className="dl-card p-4">
                    <h3 className="text-xs font-semibold uppercase tracking-wider text-ink-muted mb-2.5">Top Feature Importances</h3>
                    {importances.length === 0 ? (
                      <p className="text-xs text-ink-muted">Baseline model does not use feature weights.</p>
                    ) : (
                      <div className="space-y-2">
                        {importances.slice(0, 6).map((fi) => (
                          <div key={fi.feature}>
                            <div className="flex justify-between text-xs mb-0.5">
                              <span className="font-mono text-ink">{fi.feature}</span>
                              <span className="tabular-nums text-ink-secondary">{(fi.importance * 100).toFixed(1)}%</span>
                            </div>
                            <div className="h-1.5 rounded bg-stone-100 overflow-hidden">
                              <div className="h-full bg-brand rounded" style={{ width: `${Math.min(100, fi.importance * 100)}%` }} />
                            </div>
                          </div>
                        ))}
                      </div>
                    )}
                  </div>
                </div>

                {notes.length > 0 && (
                  <div className="rounded-lg border border-line bg-surface p-4 text-xs text-ink-secondary space-y-1">
                    <p className="font-semibold text-ink">Validation & Anti-Leakage Notes</p>
                    {notes.map((n, i) => <p key={i}>• {n}</p>)}
                  </div>
                )}
              </>
            )}
          </div>
        </div>
      )}
    </div>
  );
}
