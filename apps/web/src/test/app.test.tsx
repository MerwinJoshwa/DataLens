import { describe, expect, it, vi } from 'vitest';
import { render, screen, fireEvent } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { AuthProvider } from '../app/AuthContext';
import { ToastProvider } from '../app/ToastContext';
import { LoginPage, RegisterPage } from '../pages/marketing/AuthPages';
import { MetricCard, StatusBadge } from '../components/ui';

function renderWithProviders(ui: React.ReactElement) {
  return render(
    <ToastProvider>
      <AuthProvider>
        <MemoryRouter>{ui}</MemoryRouter>
      </AuthProvider>
    </ToastProvider>,
  );
}

describe('DataLens UI Components & Forms', () => {
  it('renders MetricCard with value and positive trend badge', () => {
    render(<MetricCard label="Total Revenue" value="$124,500" sublabel="Last 30 days" trend={12.4} />);
    expect(screen.getByText('Total Revenue')).toBeInTheDocument();
    expect(screen.getByText('$124,500')).toBeInTheDocument();
    expect(screen.getByText('+12.4%')).toBeInTheDocument();
  });

  it('renders StatusBadge for Ready and Failed states', () => {
    const { rerender } = render(<StatusBadge status="Ready" />);
    expect(screen.getByText('Ready')).toBeInTheDocument();
    rerender(<StatusBadge status="Failed" />);
    expect(screen.getByText('Failed')).toBeInTheDocument();
  });

  it('validates empty login submission without calling network', () => {
    const fetchSpy = vi.spyOn(globalThis, 'fetch');
    renderWithProviders(<LoginPage />);
    fireEvent.click(screen.getByRole('button', { name: /sign in/i }));
    expect(screen.getByText(/please enter both your email address and password/i)).toBeInTheDocument();
    expect(fetchSpy).not.toHaveBeenCalled();
    fetchSpy.mockRestore();
  });

  it('enforces password policy on registration form', () => {
    renderWithProviders(<RegisterPage />);
    fireEvent.change(screen.getByLabelText(/full name/i), { target: { value: 'Jordan Lee' } });
    fireEvent.change(screen.getByLabelText(/organization name/i), { target: { value: 'Northwind' } });
    fireEvent.change(screen.getByLabelText(/work email/i), { target: { value: 'jordan@northwind.com' } });
    fireEvent.change(screen.getByLabelText(/password/i), { target: { value: 'weakpass' } });
    fireEvent.click(screen.getByRole('button', { name: /create workspace/i }));
    expect(screen.getByText(/at least 8 characters and include an uppercase letter and a number/i)).toBeInTheDocument();
  });
});
