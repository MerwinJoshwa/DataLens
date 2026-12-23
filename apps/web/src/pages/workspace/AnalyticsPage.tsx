import React, { useEffect, useState } from 'react';
import { BarChart2 } from 'lucide-react';
import {
  Bar,
  BarChart,
  CartesianGrid,
  Line,
  LineChart,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import { useAuth } from '../../app/AuthContext';
import { apiRequest } from '../../lib/api';
import { formatCurrency, formatNumber, formatPercent } from '../../lib/format';
import type { AnalyticsTrends, DatasetDto, PagedResult, ProductPerformance, TimeSeriesPoint } from '../../types/api';
import { EmptyState, ErrorBanner, PageHeader, SkeletonRows } from '../../components/ui';

export function AnalyticsPage() {
  const { activeOrganization } = useAuth();
  const [datasets, setDatasets] = useState<DatasetDto[]>([]);
  const [datasetId, setDatasetId] = useState('');
  const [granularity, setGranularity] = useState<'daily' | 'weekly' | 'monthly'>('monthly');
  const [series, setSeries] = useState<TimeSeriesPoint[]>([]);
  const [products, setProducts] = useState<ProductPerformance[]>([]);
  const [trends, setTrends] = useState<AnalyticsTrends | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const cur = activeOrganization?.currency || 'USD';

  useEffect(() => {
    void (async () => {
      try {
        const ds = await apiRequest<PagedResult<DatasetDto>>('/datasets?page=1&pageSize=50&status=Ready');
        const retail = ds.items.filter((x) => x.isRetailCompatible);
        setDatasets(retail);
        if (retail[0]) setDatasetId(retail[0].id);
        else setLoading(false);
      } catch (err) {
        setError(err instanceof Error ? err.message : 'Failed to load datasets.');
        setLoading(false);
      }
    })();
  }, [activeOrganization?.id]);

  useEffect(() => {
    if (!datasetId) return;
    void (async () => {
      setLoading(true);
      setError(null);
      try {
        const [ts, prod, tr] = await Promise.all([
          apiRequest<TimeSeriesPoint[]>(`/analytics/sales?datasetId=${datasetId}&granularity=${granularity}`),
          apiRequest<ProductPerformance[]>(`/analytics/products?datasetId=${datasetId}&limit=15`),
          apiRequest<AnalyticsTrends>(`/analytics/trends?datasetId=${datasetId}`),
        ]);
        setSeries(ts);
        setProducts(prod);
        setTrends(tr);
      } catch (err) {
        setError(err instanceof Error ? err.message : 'Failed to load analytics.');
      } finally {
        setLoading(false);
      }
    })();
  }, [datasetId, granularity]);

  return (
    <div>
      <PageHeader
        title="Business Analytics"
        description="Revenue trends, store share, day-of-week seasonality, product margins, and velocity-based inventory risk."
        actions={
          datasets.length > 0 && (
            <>
              <select value={datasetId} onChange={(e) => setDatasetId(e.target.value)} className="dl-input py-1.5 text-xs w-48">
                {datasets.map((d) => <option key={d.id} value={d.id}>{d.name}</option>)}
              </select>
              <select value={granularity} onChange={(e) => setGranularity(e.target.value as 'daily' | 'weekly' | 'monthly')} className="dl-input py-1.5 text-xs w-32">
                <option value="daily">Daily</option>
                <option value="weekly">Weekly</option>
                <option value="monthly">Monthly</option>
              </select>
            </>
          )
        }
      />

      {error && <div className="mb-4"><ErrorBanner message={error} /></div>}

      {loading ? (
        <SkeletonRows rows={6} />
      ) : datasets.length === 0 ? (
        <EmptyState
          icon={BarChart2}
          title="No retail-compatible dataset found"
          description="Upload a sales CSV containing order_date and revenue (or quantity + unit_price) to view business analytics."
        />
      ) : (
        <div className="space-y-6">
          <div className="dl-card p-5">
            <h2 className="text-sm font-semibold text-ink mb-4">Revenue & Cost Over Time ({granularity})</h2>
            <div className="h-64">
              <ResponsiveContainer width="100%" height="100%">
                <LineChart data={series}>
                  <CartesianGrid stroke="#E7E5E4" strokeDasharray="3 3" vertical={false} />
                  <XAxis dataKey="date" fontSize={11} stroke="#78716C" tickLine={false} axisLine={false} />
                  <YAxis fontSize={11} stroke="#78716C" tickLine={false} axisLine={false} tickFormatter={(v) => `$${Math.round(v / 1000)}k`} />
                  <Tooltip contentStyle={{ fontSize: 12, borderRadius: 8, border: '1px solid #E7E5E4' }} formatter={(v: number) => formatCurrency(v, cur)} />
                  <Line type="monotone" dataKey="revenue" name="Revenue" stroke="#0F766E" strokeWidth={2} dot={false} />
                  <Line type="monotone" dataKey="cost" name="Cost" stroke="#78716C" strokeWidth={1.5} strokeDasharray="4 4" dot={false} />
                </LineChart>
              </ResponsiveContainer>
            </div>
          </div>

          <div className="grid lg:grid-cols-2 gap-5">
            <div className="dl-card p-5">
              <h2 className="text-sm font-semibold text-ink mb-3">Store Performance</h2>
              <div className="h-56">
                <ResponsiveContainer width="100%" height="100%">
                  <BarChart data={trends?.storeComparison ?? []} layout="vertical" margin={{ left: 10 }}>
                    <CartesianGrid stroke="#E7E5E4" strokeDasharray="3 3" horizontal={false} />
                    <XAxis type="number" fontSize={11} stroke="#78716C" tickLine={false} axisLine={false} tickFormatter={(v) => `$${Math.round(v / 1000)}k`} />
                    <YAxis type="category" dataKey="storeName" fontSize={11} stroke="#57534E" width={115} tickLine={false} axisLine={false} />
                    <Tooltip contentStyle={{ fontSize: 12, borderRadius: 8, border: '1px solid #E7E5E4' }} formatter={(v: number) => formatCurrency(v, cur)} />
                    <Bar dataKey="revenue" fill="#0F766E" radius={[0, 4, 4, 0]} />
                  </BarChart>
                </ResponsiveContainer>
              </div>
            </div>

            <div className="dl-card p-5">
              <h2 className="text-sm font-semibold text-ink mb-3">Day-of-Week Seasonality (Avg Revenue)</h2>
              <div className="h-56">
                <ResponsiveContainer width="100%" height="100%">
                  <BarChart data={trends?.dayOfWeekSeasonality ?? []}>
                    <CartesianGrid stroke="#E7E5E4" strokeDasharray="3 3" vertical={false} />
                    <XAxis dataKey="day" fontSize={10} stroke="#78716C" tickLine={false} axisLine={false} tickFormatter={(d) => d.slice(0, 3)} />
                    <YAxis fontSize={11} stroke="#78716C" tickLine={false} axisLine={false} />
                    <Tooltip contentStyle={{ fontSize: 12, borderRadius: 8, border: '1px solid #E7E5E4' }} formatter={(v: number) => formatCurrency(v, cur)} />
                    <Bar dataKey="avgRevenue" fill="#0D9488" radius={[4, 4, 0, 0]} />
                  </BarChart>
                </ResponsiveContainer>
              </div>
            </div>
          </div>

          <div className="dl-card overflow-x-auto">
            <div className="px-5 py-3.5 border-b border-line">
              <h2 className="text-sm font-semibold text-ink">Product Performance & Inventory Risk</h2>
            </div>
            <table className="w-full text-left border-collapse text-xs">
              <thead>
                <tr className="bg-canvas border-b border-line text-ink-muted uppercase tracking-wider text-[11px]">
                  <th className="py-2.5 px-4 font-medium">Product</th>
                  <th className="py-2.5 px-4 font-medium">Category</th>
                  <th className="py-2.5 px-4 font-medium text-right">Revenue</th>
                  <th className="py-2.5 px-4 font-medium text-right">Units</th>
                  <th className="py-2.5 px-4 font-medium text-right">Margin</th>
                  <th className="py-2.5 px-4 font-medium text-right">Units/Day</th>
                  <th className="py-2.5 px-4 font-medium">Inventory Signal</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-line">
                {products.map((p) => (
                  <tr key={p.productId} className="hover:bg-stone-50/70">
                    <td className="py-2.5 px-4 font-medium text-ink">{p.productName} <span className="text-ink-muted font-normal">({p.productId})</span></td>
                    <td className="py-2.5 px-4 text-ink-secondary">{p.category}</td>
                    <td className="py-2.5 px-4 text-right tabular-nums text-ink">{formatCurrency(p.revenue, cur)}</td>
                    <td className="py-2.5 px-4 text-right tabular-nums text-ink-secondary">{formatNumber(p.quantity)}</td>
                    <td className="py-2.5 px-4 text-right tabular-nums text-ink-secondary">{formatPercent(p.marginPct)}</td>
                    <td className="py-2.5 px-4 text-right tabular-nums text-ink-secondary">{formatNumber(p.dailyVelocity, 1)}</td>
                    <td className="py-2.5 px-4">
                      <span className={`text-[11px] px-2 py-0.5 rounded-full border ${
                        p.inventoryRisk.startsWith('High') ? 'bg-amber-50 text-amber-800 border-amber-200'
                          : p.inventoryRisk.startsWith('Slow') ? 'bg-sky-50 text-sky-800 border-sky-200'
                          : 'bg-emerald-50 text-emerald-700 border-emerald-200'
                      }`}>
                        {p.inventoryRisk}
                      </span>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </div>
  );
}
