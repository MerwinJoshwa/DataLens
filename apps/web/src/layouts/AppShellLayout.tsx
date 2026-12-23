import React, { useState } from 'react';
import { NavLink, Outlet, useNavigate } from 'react-router-dom';
import {
  Activity,
  AlertTriangle,
  BarChart2,
  Building2,
  ChevronLeft,
  ChevronRight,
  Database,
  FileText,
  LayoutDashboard,
  LogOut,
  Menu,
  SearchCode,
  Settings,
  TrendingUp,
  UploadCloud,
  Users,
  X,
} from 'lucide-react';
import { useAuth } from '../app/AuthContext';
import { useToast } from '../app/ToastContext';
import { BrandMark } from './MarketingLayout';

const NAV_ITEMS = [
  { to: '/app', label: 'Overview', icon: LayoutDashboard, end: true },
  { to: '/app/data-sources', label: 'Data Sources', icon: UploadCloud },
  { to: '/app/datasets', label: 'Datasets', icon: Database },
  { to: '/app/explorer', label: 'Data Explorer', icon: SearchCode },
  { to: '/app/analytics', label: 'Analytics', icon: BarChart2 },
  { to: '/app/forecasting', label: 'Forecasting', icon: TrendingUp },
  { to: '/app/anomalies', label: 'Anomalies', icon: AlertTriangle },
  { to: '/app/reports', label: 'Reports', icon: FileText },
  { to: '/app/team', label: 'Team', icon: Users },
  { to: '/app/settings', label: 'Settings', icon: Settings },
];

export function AppShellLayout() {
  const { user, organizations, switchOrganization, logout } = useAuth();
  const { notify } = useToast();
  const navigate = useNavigate();
  const [collapsed, setCollapsed] = useState(false);
  const [mobileOpen, setMobileOpen] = useState(false);

  const handleOrgSwitch = async (e: React.ChangeEvent<HTMLSelectElement>) => {
    try {
      await switchOrganization(e.target.value);
      notify('info', 'Organization switched');
    } catch (err) {
      notify('error', 'Could not switch organization', err instanceof Error ? err.message : undefined);
    }
  };

  const handleLogout = async () => {
    await logout();
    navigate('/login');
  };

  const sidebarContent = (
    <div className="flex flex-col h-full bg-surface border-r border-line">
      <div className={`h-14 px-3.5 border-b border-line flex items-center ${collapsed ? 'justify-center' : 'justify-between'}`}>
        {!collapsed && <BrandMark />}
        <button
          onClick={() => setCollapsed((v) => !v)}
          className="hidden lg:inline-flex h-7 w-7 items-center justify-center rounded-md text-ink-muted hover:bg-stone-100 hover:text-ink"
          aria-label="Toggle sidebar"
        >
          {collapsed ? <ChevronRight className="h-4 w-4" /> : <ChevronLeft className="h-4 w-4" />}
        </button>
        <button onClick={() => setMobileOpen(false)} className="lg:hidden text-ink-muted hover:text-ink" aria-label="Close menu">
          <X className="h-4 w-4" />
        </button>
      </div>

      {!collapsed && (
        <div className="px-3 py-3 border-b border-line">
          <label className="text-[10px] font-medium uppercase tracking-wider text-ink-muted flex items-center gap-1 mb-1">
            <Building2 className="h-3 w-3" /> Organization
          </label>
          <select
            value={user?.activeOrganizationId || ''}
            onChange={handleOrgSwitch}
            className="w-full rounded-md border border-line bg-canvas px-2.5 py-1.5 text-xs font-medium text-ink focus:border-brand focus:outline-none"
          >
            {organizations.map((org) => (
              <option key={org.id} value={org.id}>
                {org.name} ({org.role})
              </option>
            ))}
          </select>
        </div>
      )}

      <nav className="flex-1 overflow-y-auto px-2 py-3 space-y-0.5">
        {NAV_ITEMS.map(({ to, label, icon: Icon, end }) => (
          <NavLink
            key={to}
            to={to}
            end={end}
            onClick={() => setMobileOpen(false)}
            className={({ isActive }) =>
              `flex items-center gap-2.5 rounded-md px-2.5 py-2 text-sm transition-colors ${
                isActive
                  ? 'bg-brand-soft text-brand font-medium'
                  : 'text-ink-secondary hover:bg-stone-100 hover:text-ink'
              } ${collapsed ? 'justify-center' : ''}`
            }
            title={collapsed ? label : undefined}
          >
            <Icon className="h-4 w-4 shrink-0" />
            {!collapsed && <span className="truncate">{label}</span>}
          </NavLink>
        ))}
      </nav>

      <div className="p-3 border-t border-line">
        {!collapsed ? (
          <div className="flex items-center justify-between gap-2">
            <div className="min-w-0">
              <p className="text-xs font-medium text-ink truncate">{user?.fullName}</p>
              <p className="text-[11px] text-ink-muted truncate">{user?.email}</p>
            </div>
            <button
              onClick={handleLogout}
              className="p-1.5 rounded-md text-ink-muted hover:bg-stone-100 hover:text-rose-700"
              title="Sign out"
              aria-label="Sign out"
            >
              <LogOut className="h-4 w-4" />
            </button>
          </div>
        ) : (
          <button
            onClick={handleLogout}
            className="w-full flex justify-center p-1.5 rounded-md text-ink-muted hover:bg-stone-100 hover:text-rose-700"
            title="Sign out"
            aria-label="Sign out"
          >
            <LogOut className="h-4 w-4" />
          </button>
        )}
      </div>
    </div>
  );

  return (
    <div className="min-h-screen flex bg-canvas">
      {/* Desktop sidebar */}
      <aside className={`hidden lg:block shrink-0 transition-all duration-150 ${collapsed ? 'w-16' : 'w-60'}`}>
        <div className="sticky top-0 h-screen">{sidebarContent}</div>
      </aside>

      {/* Mobile drawer */}
      {mobileOpen && (
        <div className="fixed inset-0 z-40 lg:hidden flex">
          <div className="fixed inset-0 bg-ink/30" onClick={() => setMobileOpen(false)} />
          <aside className="relative w-64 max-w-[85vw] h-full">{sidebarContent}</aside>
        </div>
      )}

      <div className="flex-1 min-w-0 flex flex-col">
        <header className="h-14 border-b border-line bg-surface/80 backdrop-blur-sm px-4 lg:px-6 flex items-center justify-between gap-3 sticky top-0 z-20">
          <div className="flex items-center gap-3 min-w-0">
            <button onClick={() => setMobileOpen(true)} className="lg:hidden text-ink-secondary hover:text-ink" aria-label="Open menu">
              <Menu className="h-5 w-5" />
            </button>
            <span className="text-xs text-ink-muted flex items-center gap-1.5 truncate">
              <Activity className="h-3.5 w-3.5 text-brand" />
              <span className="font-medium text-ink">{user?.activeOrganizationName}</span>
              <span>•</span>
              <span>{user?.role}</span>
            </span>
          </div>
          <div className="text-xs text-ink-muted hidden sm:block">Multi-tenant Analytics Workspace</div>
        </header>

        <main className="flex-1 p-4 sm:p-6 max-w-[1400px] w-full mx-auto">
          <Outlet />
        </main>
      </div>
    </div>
  );
}
