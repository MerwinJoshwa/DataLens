export interface ApiEnvelope<T> {
  data: T;
  meta?: unknown;
  error?: string | null;
}

export interface PagedResult<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
}

export interface UserSummary {
  id: string;
  email: string;
  fullName: string;
  role: 'Owner' | 'Admin' | 'Analyst' | 'Viewer';
  activeOrganizationId: string;
  activeOrganizationName: string;
}

export interface OrganizationSummary {
  id: string;
  name: string;
  slug: string;
  industry: string;
  planTier: string;
  currency: string;
  dataRetentionDays: number;
  role: string;
}

export interface WorkspaceDto {
  id: string;
  name: string;
  description?: string | null;
  isDefault: boolean;
  createdAt: string;
}

export interface AuthResponse {
  accessToken: string;
  accessTokenExpiresAt: string;
  refreshToken: string;
  user: UserSummary;
  organizations: OrganizationSummary[];
  workspaces: WorkspaceDto[];
}

export interface OrganizationMember {
  id: string;
  userId: string;
  fullName: string;
  email: string;
  role: string;
  status: string;
  joinedAt?: string | null;
  createdAt: string;
}

export interface AuditLogDto {
  id: string;
  userId?: string | null;
  userEmail?: string | null;
  action: string;
  entityType: string;
  entityId: string;
  metadataJson: string;
  ipAddress?: string | null;
  createdAt: string;
}

export interface DatasetDto {
  id: string;
  workspaceId: string;
  workspaceName: string;
  name: string;
  description?: string | null;
  originalFileName: string;
  fileFormat: string;
  fileSizeBytes: number;
  rowCount: number;
  columnCount: number;
  isRetailCompatible: boolean;
  status: 'Pending' | 'Processing' | 'Ready' | 'Failed';
  errorMessage?: string | null;
  isDemo: boolean;
  qualityScore?: number | null;
  createdAt: string;
  updatedAt: string;
}

export interface DatasetQualityDto {
  datasetId: string;
  rawRowCount: number;
  totalRows: number;
  duplicateRows: number;
  missingCellCount: number;
  missingRatio: number;
  qualityScore: number;
  schemaJson: string;
  retailMappingJson: string;
  columnProfilesJson: string;
  issuesJson: string;
  evaluatedAt: string;
}

export interface DataJobDto {
  id: string;
  datasetId?: string | null;
  jobType: string;
  status: 'Queued' | 'Running' | 'Completed' | 'Failed';
  resultSummaryJson?: string | null;
  errorMessage?: string | null;
  attemptCount: number;
  startedAt?: string | null;
  completedAt?: string | null;
  createdAt: string;
}

export interface ColumnProfile {
  name: string;
  inferred_type: string;
  missing_count: number;
  missing_ratio: number;
  unique_count: number;
  sample_values: unknown[];
  mean?: number | null;
  std?: number | null;
  min?: number | null;
  q25?: number | null;
  median?: number | null;
  q75?: number | null;
  max?: number | null;
  outlier_count: number;
}

export interface QualityIssue {
  severity: 'info' | 'warning' | 'error';
  code: string;
  column?: string | null;
  message: string;
}

export interface ExploreResponse {
  columns: string[];
  rows: Record<string, unknown>[];
  total_rows: number;
  filtered_rows: number;
  page: number;
  page_size: number;
  stats?: {
    numeric_columns: string[];
    histograms: Record<string, { bin_start: number; bin_end: number; count: number }[]>;
    correlations: Record<string, Record<string, number | null>>;
    missing_summary: Record<string, number>;
    column_profiles: ColumnProfile[];
  } | null;
}

export interface AnalyticsOverview {
  datasetId?: string | null;
  datasetName?: string | null;
  isDemo: boolean;
  totalRevenue: number;
  totalUnits: number;
  totalCost: number;
  grossMarginPct: number;
  avgOrderValue: number;
  activeStores: number;
  activeProducts: number;
  openAnomalies: number;
  criticalAnomalies: number;
  revenueGrowthPct?: number | null;
  latestForecastMae?: number | null;
  latestForecastModel?: string | null;
  forecastedNext30dRevenue?: number | null;
  dateRangeStart?: string | null;
  dateRangeEnd?: string | null;
}

export interface TimeSeriesPoint {
  date: string;
  revenue: number;
  quantity: number;
  cost: number;
  avgPrice: number;
}

export interface ProductPerformance {
  productId: string;
  productName: string;
  category: string;
  revenue: number;
  quantity: number;
  cost: number;
  marginPct: number;
  dailyVelocity: number;
  inventoryRisk: string;
}

export interface StorePerformance {
  storeId: string;
  storeName: string;
  region: string;
  revenue: number;
  quantity: number;
  revenueSharePct: number;
}

export interface AnalyticsTrends {
  periodOverPeriodGrowthPct: number;
  dayOfWeekSeasonality: { day: string; avgRevenue: number; totalRevenue: number }[];
  categoryBreakdown: { category: string; revenue: number; quantity: number; sharePct: number }[];
  storeComparison: StorePerformance[];
}

export interface ForecastRunSummary {
  id: string;
  datasetId: string;
  datasetName: string;
  targetMetric: string;
  granularity: string;
  horizonDays: number;
  modelType: string;
  mae: number;
  rmse: number;
  mape?: number | null;
  smape: number;
  baselineMae: number;
  status: 'Queued' | 'Running' | 'Completed' | 'Failed';
  errorMessage?: string | null;
  trainStart?: string | null;
  trainEnd?: string | null;
  testStart?: string | null;
  testEnd?: string | null;
  createdAt: string;
}

export interface PredictionPoint {
  targetDate: string;
  segmentKey: string;
  actualValue?: number | null;
  predictedValue: number;
  lowerBound: number;
  upperBound: number;
  isHoldout: boolean;
}

export interface ForecastRunDetail {
  summary: ForecastRunSummary;
  trainPoints: number;
  testPoints: number;
  scopeFilterJson: string;
  metricsComparisonJson: string;
  featureImportanceJson: string;
  methodologyNotesJson: string;
  predictions: PredictionPoint[];
}

export interface AnomalyEventDto {
  id: string;
  datasetId: string;
  datasetName: string;
  detectedDate: string;
  metric: string;
  segmentKey: string;
  observedValue: number;
  expectedValue: number;
  deviationPct: number;
  severity: 'Low' | 'Medium' | 'High' | 'Critical';
  detector: string;
  score: number;
  explanation: string;
  recommendation: string;
  status: 'Open' | 'Acknowledged' | 'Resolved';
  createdAt: string;
}

export interface ReportDto {
  id: string;
  datasetId: string;
  datasetName: string;
  title: string;
  reportType: string;
  format: 'CSV' | 'PDF';
  fileSizeBytes: number;
  status: 'Queued' | 'Running' | 'Completed' | 'Failed';
  errorMessage?: string | null;
  createdAt: string;
}
