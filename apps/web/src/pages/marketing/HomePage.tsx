import React from 'react';
import { Link } from 'react-router-dom';
import {
  ArrowRight,
  AlertTriangle,
  Database,
  FileBarChart2,
  ShieldCheck,
  TrendingUp,
} from 'lucide-react';
import {
  Area,
  AreaChart,
  CartesianGrid,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import { Button } from '../../components/ui';

// Explicitly labelled illustrative preview series for marketing page only
const PREVIEW_SERIES = [
  { label: 'W1', actual: 18400, forecast: 18100 },
  { label: 'W2', actual: 20100, forecast: 19600 },
  { label: 'W3', actual: 19300, forecast: 19800 },
  { label: 'W4', actual: 22600, forecast: 22100 },
  { label: 'W5', actual: 24900, forecast: 24400 },
  { label: 'W6', actual: 23800, forecast: 24200 },
  { label: 'W7', actual: null, forecast: 26300 },
  { label: 'W8', actual: null, forecast: 27800 },
];

export function HomePage() {
  return (
    <div>
      {/* Hero */}
      <section className="max-w-6xl mx-auto px-5 pt-16 pb-14 lg:pt-24 lg:pb-20">
        <div className="max-w-3xl">
          <span className="inline-flex items-center gap-1.5 rounded-full border border-brand-border bg-brand-soft px-3 py-1 text-xs font-medium text-brand mb-5">
            Self-Service BI & Predictive Analytics SaaS
          </span>
          <h1 className="text-4xl lg:text-5xl font-semibold tracking-tight text-ink leading-[1.12]">
            Turn business data into decisions before problems happen.
          </h1>
          <p className="mt-5 text-base lg:text-lg text-ink-secondary max-w-2xl leading-relaxed">
            Import CSV, XLSX, or JSON operational data, audit quality automatically, explore patterns, forecast demand with time-validated machine learning, and catch revenue anomalies in one calm, tenant-isolated workspace.
          </p>
          <div className="mt-8 flex flex-wrap items-center gap-3">
            <Link to="/register">
              <Button size="lg">
                Create organization workspace <ArrowRight className="h-4 w-4" />
              </Button>
            </Link>
            <Link to="/features">
              <Button variant="secondary" size="lg">Explore capabilities</Button>
            </Link>
          </div>
        </div>

        {/* Illustrative product demonstration card */}
        <div className="mt-14 dl-card p-5 lg:p-6">
          <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-2 mb-4 pb-3 border-b border-line">
            <div>
              <p className="text-xs font-medium uppercase tracking-wider text-ink-muted">
                Illustrative Product Preview
              </p>
              <h2 className="text-sm font-semibold text-ink mt-0.5">Weekly Revenue — Holdout Validation & Forecast Horizon</h2>
            </div>
            <span className="text-[11px] font-medium px-2.5 py-1 rounded-full bg-brand-soft text-brand border border-brand-border">
              Sample visualization — live data calculated per tenant
            </span>
          </div>
          <div className="h-64 w-full">
            <ResponsiveContainer width="100%" height="100%">
              <AreaChart data={PREVIEW_SERIES} margin={{ top: 10, right: 16, left: 0, bottom: 0 }}>
                <defs>
                  <linearGradient id="dlActual" x1="0" y1="0" x2="0" y2="1">
                    <stop offset="5%" stopColor="#0F766E" stopOpacity={0.18} />
                    <stop offset="95%" stopColor="#0F766E" stopOpacity={0.01} />
                  </linearGradient>
                </defs>
                <CartesianGrid stroke="#E7E5E4" strokeDasharray="3 3" vertical={false} />
                <XAxis dataKey="label" stroke="#78716C" fontSize={12} tickLine={false} axisLine={false} />
                <YAxis stroke="#78716C" fontSize={12} tickLine={false} axisLine={false} tickFormatter={(v) => `$${v / 1000}k`} />
                <Tooltip
                  contentStyle={{ background: '#FFFFFF', border: '1px solid #E7E5E4', borderRadius: 8, fontSize: 12 }}
                  formatter={(value: number) => [`$${value.toLocaleString()}`, '']}
                />
                <Area type="monotone" dataKey="actual" name="Actual Revenue" stroke="#1C1917" strokeWidth={2} fill="url(#dlActual)" connectNulls={false} />
                <Area type="monotone" dataKey="forecast" name="Model Forecast" stroke="#0F766E" strokeWidth={2} strokeDasharray="5 4" fill="none" />
              </AreaChart>
            </ResponsiveContainer>
          </div>
        </div>
      </section>

      {/* Capabilities grid */}
      <section className="border-t border-line bg-surface py-16">
        <div className="max-w-6xl mx-auto px-5">
          <h2 className="text-2xl font-semibold tracking-tight text-ink">Engineered for real operational teams</h2>
          <p className="text-sm text-ink-secondary mt-1.5 max-w-xl">
            Every metric, forecast error, and anomaly recommendation is derived from your uploaded datasets — zero fabricated numbers.
          </p>
          <div className="mt-8 grid sm:grid-cols-2 lg:grid-cols-3 gap-5">
            {[
              { icon: Database, title: 'Automated Ingestion & Quality', body: 'Upload CSV, XLSX, or JSON files with schema detection, duplicate detection, missing-value scoring, and background job tracking.' },
              { icon: TrendingUp, title: 'Leakage-Free Forecasting', body: 'Chronological train/test splits compare Seasonal-Naive Baseline, Random Forest, and Gradient Boosting with MAE, RMSE, SMAPE, and zero-safe MAPE.' },
              { icon: AlertTriangle, title: 'Actionable Anomaly Alerts', body: 'Isolation Forest and robust MAD Z-score detection surface spikes and stockout-like dips with traceable business recommendations.' },
              { icon: FileBarChart2, title: 'BI & Executive Reporting', body: 'Export styled PDF and CSV reports plus star-schema datasets structured directly for Power BI and Tableau Public.' },
              { icon: ShieldCheck, title: 'Multi-Tenant Security', body: 'C# ASP.NET Core enforces organization-scoped EF Core filters, JWT rotation, RBAC roles (Owner, Admin, Analyst, Viewer), and audit logs.' },
              { icon: ArrowRight, title: 'Clean Service Boundary', body: 'Business workflows, identity, and orchestration live in C#. Heavy statistical profiling and ML execute in a dedicated Python FastAPI service.' },
            ].map(({ icon: Icon, title, body }) => (
              <div key={title} className="rounded-lg border border-line bg-canvas p-5">
                <Icon className="h-5 w-5 text-brand mb-3" />
                <h3 className="text-sm font-semibold text-ink">{title}</h3>
                <p className="text-xs text-ink-secondary mt-1.5 leading-relaxed">{body}</p>
              </div>
            ))}
          </div>
        </div>
      </section>
    </div>
  );
}
