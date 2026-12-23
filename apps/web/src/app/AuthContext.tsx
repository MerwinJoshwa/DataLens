import React, { createContext, useCallback, useContext, useEffect, useState } from 'react';
import { apiRequest, tokenStore } from '../lib/api';
import type { AuthResponse, OrganizationSummary, UserSummary, WorkspaceDto } from '../types/api';

interface CurrentSession {
  user: UserSummary;
  activeOrganization: OrganizationSummary;
  organizations: OrganizationSummary[];
  workspaces: WorkspaceDto[];
}

interface AuthContextValue {
  user: UserSummary | null;
  activeOrganization: OrganizationSummary | null;
  organizations: OrganizationSummary[];
  workspaces: WorkspaceDto[];
  isLoading: boolean;
  isAuthenticated: boolean;
  canEdit: boolean;
  isAdmin: boolean;
  login: (email: string, password: string) => Promise<void>;
  register: (payload: { fullName: string; email: string; password: string; organizationName: string; industry?: string }) => Promise<void>;
  logout: () => Promise<void>;
  switchOrganization: (organizationId: string) => Promise<void>;
  refreshSession: () => Promise<void>;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: React.ReactNode }) {
  const [user, setUser] = useState<UserSummary | null>(null);
  const [organizations, setOrganizations] = useState<OrganizationSummary[]>([]);
  const [workspaces, setWorkspaces] = useState<WorkspaceDto[]>([]);
  const [isLoading, setIsLoading] = useState(true);

  const applyAuth = useCallback((res: AuthResponse) => {
    tokenStore.set(res.accessToken, res.refreshToken);
    setUser(res.user);
    setOrganizations(res.organizations);
    setWorkspaces(res.workspaces);
  }, []);

  const refreshSession = useCallback(async () => {
    if (!tokenStore.getAccess()) {
      setUser(null);
      setIsLoading(false);
      return;
    }
    try {
      const session = await apiRequest<CurrentSession>('/auth/me');
      setUser(session.user);
      setOrganizations(session.organizations);
      setWorkspaces(session.workspaces);
    } catch {
      tokenStore.clear();
      setUser(null);
      setOrganizations([]);
      setWorkspaces([]);
    } finally {
      setIsLoading(false);
    }
  }, []);

  useEffect(() => {
    void refreshSession();
  }, [refreshSession]);

  const login = useCallback(async (email: string, password: string) => {
    const res = await apiRequest<AuthResponse>('/auth/login', {
      method: 'POST',
      body: JSON.stringify({ email, password }),
    }, false);
    applyAuth(res);
  }, [applyAuth]);

  const register = useCallback(async (payload: { fullName: string; email: string; password: string; organizationName: string; industry?: string }) => {
    const res = await apiRequest<AuthResponse>('/auth/register', {
      method: 'POST',
      body: JSON.stringify(payload),
    }, false);
    applyAuth(res);
  }, [applyAuth]);

  const logout = useCallback(async () => {
    try {
      await apiRequest('/auth/logout', {
        method: 'POST',
        body: JSON.stringify({ refreshToken: tokenStore.getRefresh() }),
      }, false);
    } catch {
      // clear local session regardless
    } finally {
      tokenStore.clear();
      setUser(null);
      setOrganizations([]);
      setWorkspaces([]);
    }
  }, []);

  const switchOrganization = useCallback(async (organizationId: string) => {
    const res = await apiRequest<AuthResponse>('/auth/switch-organization', {
      method: 'POST',
      body: JSON.stringify({ organizationId }),
    });
    applyAuth(res);
  }, [applyAuth]);

  const activeOrganization = organizations.find((o) => o.id === user?.activeOrganizationId) ?? organizations[0] ?? null;
  const role = user?.role ?? 'Viewer';

  return (
    <AuthContext.Provider
      value={{
        user,
        activeOrganization,
        organizations,
        workspaces,
        isLoading,
        isAuthenticated: !!user,
        canEdit: role === 'Owner' || role === 'Admin' || role === 'Analyst',
        isAdmin: role === 'Owner' || role === 'Admin',
        login,
        register,
        logout,
        switchOrganization,
        refreshSession,
      }}
    >
      {children}
    </AuthContext.Provider>
  );
}

export function useAuth() {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used within AuthProvider');
  return ctx;
}
