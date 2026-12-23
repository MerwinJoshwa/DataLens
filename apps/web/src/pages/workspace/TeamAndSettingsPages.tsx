import React, { useEffect, useState } from 'react';
import { Trash2, UserPlus } from 'lucide-react';
import { useAuth } from '../../app/AuthContext';
import { useToast } from '../../app/ToastContext';
import { apiRequest } from '../../lib/api';
import { formatDate } from '../../lib/format';
import type { AuditLogDto, OrganizationMember, OrganizationSummary, PagedResult, WorkspaceDto } from '../../types/api';
import { Button, ErrorBanner, PageHeader, SkeletonRows, StatusBadge } from '../../components/ui';

export function TeamPage() {
  const { isAdmin, activeOrganization } = useAuth();
  const { notify } = useToast();
  const [members, setMembers] = useState<OrganizationMember[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [email, setEmail] = useState('');
  const [fullName, setFullName] = useState('');
  const [role, setRole] = useState('Analyst');
  const [inviting, setInviting] = useState(false);

  const load = async () => {
    setLoading(true);
    setError(null);
    try {
      setMembers(await apiRequest<OrganizationMember[]>('/organization/members'));
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load team members.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void load();
  }, [activeOrganization?.id]);

  const handleInvite = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!email.includes('@')) return;
    setInviting(true);
    try {
      await apiRequest('/organization/invitations', {
        method: 'POST',
        body: JSON.stringify({ email: email.trim(), fullName: fullName.trim() || undefined, role }),
      });
      setEmail('');
      setFullName('');
      notify('success', 'Invitation created');
      await load();
    } catch (err) {
      notify('error', 'Could not invite member', err instanceof Error ? err.message : undefined);
    } finally {
      setInviting(false);
    }
  };

  const handleRoleChange = async (memberId: string, newRole: string) => {
    try {
      await apiRequest(`/organization/members/${memberId}/role`, {
        method: 'PUT',
        body: JSON.stringify({ role: newRole }),
      });
      notify('success', 'Role updated');
      await load();
    } catch (err) {
      notify('error', 'Could not update role', err instanceof Error ? err.message : undefined);
    }
  };

  const handleRemove = async (memberId: string) => {
    try {
      await apiRequest(`/organization/members/${memberId}`, { method: 'DELETE' });
      notify('success', 'Member removed');
      await load();
    } catch (err) {
      notify('error', 'Could not remove member', err instanceof Error ? err.message : undefined);
    }
  };

  return (
    <div>
      <PageHeader title="Team & Access" description="Manage organization members and backend-enforced RBAC roles (Owner, Admin, Analyst, Viewer)." />
      {error && <div className="mb-4"><ErrorBanner message={error} onRetry={load} /></div>}

      {isAdmin && (
        <form onSubmit={handleInvite} className="dl-card p-4 mb-6 grid sm:grid-cols-4 gap-3 items-end">
          <div>
            <label className="dl-label">Email address</label>
            <input type="email" className="dl-input py-1.5 text-xs" value={email} onChange={(e) => setEmail(e.target.value)} placeholder="analyst@company.com" required />
          </div>
          <div>
            <label className="dl-label">Full name (optional)</label>
            <input className="dl-input py-1.5 text-xs" value={fullName} onChange={(e) => setFullName(e.target.value)} placeholder="Sam Rivera" />
          </div>
          <div>
            <label className="dl-label">Role</label>
            <select className="dl-input py-1.5 text-xs" value={role} onChange={(e) => setRole(e.target.value)}>
              <option value="Admin">Admin</option>
              <option value="Analyst">Analyst</option>
              <option value="Viewer">Viewer</option>
            </select>
          </div>
          <Button type="submit" size="sm" loading={inviting} className="h-[34px]">
            <UserPlus className="h-3.5 w-3.5" /> Invite member
          </Button>
        </form>
      )}

      {loading ? <SkeletonRows rows={4} /> : (
        <div className="dl-card overflow-x-auto">
          <table className="w-full text-left border-collapse text-xs">
            <thead>
              <tr className="bg-canvas border-b border-line text-ink-muted uppercase tracking-wider text-[11px]">
                <th className="py-2.5 px-4 font-medium">Member</th>
                <th className="py-2.5 px-4 font-medium">Role</th>
                <th className="py-2.5 px-4 font-medium">Status</th>
                <th className="py-2.5 px-4 font-medium">Added</th>
                {isAdmin && <th className="py-2.5 px-4 font-medium text-right">Actions</th>}
              </tr>
            </thead>
            <tbody className="divide-y divide-line">
              {members.map((m) => (
                <tr key={m.id}>
                  <td className="py-3 px-4">
                    <p className="font-medium text-ink">{m.fullName}</p>
                    <p className="text-ink-muted">{m.email}</p>
                  </td>
                  <td className="py-3 px-4">
                    {isAdmin && m.role !== 'Owner' ? (
                      <select
                        value={m.role}
                        onChange={(e) => handleRoleChange(m.id, e.target.value)}
                        className="dl-input py-1 text-xs w-28"
                      >
                        <option value="Admin">Admin</option>
                        <option value="Analyst">Analyst</option>
                        <option value="Viewer">Viewer</option>
                      </select>
                    ) : (
                      <span className="font-medium text-ink">{m.role}</span>
                    )}
                  </td>
                  <td className="py-3 px-4"><StatusBadge status={m.status} /></td>
                  <td className="py-3 px-4 text-ink-muted">{formatDate(m.createdAt)}</td>
                  {isAdmin && (
                    <td className="py-3 px-4 text-right">
                      {m.role !== 'Owner' && (
                        <Button variant="ghost" size="sm" onClick={() => handleRemove(m.id)} aria-label="Remove member">
                          <Trash2 className="h-3.5 w-3.5 text-rose-600" />
                        </Button>
                      )}
                    </td>
                  )}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}

export function SettingsPage() {
  const { isAdmin, refreshSession, activeOrganization } = useAuth();
  const { notify } = useToast();
  const [org, setOrg] = useState<OrganizationSummary | null>(null);
  const [workspaces, setWorkspaces] = useState<WorkspaceDto[]>([]);
  const [auditLogs, setAuditLogs] = useState<AuditLogDto[]>([]);
  const [wsName, setWsName] = useState('');
  const [wsDesc, setWsDesc] = useState('');
  const [saving, setSaving] = useState(false);

  const load = async () => {
    const [o, ws] = await Promise.all([
      apiRequest<OrganizationSummary>('/organization'),
      apiRequest<WorkspaceDto[]>('/organization/workspaces'),
    ]);
    setOrg(o);
    setWorkspaces(ws);
    if (isAdmin) {
      try {
        const logs = await apiRequest<PagedResult<AuditLogDto>>('/organization/audit-logs?page=1&pageSize=25');
        setAuditLogs(logs.items);
      } catch {
        // non-admin or unavailable
      }
    }
  };

  useEffect(() => {
    void load();
  }, [activeOrganization?.id]);

  const saveOrg = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!org) return;
    setSaving(true);
    try {
      await apiRequest('/organization', {
        method: 'PUT',
        body: JSON.stringify({
          name: org.name,
          industry: org.industry,
          currency: org.currency,
          dataRetentionDays: Number(org.dataRetentionDays),
        }),
      });
      await refreshSession();
      notify('success', 'Organization settings saved');
    } catch (err) {
      notify('error', 'Could not save settings', err instanceof Error ? err.message : undefined);
    } finally {
      setSaving(false);
    }
  };

  const createWorkspace = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!wsName.trim()) return;
    try {
      await apiRequest('/organization/workspaces', {
        method: 'POST',
        body: JSON.stringify({ name: wsName.trim(), description: wsDesc.trim() || undefined }),
      });
      setWsName('');
      setWsDesc('');
      await refreshSession();
      await load();
      notify('success', 'Workspace created');
    } catch (err) {
      notify('error', 'Could not create workspace', err instanceof Error ? err.message : undefined);
    }
  };

  return (
    <div className="space-y-6">
      <PageHeader title="Organization Settings" description="Configure organization profile, data retention policies, workspaces, and security audit logs." />

      {org && (
        <form onSubmit={saveOrg} className="dl-card p-5 space-y-4">
          <h2 className="text-sm font-semibold text-ink">Organization Profile & Retention</h2>
          <div className="grid sm:grid-cols-2 lg:grid-cols-4 gap-4">
            <div>
              <label className="dl-label">Organization name</label>
              <input className="dl-input" value={org.name} disabled={!isAdmin} onChange={(e) => setOrg({ ...org, name: e.target.value })} />
            </div>
            <div>
              <label className="dl-label">Industry</label>
              <input className="dl-input" value={org.industry} disabled={!isAdmin} onChange={(e) => setOrg({ ...org, industry: e.target.value })} />
            </div>
            <div>
              <label className="dl-label">Currency (ISO)</label>
              <input className="dl-input" maxLength={3} value={org.currency} disabled={!isAdmin} onChange={(e) => setOrg({ ...org, currency: e.target.value.toUpperCase() })} />
            </div>
            <div>
              <label className="dl-label">Data retention (days)</label>
              <input type="number" min={30} max={3650} className="dl-input tabular-nums" value={org.dataRetentionDays} disabled={org.role !== 'Owner'} onChange={(e) => setOrg({ ...org, dataRetentionDays: Number(e.target.value) })} />
            </div>
          </div>
          {isAdmin && (
            <div className="flex justify-end">
              <Button type="submit" loading={saving} size="sm">Save changes</Button>
            </div>
          )}
        </form>
      )}

      <div className="dl-card p-5 space-y-4">
        <h2 className="text-sm font-semibold text-ink">Workspaces</h2>
        <div className="grid sm:grid-cols-2 lg:grid-cols-3 gap-3">
          {workspaces.map((w) => (
            <div key={w.id} className="rounded-md border border-line bg-canvas p-3">
              <div className="flex items-center justify-between">
                <p className="text-sm font-medium text-ink">{w.name}</p>
                {w.isDefault && <span className="text-[10px] px-1.5 py-0.5 rounded bg-brand-soft text-brand">Default</span>}
              </div>
              <p className="text-xs text-ink-muted mt-1">{w.description || 'No description'}</p>
            </div>
          ))}
        </div>
        {isAdmin && (
          <form onSubmit={createWorkspace} className="flex flex-wrap gap-2 pt-2 border-t border-line">
            <input className="dl-input py-1.5 text-xs w-52" placeholder="New workspace name" value={wsName} onChange={(e) => setWsName(e.target.value)} required />
            <input className="dl-input py-1.5 text-xs flex-1 min-w-[200px]" placeholder="Description (optional)" value={wsDesc} onChange={(e) => setWsDesc(e.target.value)} />
            <Button type="submit" size="sm" variant="secondary">Add workspace</Button>
          </form>
        )}
      </div>

      {isAdmin && (
        <div className="dl-card overflow-x-auto">
          <div className="px-5 py-3.5 border-b border-line">
            <h2 className="text-sm font-semibold text-ink">Audit Logs</h2>
          </div>
          <table className="w-full text-left border-collapse text-xs">
            <thead>
              <tr className="bg-canvas border-b border-line text-ink-muted uppercase tracking-wider text-[11px]">
                <th className="py-2 px-4 font-medium">Timestamp</th>
                <th className="py-2 px-4 font-medium">Actor</th>
                <th className="py-2 px-4 font-medium">Action</th>
                <th className="py-2 px-4 font-medium">Entity</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-line">
              {auditLogs.map((log) => (
                <tr key={log.id}>
                  <td className="py-2 px-4 text-ink-muted tabular-nums whitespace-nowrap">{new Date(log.createdAt).toLocaleString()}</td>
                  <td className="py-2 px-4 text-ink">{log.userEmail || 'System'}</td>
                  <td className="py-2 px-4 font-mono text-brand">{log.action}</td>
                  <td className="py-2 px-4 text-ink-secondary">{log.entityType} <span className="text-ink-muted">({log.entityId.slice(0, 8)})</span></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}
