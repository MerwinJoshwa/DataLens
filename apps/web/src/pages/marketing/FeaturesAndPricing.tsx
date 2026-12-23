import React from 'react';
import { Link } from 'react-router-dom';
import { Check } from 'lucide-react';
import { Button } from '../../components/ui';

export function FeaturesPage() {
  const modules = [
    {
      name: 'Data Ingestion & Profiling',
      points: [
        'CSV, XLSX, and JSON uploads up to configurable file-size limits',
        'SHA-256 checksums and safe tenant-namespaced storage keys',
        'Automatic type inference, missingness scoring, duplicate detection, and IQR outlier counts',
        'Asynchronous background worker processing with live job status tracking',
      ],
    },
    {
      name: 'Self-Service Data Explorer',
      points: [
        'Server-side pagination, search, exact column filters, and sorting',
        'Summary statistics (mean, std, quartiles, median, min/max)',
        'Numeric distribution histograms and correlation matrices',
        'One-click export of filtered views to CSV',
      ],
    },
    {
      name: 'Predictive ML & Anomaly Detection',
      points: [
        'Strictly causal lag and rolling window features (.shift(1))',
        'Side-by-side Baseline vs Random Forest vs Gradient Boosting evaluation',
        'Empirical holdout residual bands plotted across future horizons',
        'Isolation Forest and robust MAD Z-score detection with status workflow',
      ],
    },
    {
      name: 'Enterprise Governance & BI',
      points: [
        'Owner, Admin, Analyst, and Viewer RBAC enforced in backend services',
        'Multi-organization membership switching and immutable audit logs',
        'Configurable data retention policies per organization',
        'Power BI DAX and Tableau Public calculated-field deliverables included',
      ],
    },
  ];

  return (
    <div className="max-w-6xl mx-auto px-5 py-16">
      <h1 className="text-3xl font-semibold tracking-tight text-ink">Platform Capabilities</h1>
      <p className="text-ink-secondary mt-2 max-w-2xl">
        Built as a modular B2B SaaS platform separating business orchestration (C# / ASP.NET Core), statistical computing (Python / FastAPI), and relational BI storage (PostgreSQL).
      </p>
      <div className="mt-10 grid md:grid-cols-2 gap-6">
        {modules.map((m) => (
          <div key={m.name} className="dl-card p-6">
            <h2 className="text-base font-semibold text-ink">{m.name}</h2>
            <ul className="mt-4 space-y-2.5">
              {m.points.map((pt) => (
                <li key={pt} className="flex items-start gap-2.5 text-sm text-ink-secondary">
                  <Check className="h-4 w-4 text-brand shrink-0 mt-0.5" />
                  <span>{pt}</span>
                </li>
              ))}
            </ul>
          </div>
        ))}
      </div>
      <div className="mt-12 text-center">
        <Link to="/register">
          <Button size="lg">Get started with DataLens</Button>
        </Link>
      </div>
    </div>
  );
}

export function PricingPage() {
  const tiers = [
    {
      name: 'Starter',
      price: '$0',
      period: '/mo',
      desc: 'For small teams evaluating self-service analytics.',
      features: ['1 workspace & 3 team seats', 'Up to 10 datasets (50 MB max)', 'Data quality profiling & explorer', 'CSV report exports'],
      cta: 'Start free',
    },
    {
      name: 'Growth',
      price: '$79',
      period: '/mo',
      desc: 'For growing retail and operations teams.',
      highlighted: true,
      features: ['Unlimited workspaces & 15 seats', 'Forecasting (RF + Gradient Boosting)', 'Isolation Forest anomaly detection', 'PDF executive reports & Power BI exports'],
      cta: 'Start 14-day trial',
    },
    {
      name: 'Enterprise',
      price: 'Custom',
      period: '',
      desc: 'For multi-branch organizations with governance needs.',
      features: ['Dedicated deployment & SLA', 'Custom data retention policies', 'Extended audit log retention', 'Priority architecture support'],
      cta: 'Create workspace',
    },
  ];

  return (
    <div className="max-w-6xl mx-auto px-5 py-16">
      <div className="text-center max-w-2xl mx-auto">
        <h1 className="text-3xl font-semibold tracking-tight text-ink">Transparent, predictable pricing</h1>
        <p className="text-ink-secondary mt-2">Start free, upgrade as your data workflows and forecasting volume grow.</p>
      </div>
      <div className="mt-12 grid md:grid-cols-3 gap-6">
        {tiers.map((tier) => (
          <div
            key={tier.name}
            className={`dl-card p-6 flex flex-col ${tier.highlighted ? 'ring-2 ring-brand border-brand' : ''}`}
          >
            <div className="flex items-center justify-between">
              <h2 className="text-base font-semibold text-ink">{tier.name}</h2>
              {tier.highlighted && (
                <span className="text-[11px] font-medium px-2 py-0.5 rounded-full bg-brand-soft text-brand border border-brand-border">
                  Popular
                </span>
              )}
            </div>
            <p className="mt-4 flex items-baseline gap-1">
              <span className="text-3xl font-semibold text-ink tabular-nums">{tier.price}</span>
              <span className="text-sm text-ink-muted">{tier.period}</span>
            </p>
            <p className="text-xs text-ink-secondary mt-2">{tier.desc}</p>
            <ul className="mt-6 space-y-2.5 flex-1">
              {tier.features.map((f) => (
                <li key={f} className="flex items-start gap-2 text-sm text-ink-secondary">
                  <Check className="h-4 w-4 text-brand shrink-0 mt-0.5" />
                  <span>{f}</span>
                </li>
              ))}
            </ul>
            <Link to="/register" className="mt-6">
              <Button variant={tier.highlighted ? 'primary' : 'secondary'} className="w-full">
                {tier.cta}
              </Button>
            </Link>
          </div>
        ))}
      </div>
    </div>
  );
}
