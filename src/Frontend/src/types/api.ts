export interface ApiResponse<T> {
  success: boolean
  message: string
  data: T
  errorCode?: string | null
  errors?: Record<string, string[]> | null
  timestamp: string
}

export interface PagedResponse<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

export interface ClientBranding {
  appName: string
  appTagline: string
  logoText: string
  logoUrl?: string | null
  primaryColor: string
  secondaryColor: string
  defaultTheme: 'light' | 'dark' | string
  skin: 'default' | 'bordered' | string
  footerCopyright: string
}

export interface PublicClientInfo {
  clientId: string
  clientCode: string
  clientName: string
  edition: string
  environmentLabel: string
  databaseProvider: string
  branding: ClientBranding
  modules: Record<string, boolean>
  featureFlags: Record<string, boolean>
  activeCustomizations: string[]
}

export interface NavigationMenuItem {
  id: string
  parentId?: string | null
  code: string
  title: string
  sectionTitle?: string | null
  icon?: string | null
  routePath?: string | null
  permissionCode?: string | null
  requiredModule?: string | null
  badgeText?: string | null
  badgeColor?: string | null
  sortOrder: number
  children: NavigationMenuItem[]
}

export interface CurrentUserSession {
  id: string
  username: string
  email: string
  fullName: string
  jobTitle?: string | null
  avatarUrl?: string | null
  roles: string[]
  permissions: string[]
  menus: NavigationMenuItem[]
}

export interface AuthResponse {
  accessToken: string
  refreshToken: string
  accessTokenExpiresAt: string
  user: CurrentUserSession
}

export interface UserRoleBadge {
  id: string
  code: string
  name: string
  accentColor?: string | null
}

export interface UserListItem {
  id: string
  username: string
  email: string
  fullName: string
  jobTitle?: string | null
  phoneNumber?: string | null
  avatarUrl?: string | null
  isActive: boolean
  isSystemUser: boolean
  lastLoginAt?: string | null
  createdAt: string
  roles: UserRoleBadge[]
}

export interface RoleSummary {
  id: string
  code: string
  name: string
  description?: string | null
  accentColor?: string | null
  isSystemRole: boolean
  isDefault: boolean
  userCount: number
  permissionCount: number
  menuCount: number
  sampleUsers: string[]
}

export interface RoleDetail {
  id: string
  code: string
  name: string
  description?: string | null
  accentColor?: string | null
  isSystemRole: boolean
  isDefault: boolean
  permissionIds: string[]
  menuIds: string[]
}

export interface PermissionItem {
  id: string
  code: string
  group: string
  name: string
  description?: string | null
  requiredModule?: string | null
  isModuleEnabled: boolean
}

export interface PermissionGroup {
  group: string
  permissions: PermissionItem[]
}

export interface MenuManageItem {
  id: string
  parentId?: string | null
  code: string
  title: string
  sectionTitle?: string | null
  icon?: string | null
  routePath?: string | null
  permissionCode?: string | null
  requiredModule?: string | null
  badgeText?: string | null
  badgeColor?: string | null
  sortOrder: number
  isVisible: boolean
  isSystemMenu: boolean
  isModuleEnabled: boolean
  requiresApproval: boolean
  approvalStepCount: number
  children: MenuManageItem[]
}

export type ApprovalStatus = 'Draft' | 'Pending' | 'Approved' | 'Rejected' | 'Void'

export interface MenuApprovalStep {
  id?: string
  stepOrder: number
  stepName: string
  approverRoleId?: string | null
  approverRoleCode?: string | null
  approverRoleName?: string | null
  approverUserId?: string | null
  approverUserName?: string | null
  isMandatory: boolean
}

export interface MenuApprovalRule {
  menuId: string
  menuCode: string
  menuTitle: string
  requiresApproval: boolean
  steps: MenuApprovalStep[]
}

export interface ApprovalInboxItem {
  instanceId: string
  menuCode: string
  menuTitle: string
  entityName: string
  entityId: string
  documentNumber: string
  documentTitle: string
  documentSummary?: string | null
  routePath?: string | null
  status: ApprovalStatus
  currentStepOrder: number
  totalSteps: number
  currentStepName?: string | null
  currentApproverLabel?: string | null
  requestedByName: string
  requestedAt: string
  completedAt?: string | null
  finalRemarks?: string | null
  canCurrentUserAct: boolean
}

export interface ApprovalInstanceStep {
  id: string
  stepOrder: number
  stepName: string
  approverRoleName?: string | null
  approverUserName?: string | null
  stepStatus: ApprovalStatus
  actionByName?: string | null
  actionAt?: string | null
  comments?: string | null
}

export interface ApprovalActionLog {
  id: string
  stepOrder?: number | null
  actionType: string
  fromStatus: ApprovalStatus
  toStatus: ApprovalStatus
  actorName: string
  comments?: string | null
  createdAt: string
}

export interface ApprovalInstanceDetail {
  instanceId: string
  menuCode: string
  menuTitle: string
  entityName: string
  entityId: string
  documentNumber: string
  documentTitle: string
  documentSummary?: string | null
  status: ApprovalStatus
  currentStepOrder: number
  totalSteps: number
  requestedByName: string
  requestedAt: string
  completedAt?: string | null
  completedByName?: string | null
  finalRemarks?: string | null
  canCurrentUserAct: boolean
  steps: ApprovalInstanceStep[]
  logs: ApprovalActionLog[]
}

export interface PurchaseRequestItem {
  id: string
  documentNumber: string
  title: string
  department: string
  vendorName: string
  totalAmount: number
  currency: string
  notes?: string | null
  approvalStatus: ApprovalStatus
  currentStepOrder: number
  totalSteps: number
  approvalInstanceId?: string | null
  submittedAt?: string | null
  submittedBy?: string | null
  finalizedAt?: string | null
  finalizedBy?: string | null
  statusRemarks?: string | null
  createdAt: string
  createdBy?: string | null
  canCurrentUserApprove: boolean
}

export interface PurchaseRequestSummaryCounts {
  draft: number
  pending: number
  approved: number
  rejected: number
  void: number
}

export interface PurchaseRequestListResult {
  pageData: PagedResponse<PurchaseRequestItem>
  counts: PurchaseRequestSummaryCounts
  menuRequiresApproval: boolean
  menuApprovalStepsCount: number
}

export interface AuditLogItem {
  id: string
  clientCode: string
  userId?: string | null
  userName?: string | null
  action: string
  entityName: string
  entityId: string
  oldValues?: string | null
  newValues?: string | null
  affectedColumns?: string | null
  ipAddress?: string | null
  createdAt: string
}

export interface DashboardStats {
  totalUsers: number
  activeUsers: number
  totalRoles: number
  totalPermissions: number
  totalMenus: number
  enabledModulesCount: number
  totalModulesCount: number
  auditEventsLast24Hours: number
  welcomeSubtitle: string
  clientHighlights: string[]
  recentActivities: {
    id: string
    action: string
    entityName: string
    userName?: string | null
    createdAt: string
  }[]
  roleDistribution: {
    roleName: string
    accentColor?: string | null
    userCount: number
  }[]
}
