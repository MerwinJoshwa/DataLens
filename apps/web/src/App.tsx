import React from 'react';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { AuthProvider, useAuth } from './app/AuthContext';
import { ToastProvider } from './app/ToastContext';
import { MarketingLayout } from './layouts/MarketingLayout';
import { AppShellLayout } from './layouts/AppShellLayout';
import { HomePage } from './pages/marketing/HomePage';
import { FeaturesPage, PricingPage } from './pages/marketing/FeaturesAndPricing';
import { LoginPage, RegisterPage } from './pages/marketing/AuthPages';
import { OverviewPage } from './pages/workspace/OverviewPage';
import { DataSourcesPage, DatasetsPage } from './pages/workspace/DatasetsAndSourcesPages';
import { DataExplorerPage } from './pages/workspace/DataExplorerPage';
import { AnalyticsPage } from './pages/workspace/AnalyticsPage';
import { ForecastingPage } from './pages/workspace/ForecastingPage';
import { AnomaliesPage } from './pages/workspace/AnomaliesPage';
import { ReportsPage } from './pages/workspace/ReportsPage';
import { SettingsPage, TeamPage } from './pages/workspace/TeamAndSettingsPages';

function ProtectedRoute({ children }: { children: React.ReactNode }) {
  const { isAuthenticated, isLoading } = useAuth();
  if (isLoading) {
    return (
      <div className="min-h-screen flex items-center justify-center bg-canvas text-sm text-ink-secondary">
        Loading workspace...
      </div>
    );
  }
  return isAuthenticated ? <>{children}</> : <Navigate to="/login" replace />;
}

export function App() {
  return (
    <ToastProvider>
      <AuthProvider>
        <BrowserRouter>
          <Routes>
            <Route element={<MarketingLayout />}>
              <Route path="/" element={<HomePage />} />
              <Route path="/features" element={<FeaturesPage />} />
              <Route path="/pricing" element={<PricingPage />} />
              <Route path="/login" element={<LoginPage />} />
              <Route path="/register" element={<RegisterPage />} />
            </Route>

            <Route
              path="/app"
              element={
                <ProtectedRoute>
                  <AppShellLayout />
                </ProtectedRoute>
              }
            >
              <Route index element={<OverviewPage />} />
              <Route path="data-sources" element={<DataSourcesPage />} />
              <Route path="datasets" element={<DatasetsPage />} />
              <Route path="explorer" element={<DataExplorerPage />} />
              <Route path="analytics" element={<AnalyticsPage />} />
              <Route path="forecasting" element={<ForecastingPage />} />
              <Route path="anomalies" element={<AnomaliesPage />} />
              <Route path="reports" element={<ReportsPage />} />
              <Route path="team" element={<TeamPage />} />
              <Route path="settings" element={<SettingsPage />} />
            </Route>

            <Route path="*" element={<Navigate to="/" replace />} />
          </Routes>
        </BrowserRouter>
      </AuthProvider>
    </ToastProvider>
  );
}

export default App;
