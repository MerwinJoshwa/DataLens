import React, { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useAuth } from '../../app/AuthContext';
import { useToast } from '../../app/ToastContext';
import { ApiError } from '../../lib/api';
import { Button, ErrorBanner } from '../../components/ui';
import { BrandMark } from '../../layouts/MarketingLayout';

export function LoginPage() {
  const { login } = useAuth();
  const { notify } = useToast();
  const navigate = useNavigate();
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    if (!email.trim() || !password) {
      setError('Please enter both your email address and password.');
      return;
    }
    setLoading(true);
    try {
      await login(email.trim(), password);
      notify('success', 'Welcome back');
      navigate('/app');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Sign-in failed. Please verify your credentials.');
    } finally {
      setLoading(false);
    }
  };

  return (
    <div className="min-h-[calc(100vh-8rem)] flex items-center justify-center px-4 py-12">
      <div className="w-full max-w-sm dl-card p-6">
        <div className="mb-6">
          <BrandMark />
          <h1 className="text-xl font-semibold text-ink mt-4">Sign in to your workspace</h1>
          <p className="text-xs text-ink-secondary mt-1">Access your organization’s datasets, forecasts, and reports.</p>
        </div>

        {error && <div className="mb-4"><ErrorBanner message={error} /></div>}

        <form onSubmit={handleSubmit} className="space-y-4" noValidate>
          <div>
            <label htmlFor="login-email" className="dl-label">Work email</label>
            <input
              id="login-email"
              type="email"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              className="dl-input"
              placeholder="alex@company.com"
              autoComplete="email"
              required
            />
          </div>
          <div>
            <label htmlFor="login-password" className="dl-label">Password</label>
            <input
              id="login-password"
              type="password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              className="dl-input"
              placeholder="••••••••"
              autoComplete="current-password"
              required
            />
          </div>
          <Button type="submit" loading={loading} className="w-full">
            Sign in
          </Button>
        </form>

        <p className="text-xs text-ink-secondary text-center mt-5">
          New to DataLens?{' '}
          <Link to="/register" className="text-brand font-medium hover:underline">
            Create an organization
          </Link>
        </p>
      </div>
    </div>
  );
}

export function RegisterPage() {
  const { register } = useAuth();
  const { notify } = useToast();
  const navigate = useNavigate();
  const [fullName, setFullName] = useState('');
  const [email, setEmail] = useState('');
  const [organizationName, setOrganizationName] = useState('');
  const [industry, setIndustry] = useState('Retail');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    if (fullName.trim().length < 2) return setError('Please enter your full name.');
    if (!email.includes('@')) return setError('Please enter a valid work email.');
    if (organizationName.trim().length < 2) return setError('Please enter an organization name.');
    if (password.length < 8 || !/[A-Z]/.test(password) || !/[0-9]/.test(password)) {
      return setError('Password must be at least 8 characters and include an uppercase letter and a number.');
    }

    setLoading(true);
    try {
      await register({ fullName: fullName.trim(), email: email.trim(), password, organizationName: organizationName.trim(), industry });
      notify('success', 'Organization created', 'Your default workspace is ready.');
      navigate('/app');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Registration failed.');
    } finally {
      setLoading(false);
    }
  };

  return (
    <div className="min-h-[calc(100vh-8rem)] flex items-center justify-center px-4 py-12">
      <div className="w-full max-w-md dl-card p-6">
        <div className="mb-6">
          <BrandMark />
          <h1 className="text-xl font-semibold text-ink mt-4">Create your DataLens organization</h1>
          <p className="text-xs text-ink-secondary mt-1">You’ll start as Owner with a tenant-isolated workspace.</p>
        </div>

        {error && <div className="mb-4"><ErrorBanner message={error} /></div>}

        <form onSubmit={handleSubmit} className="space-y-3.5" noValidate>
          <div className="grid sm:grid-cols-2 gap-3.5">
            <div>
              <label htmlFor="reg-name" className="dl-label">Full name</label>
              <input id="reg-name" value={fullName} onChange={(e) => setFullName(e.target.value)} className="dl-input" placeholder="Jordan Lee" required />
            </div>
            <div>
              <label htmlFor="reg-industry" className="dl-label">Industry</label>
              <select id="reg-industry" value={industry} onChange={(e) => setIndustry(e.target.value)} className="dl-input">
                <option>Retail</option>
                <option>E-Commerce</option>
                <option>Distribution</option>
                <option>Hospitality</option>
                <option>Consumer Goods</option>
              </select>
            </div>
          </div>
          <div>
            <label htmlFor="reg-org" className="dl-label">Organization name</label>
            <input id="reg-org" value={organizationName} onChange={(e) => setOrganizationName(e.target.value)} className="dl-input" placeholder="Northwind Retail Group" required />
          </div>
          <div>
            <label htmlFor="reg-email" className="dl-label">Work email</label>
            <input id="reg-email" type="email" value={email} onChange={(e) => setEmail(e.target.value)} className="dl-input" placeholder="jordan@northwind.com" required />
          </div>
          <div>
            <label htmlFor="reg-password" className="dl-label">Password</label>
            <input id="reg-password" type="password" value={password} onChange={(e) => setPassword(e.target.value)} className="dl-input" placeholder="Min 8 chars, 1 uppercase, 1 number" required />
          </div>
          <Button type="submit" loading={loading} className="w-full mt-2">
            Create workspace
          </Button>
        </form>

        <p className="text-xs text-ink-secondary text-center mt-5">
          Already have an account?{' '}
          <Link to="/login" className="text-brand font-medium hover:underline">
            Sign in
          </Link>
        </p>
      </div>
    </div>
  );
}
