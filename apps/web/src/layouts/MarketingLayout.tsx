import React from 'react';
import { Link, NavLink, Outlet } from 'react-router-dom';
import { BarChart3 } from 'lucide-react';
import { Button } from '../components/ui';

export function BrandMark() {
  return (
    <span className="inline-flex items-center gap-2 font-semibold tracking-tight text-ink">
      <span className="h-7 w-7 rounded-md bg-brand text-white flex items-center justify-center">
        <BarChart3 className="h-4 w-4" />
      </span>
      <span className="text-[15px]">DataLens</span>
    </span>
  );
}

export function MarketingLayout() {
  const navCls = ({ isActive }: { isActive: boolean }) =>
    `text-sm transition-colors ${isActive ? 'text-ink font-medium' : 'text-ink-secondary hover:text-ink'}`;

  return (
    <div className="min-h-screen flex flex-col bg-canvas">
      <header className="sticky top-0 z-30 border-b border-line bg-canvas/90 backdrop-blur-sm">
        <div className="max-w-6xl mx-auto px-5 h-16 flex items-center justify-between gap-4">
          <Link to="/">
            <BrandMark />
          </Link>
          <nav className="hidden md:flex items-center gap-6">
            <NavLink to="/" end className={navCls}>Overview</NavLink>
            <NavLink to="/features" className={navCls}>Features</NavLink>
            <NavLink to="/pricing" className={navCls}>Pricing</NavLink>
          </nav>
          <div className="flex items-center gap-2">
            <Link to="/login">
              <Button variant="ghost" size="sm">Sign in</Button>
            </Link>
            <Link to="/register">
              <Button size="sm">Start free</Button>
            </Link>
          </div>
        </div>
      </header>
      <main className="flex-1">
        <Outlet />
      </main>
      <footer className="border-t border-line bg-surface">
        <div className="max-w-6xl mx-auto px-5 py-8 flex flex-col sm:flex-row items-center justify-between gap-4 text-xs text-ink-muted">
          <div className="flex items-center gap-3">
            <BrandMark />
            <span>Turn business data into decisions before problems happen.</span>
          </div>
          <div className="flex items-center gap-5">
            <Link to="/features" className="hover:text-ink">Features</Link>
            <Link to="/pricing" className="hover:text-ink">Pricing</Link>
            <Link to="/login" className="hover:text-ink">Sign in</Link>
          </div>
        </div>
      </footer>
    </div>
  );
}
