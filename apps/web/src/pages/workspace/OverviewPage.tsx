import React, { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { AlertTriangle, Database, TrendingUp, UploadCloud } from 'lucide-react';
import { Area, AreaChart, CartesianGrid, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts';
import { useAuth } from '../../app/AuthContext';
import { apiRequest } from '../../lib/api';
import { formatCurrency, formatNumber, formatPercent } from '../../lib/format';
import type { AnalyticsOverview, DatasetDto, PagedResult, TimeSeriesPoint } from '../../types/api';
import { Button, EmptyState, ErrorBanner, MetricCard, PageHeader, SkeletonRows, StatusBadge } from '../../components/ui';

export function OverviewPage() {
  const { activeOrganization, canEdit } = useAuth();
  const [overview, setOverview] = useState<AnalyticsOverview | null>(null);
  const [series, setSeries] = useState<TimeSeriesPoint[]>([]);
  const [datasets, setDatasets] = useState<DatasetDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const load = async () => {
    setLoading(true);
    setError(null);
    try {
      const [ov, ts, ds] = await Promise.all([
        apiRequest<AnalyticsOverview>('/analytics/overview'),
        apiRequest<TimeSeriesPoint[]>('/analytics/sales?granularity=weekly'),
        apiRequest<PagedResult<DatasetDto>>('/datasets?page=1&pageSize=5'),
      ]);
      setOverview(ov);
      setSeries(ts);
      setDatasets(ds.items);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load workspace overview.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void load();
  }, [activeOrganization?.id]);

  const cur = activeOrganization?.currency || 'USD';

  return (
    <div>
      <PageHeader
        title="Overview"
        description={
          overview?.datasetName
            ? `Live metrics computed from "${overview.datasetName}"${overview.isDemo ? ' (Demo dataset)' : ''} • ${overview.dateRangeStart ?? ''} to ${overview.dateRangeEnd ?? ''}`
            : 'Monitor performance, data quality, forecasts, and anomalies across your organization.'
        }
        actions={
          canEdit ? (
            <Link to="/app/data-sources">
              <Button size="sm"><UploadCloud className="h-4 w-4" /> Upload dataset</Button>
            </Link>
          ) : undefined
        }
      />

      {error && <div className="mb-5"><ErrorBanner message={error} onRetry={load} /></div>}

      {loading ? (
        <SkeletonRows rows={6} />
      ) : !overview?.datasetId ? (
        <EmptyState
          icon={Database}
          title="No retail dataset imported yet"
          description="Upload a CSV, XLSX, or JSON business sales file to unlock KPI dashboards, exploration, ML forecasting, and anomaly alerts."
          action={
            canEdit ? (
              <Link to="/app/data-sources">
                <Button><UploadCloud className="h-4 w-4" /> Import your first dataset</Button>
              </Link>
            ) : undefined
          }
        />
      ) : (
        <div className="space-y-6">
          <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
            <MetricCard
              label="Total Revenue"
              value={formatCurrency(overview.totalRevenue, cur)}
              sublabel={`${formatNumber(overview.totalUnits)} units sold`}
              trend={overview.revenueGrowthPct}
            />
            <MetricCard
              label="Gross Margin"
              value={formatPercent(overview.grossMarginPct)}
              sublabel={`Avg order value ${formatCurrency(overview.avgOrderValue, cur)}`}
            />
            <MetricCard
              label="Next 30d Forecast"
              value={overview.forecastedNext30dRevenue !== null && overview.forecastedNext30dRevenue !== undefined
                ? formatCurrency(overview.forecastedNext30dRevenue, cur)
                : 'Not run'}
              sublabel={
                overview.latestForecastModel
                  ? `${overview.latestForecastModel} • MAE ${formatNumber(overview.latestForecastMae, 1)}`
                  : 'Run a forecast to generate projections'
              }
            />
            <MetricCard
              label="Open Anomalies"
              value={formatNumber(overview.openAnomalies)}
              sublabel={`${overview.criticalAnomalies} critical • ${overview.activeStores} stores, ${overview.activeProducts} SKUs`}
            />
          </div>

          <div className="grid lg:grid-cols-3 gap-5">
            <div className="dl-card p-5 lg:col-span-2">
              <div className="flex items-center justify-between mb-4">
                <div>
                  <h2 className="text-sm font-semibold text-ink">Weekly Revenue Trend</h2>
                  <p className="text-xs text-ink-muted">Aggregated directly from PostgreSQL/SQLite normalized sales records</p>
                </div>
                <Link to="/app/analytics" className="text-xs font-medium text-brand hover:underline">
                  Full analytics
                </Link>
              </div>
              <div className="h-64">
                <ResponsiveContainer width="100%" height="100%">
                  <AreaChart data={series} margin={{ top: 8, right: 12, left: 0, bottom: 0 }}>
                    <defs>
                      <linearGradient id="ovRev" x1="0" y1="0" x2="0" y2="1">
                        <stop offset="5%" stopColor="#0F766E" stopOpacity={0.18} />
                        <stop offset="95%" stopColor="#0F766E" stopOpacity={0.01} />
                      </linearGradient>
                    </defs>
                    <CartesianGrid stroke="#E7E5E4" strokeDasharray="3 3" vertical={false} />
                    <XAxis dataKey="date" stroke="#78716C" fontSize={11} tickLine={false} axisLine={false} />
                    <YAxis stroke="#78716C" fontSize={11} tickLine={false} axisLine={false} tickFormatter={(v) => `$${Math.round(v / 1000)}k`} />
                    <Tooltip
                      contentStyle={{ background: '#fff', border: '1px solid #E7E5E4', borderRadius: 8, fontSize: 12 }}
                      formatter={(val: number) => [formatCurrency(val, cur), 'Revenue']}
                    />
                    <Area type="monotone" dataKey="revenue" stroke="#0F766E" strokeWidth={2} fill="url(#ovRev)" />
                  </AreaChart>
                </ResponsiveContainer>
              </div>
            </div>

            <div className="dl-card p-5 flex flex-col">
              <div className="flex items-center justify-between mb-3">
                <h2 className="text-sm font-semibold text-ink">Recent Datasets</h2>
                <Link to="/app/datasets" className="text-xs font-medium text-brand hover:underline">
                  View all
                </Link>
              </div>
              <div className="space-y-2.5 flex-1">
                {datasets.map((d) => (
                  <div key={d.id} className="rounded-md border border-line bg-canvas px-3 py-2.5 flex items-center justify-between gap-2">
                    <div className="min-w-0">
                      <p className="text-xs font-medium text-ink truncate">{d.name}</p>
                      <p className="text-[11px] text-ink-muted tabular-nums">
                        {formatNumber(d.rowCount)} rows • {d.fileFormat}
                      </p>
                    </div>
                    <StatusBadge status={d.status} />
                  </div>
                ))}
              </div>
              <div className="mt-4 pt-3 border-t border-line flex items-center gap-2">
                <Link to="/app/forecasting" className="flex-1">
                  <Button variant="secondary" size="sm" className="w-full"><TrendingUp className="h-3.5 w-3.5" /> Forecast</Button>
                </Link>
                <Link to="/app/anomalies" className="flex-1">
                  <Button variant="secondary" size="sm" className="w-full"><AlertTriangle className="h-3.5 w-3.5" /> Anomalies</Button>
                </Link>
              </div>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
