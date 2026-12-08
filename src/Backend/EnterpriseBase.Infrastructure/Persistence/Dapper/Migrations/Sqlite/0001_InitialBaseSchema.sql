-- =============================================================================
-- EnterpriseBase Core Schema (SQLite — Unit Test / Lightweight Store)
-- =============================================================================

CREATE TABLE IF NOT EXISTS AppUsers (
    Id TEXT NOT NULL PRIMARY KEY,
    Username TEXT NOT NULL UNIQUE,
    Email TEXT NOT NULL UNIQUE,
    PasswordHash TEXT NOT NULL,
    FullName TEXT NOT NULL,
    JobTitle TEXT NULL,
    PhoneNumber TEXT NULL,
    AvatarUrl TEXT NULL,
    IsActive INTEGER NOT NULL DEFAULT 1,
    IsSystemUser INTEGER NOT NULL DEFAULT 0,
    LastLoginAt TEXT NULL,
    RefreshToken TEXT NULL,
    RefreshTokenExpiryTime TEXT NULL,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);

CREATE TABLE IF NOT EXISTS AppRoles (
    Id TEXT NOT NULL PRIMARY KEY,
    Code TEXT NOT NULL UNIQUE,
    Name TEXT NOT NULL,
    Description TEXT NULL,
    AccentColor TEXT NOT NULL DEFAULT '#8C57FF',
    IsSystemRole INTEGER NOT NULL DEFAULT 0,
    IsDefault INTEGER NOT NULL DEFAULT 0,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);

CREATE TABLE IF NOT EXISTS AppPermissions (
    Id TEXT NOT NULL PRIMARY KEY,
    Code TEXT NOT NULL UNIQUE,
    "Group" TEXT NOT NULL,
    Name TEXT NOT NULL,
    Description TEXT NULL,
    RequiredModule TEXT NULL
);

CREATE TABLE IF NOT EXISTS AppMenus (
    Id TEXT NOT NULL PRIMARY KEY,
    ParentId TEXT NULL REFERENCES AppMenus(Id) ON DELETE RESTRICT,
    Code TEXT NOT NULL UNIQUE,
    Title TEXT NOT NULL,
    SectionTitle TEXT NULL,
    Icon TEXT NOT NULL DEFAULT 'mdi-circle-outline',
    RoutePath TEXT NULL,
    PermissionCode TEXT NULL,
    RequiredModule TEXT NULL,
    BadgeText TEXT NULL,
    BadgeColor TEXT NULL,
    SortOrder INTEGER NOT NULL DEFAULT 0,
    IsVisible INTEGER NOT NULL DEFAULT 1,
    IsSystemMenu INTEGER NOT NULL DEFAULT 0,
    RequiresApproval INTEGER NOT NULL DEFAULT 0,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);

CREATE TABLE IF NOT EXISTS AppUserRoles (
    UserId TEXT NOT NULL REFERENCES AppUsers(Id) ON DELETE CASCADE,
    RoleId TEXT NOT NULL REFERENCES AppRoles(Id) ON DELETE CASCADE,
    PRIMARY KEY (UserId, RoleId)
);

CREATE TABLE IF NOT EXISTS AppRolePermissions (
    RoleId TEXT NOT NULL REFERENCES AppRoles(Id) ON DELETE CASCADE,
    PermissionId TEXT NOT NULL REFERENCES AppPermissions(Id) ON DELETE CASCADE,
    PRIMARY KEY (RoleId, PermissionId)
);

CREATE TABLE IF NOT EXISTS AppRoleMenus (
    RoleId TEXT NOT NULL REFERENCES AppRoles(Id) ON DELETE CASCADE,
    MenuId TEXT NOT NULL REFERENCES AppMenus(Id) ON DELETE CASCADE,
    PRIMARY KEY (RoleId, MenuId)
);

CREATE TABLE IF NOT EXISTS AuditLogs (
    Id TEXT NOT NULL PRIMARY KEY,
    ClientCode TEXT NOT NULL,
    UserId TEXT NULL,
    UserName TEXT NULL,
    Action TEXT NOT NULL,
    EntityName TEXT NOT NULL,
    EntityId TEXT NOT NULL,
    OldValues TEXT NULL,
    NewValues TEXT NULL,
    AffectedColumns TEXT NULL,
    IpAddress TEXT NULL,
    CreatedAt TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS IX_AuditLogs_CreatedAt ON AuditLogs(CreatedAt);
CREATE INDEX IF NOT EXISTS IX_AuditLogs_EntityName ON AuditLogs(EntityName);

CREATE TABLE IF NOT EXISTS MenuApprovalSteps (
    Id TEXT NOT NULL PRIMARY KEY,
    MenuId TEXT NOT NULL REFERENCES AppMenus(Id) ON DELETE CASCADE,
    StepOrder INTEGER NOT NULL,
    StepName TEXT NOT NULL,
    ApproverRoleId TEXT NULL REFERENCES AppRoles(Id) ON DELETE RESTRICT,
    ApproverUserId TEXT NULL REFERENCES AppUsers(Id) ON DELETE RESTRICT,
    IsMandatory INTEGER NOT NULL DEFAULT 1,
    UNIQUE (MenuId, StepOrder)
);

CREATE TABLE IF NOT EXISTS ApprovalInstances (
    Id TEXT NOT NULL PRIMARY KEY,
    MenuCode TEXT NOT NULL,
    MenuTitle TEXT NOT NULL,
    EntityName TEXT NOT NULL,
    EntityId TEXT NOT NULL,
    DocumentNumber TEXT NOT NULL,
    DocumentTitle TEXT NOT NULL,
    DocumentSummary TEXT NULL,
    RoutePath TEXT NULL,
    Status INTEGER NOT NULL,
    CurrentStepOrder INTEGER NOT NULL,
    TotalSteps INTEGER NOT NULL,
    RequestedByUserId TEXT NOT NULL,
    RequestedByName TEXT NOT NULL,
    RequestedAt TEXT NOT NULL,
    CompletedAt TEXT NULL,
    CompletedByName TEXT NULL,
    FinalRemarks TEXT NULL,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE INDEX IF NOT EXISTS IX_ApprovalInstances_MenuCode_Status ON ApprovalInstances(MenuCode, Status);
CREATE INDEX IF NOT EXISTS IX_ApprovalInstances_EntityId ON ApprovalInstances(EntityId);

CREATE TABLE IF NOT EXISTS ApprovalInstanceSteps (
    Id TEXT NOT NULL PRIMARY KEY,
    ApprovalInstanceId TEXT NOT NULL REFERENCES ApprovalInstances(Id) ON DELETE CASCADE,
    StepOrder INTEGER NOT NULL,
    StepName TEXT NOT NULL,
    ApproverRoleId TEXT NULL,
    ApproverRoleCode TEXT NULL,
    ApproverRoleName TEXT NULL,
    ApproverUserId TEXT NULL,
    ApproverUserName TEXT NULL,
    StepStatus INTEGER NOT NULL,
    ActionByUserId TEXT NULL,
    ActionByName TEXT NULL,
    ActionAt TEXT NULL,
    Comments TEXT NULL,
    UNIQUE (ApprovalInstanceId, StepOrder)
);

CREATE TABLE IF NOT EXISTS ApprovalActionLogs (
    Id TEXT NOT NULL PRIMARY KEY,
    ApprovalInstanceId TEXT NOT NULL REFERENCES ApprovalInstances(Id) ON DELETE CASCADE,
    StepOrder INTEGER NULL,
    ActionType TEXT NOT NULL,
    FromStatus INTEGER NULL,
    ToStatus INTEGER NOT NULL,
    ActorUserId TEXT NOT NULL,
    ActorName TEXT NOT NULL,
    Comments TEXT NULL,
    CreatedAt TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS PurchaseRequests (
    Id TEXT NOT NULL PRIMARY KEY,
    DocumentNumber TEXT NOT NULL UNIQUE,
    Title TEXT NOT NULL,
    Department TEXT NOT NULL,
    VendorName TEXT NOT NULL,
    TotalAmount REAL NOT NULL,
    Currency TEXT NOT NULL,
    Notes TEXT NULL,
    ApprovalStatus INTEGER NOT NULL DEFAULT 0,
    CurrentStepOrder INTEGER NOT NULL DEFAULT 0,
    TotalSteps INTEGER NOT NULL DEFAULT 0,
    ApprovalInstanceId TEXT NULL,
    SubmittedAt TEXT NULL,
    SubmittedBy TEXT NULL,
    FinalizedAt TEXT NULL,
    FinalizedBy TEXT NULL,
    StatusRemarks TEXT NULL,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE INDEX IF NOT EXISTS IX_PurchaseRequests_ApprovalStatus ON PurchaseRequests(ApprovalStatus);
