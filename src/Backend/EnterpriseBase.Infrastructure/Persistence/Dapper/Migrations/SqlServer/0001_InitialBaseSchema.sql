-- =============================================================================
-- EnterpriseBase Core Schema (SQL Server) — Pure Dapper + DbUp
-- Tables: 8 Identity/RBAC/Platform + 5 Approval Workflow & PurchaseRequests
-- =============================================================================

-- 1. AppUsers
IF OBJECT_ID(N'dbo.AppUsers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AppUsers (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_AppUsers PRIMARY KEY,
        Username NVARCHAR(100) NOT NULL,
        Email NVARCHAR(200) NOT NULL,
        PasswordHash NVARCHAR(500) NOT NULL,
        FullName NVARCHAR(200) NOT NULL,
        JobTitle NVARCHAR(150) NULL,
        PhoneNumber NVARCHAR(50) NULL,
        AvatarUrl NVARCHAR(500) NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_AppUsers_IsActive DEFAULT 1,
        IsSystemUser BIT NOT NULL CONSTRAINT DF_AppUsers_IsSystemUser DEFAULT 0,
        LastLoginAt DATETIME2 NULL,
        RefreshToken NVARCHAR(500) NULL,
        RefreshTokenExpiryTime DATETIME2 NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_AppUsers_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_AppUsers_IsDeleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_AppUsers_Username ON dbo.AppUsers(Username);
    CREATE UNIQUE INDEX IX_AppUsers_Email ON dbo.AppUsers(Email);
END;

-- 2. AppRoles
IF OBJECT_ID(N'dbo.AppRoles', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AppRoles (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_AppRoles PRIMARY KEY,
        Code NVARCHAR(80) NOT NULL,
        Name NVARCHAR(120) NOT NULL,
        Description NVARCHAR(400) NULL,
        AccentColor NVARCHAR(40) NOT NULL CONSTRAINT DF_AppRoles_AccentColor DEFAULT N'#8C57FF',
        IsSystemRole BIT NOT NULL CONSTRAINT DF_AppRoles_IsSystemRole DEFAULT 0,
        IsDefault BIT NOT NULL CONSTRAINT DF_AppRoles_IsDefault DEFAULT 0,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_AppRoles_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_AppRoles_IsDeleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_AppRoles_Code ON dbo.AppRoles(Code);
END;

-- 3. AppPermissions
IF OBJECT_ID(N'dbo.AppPermissions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AppPermissions (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_AppPermissions PRIMARY KEY,
        Code NVARCHAR(150) NOT NULL,
        [Group] NVARCHAR(100) NOT NULL,
        Name NVARCHAR(150) NOT NULL,
        Description NVARCHAR(400) NULL,
        RequiredModule NVARCHAR(100) NULL
    );
    CREATE UNIQUE INDEX IX_AppPermissions_Code ON dbo.AppPermissions(Code);
END;

-- 4. AppMenus
IF OBJECT_ID(N'dbo.AppMenus', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AppMenus (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_AppMenus PRIMARY KEY,
        ParentId UNIQUEIDENTIFIER NULL CONSTRAINT FK_AppMenus_Parent REFERENCES dbo.AppMenus(Id) ON DELETE NO ACTION,
        Code NVARCHAR(100) NOT NULL,
        Title NVARCHAR(150) NOT NULL,
        SectionTitle NVARCHAR(100) NULL,
        Icon NVARCHAR(100) NOT NULL CONSTRAINT DF_AppMenus_Icon DEFAULT N'mdi-circle-outline',
        RoutePath NVARCHAR(250) NULL,
        PermissionCode NVARCHAR(150) NULL,
        RequiredModule NVARCHAR(100) NULL,
        BadgeText NVARCHAR(50) NULL,
        BadgeColor NVARCHAR(40) NULL,
        SortOrder INT NOT NULL CONSTRAINT DF_AppMenus_SortOrder DEFAULT 0,
        IsVisible BIT NOT NULL CONSTRAINT DF_AppMenus_IsVisible DEFAULT 1,
        IsSystemMenu BIT NOT NULL CONSTRAINT DF_AppMenus_IsSystemMenu DEFAULT 0,
        RequiresApproval BIT NOT NULL CONSTRAINT DF_AppMenus_RequiresApproval DEFAULT 0,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_AppMenus_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_AppMenus_IsDeleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_AppMenus_Code ON dbo.AppMenus(Code);
END;

-- 5. AppUserRoles
IF OBJECT_ID(N'dbo.AppUserRoles', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AppUserRoles (
        UserId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_AppUserRoles_User REFERENCES dbo.AppUsers(Id) ON DELETE CASCADE,
        RoleId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_AppUserRoles_Role REFERENCES dbo.AppRoles(Id) ON DELETE CASCADE,
        CONSTRAINT PK_AppUserRoles PRIMARY KEY (UserId, RoleId)
    );
END;

-- 6. AppRolePermissions
IF OBJECT_ID(N'dbo.AppRolePermissions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AppRolePermissions (
        RoleId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_AppRolePermissions_Role REFERENCES dbo.AppRoles(Id) ON DELETE CASCADE,
        PermissionId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_AppRolePermissions_Permission REFERENCES dbo.AppPermissions(Id) ON DELETE CASCADE,
        CONSTRAINT PK_AppRolePermissions PRIMARY KEY (RoleId, PermissionId)
    );
END;

-- 7. AppRoleMenus
IF OBJECT_ID(N'dbo.AppRoleMenus', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AppRoleMenus (
        RoleId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_AppRoleMenus_Role REFERENCES dbo.AppRoles(Id) ON DELETE CASCADE,
        MenuId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_AppRoleMenus_Menu REFERENCES dbo.AppMenus(Id) ON DELETE CASCADE,
        CONSTRAINT PK_AppRoleMenus PRIMARY KEY (RoleId, MenuId)
    );
END;

-- 8. AuditLogs
IF OBJECT_ID(N'dbo.AuditLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AuditLogs (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_AuditLogs PRIMARY KEY,
        ClientCode NVARCHAR(80) NOT NULL,
        UserId UNIQUEIDENTIFIER NULL,
        UserName NVARCHAR(150) NULL,
        Action NVARCHAR(50) NOT NULL,
        EntityName NVARCHAR(150) NOT NULL,
        EntityId NVARCHAR(150) NOT NULL,
        OldValues NVARCHAR(MAX) NULL,
        NewValues NVARCHAR(MAX) NULL,
        AffectedColumns NVARCHAR(1000) NULL,
        IpAddress NVARCHAR(64) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_AuditLogs_CreatedAt DEFAULT SYSUTCDATETIME()
    );
    CREATE INDEX IX_AuditLogs_CreatedAt ON dbo.AuditLogs(CreatedAt);
    CREATE INDEX IX_AuditLogs_EntityName ON dbo.AuditLogs(EntityName);
END;

-- 9. MenuApprovalSteps
IF OBJECT_ID(N'dbo.MenuApprovalSteps', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MenuApprovalSteps (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MenuApprovalSteps PRIMARY KEY,
        MenuId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_MenuApprovalSteps_Menu REFERENCES dbo.AppMenus(Id) ON DELETE CASCADE,
        StepOrder INT NOT NULL,
        StepName NVARCHAR(150) NOT NULL,
        ApproverRoleId UNIQUEIDENTIFIER NULL CONSTRAINT FK_MenuApprovalSteps_Role REFERENCES dbo.AppRoles(Id) ON DELETE NO ACTION,
        ApproverUserId UNIQUEIDENTIFIER NULL CONSTRAINT FK_MenuApprovalSteps_User REFERENCES dbo.AppUsers(Id) ON DELETE NO ACTION,
        IsMandatory BIT NOT NULL CONSTRAINT DF_MenuApprovalSteps_IsMandatory DEFAULT 1
    );
    CREATE UNIQUE INDEX IX_MenuApprovalSteps_MenuId_StepOrder ON dbo.MenuApprovalSteps(MenuId, StepOrder);
END;

-- 10. ApprovalInstances
IF OBJECT_ID(N'dbo.ApprovalInstances', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ApprovalInstances (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_ApprovalInstances PRIMARY KEY,
        MenuCode NVARCHAR(100) NOT NULL,
        MenuTitle NVARCHAR(150) NOT NULL,
        EntityName NVARCHAR(120) NOT NULL,
        EntityId UNIQUEIDENTIFIER NOT NULL,
        DocumentNumber NVARCHAR(80) NOT NULL,
        DocumentTitle NVARCHAR(250) NOT NULL,
        DocumentSummary NVARCHAR(500) NULL,
        RoutePath NVARCHAR(250) NULL,
        Status INT NOT NULL,
        CurrentStepOrder INT NOT NULL,
        TotalSteps INT NOT NULL,
        RequestedByUserId UNIQUEIDENTIFIER NOT NULL,
        RequestedByName NVARCHAR(180) NOT NULL,
        RequestedAt DATETIME2 NOT NULL,
        CompletedAt DATETIME2 NULL,
        CompletedByName NVARCHAR(180) NULL,
        FinalRemarks NVARCHAR(1000) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_ApprovalInstances_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_ApprovalInstances_IsDeleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE INDEX IX_ApprovalInstances_MenuCode_Status ON dbo.ApprovalInstances(MenuCode, Status);
    CREATE INDEX IX_ApprovalInstances_EntityId ON dbo.ApprovalInstances(EntityId);
END;

-- 11. ApprovalInstanceSteps
IF OBJECT_ID(N'dbo.ApprovalInstanceSteps', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ApprovalInstanceSteps (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_ApprovalInstanceSteps PRIMARY KEY,
        ApprovalInstanceId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_ApprovalInstanceSteps_Instance REFERENCES dbo.ApprovalInstances(Id) ON DELETE CASCADE,
        StepOrder INT NOT NULL,
        StepName NVARCHAR(150) NOT NULL,
        ApproverRoleId UNIQUEIDENTIFIER NULL,
        ApproverRoleCode NVARCHAR(80) NULL,
        ApproverRoleName NVARCHAR(150) NULL,
        ApproverUserId UNIQUEIDENTIFIER NULL,
        ApproverUserName NVARCHAR(180) NULL,
        StepStatus INT NOT NULL,
        ActionByUserId UNIQUEIDENTIFIER NULL,
        ActionByName NVARCHAR(180) NULL,
        ActionAt DATETIME2 NULL,
        Comments NVARCHAR(1000) NULL
    );
    CREATE UNIQUE INDEX IX_ApprovalInstanceSteps_Instance_Order ON dbo.ApprovalInstanceSteps(ApprovalInstanceId, StepOrder);
END;

-- 12. ApprovalActionLogs
IF OBJECT_ID(N'dbo.ApprovalActionLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ApprovalActionLogs (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_ApprovalActionLogs PRIMARY KEY,
        ApprovalInstanceId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_ApprovalActionLogs_Instance REFERENCES dbo.ApprovalInstances(Id) ON DELETE CASCADE,
        StepOrder INT NULL,
        ActionType NVARCHAR(50) NOT NULL,
        FromStatus INT NULL,
        ToStatus INT NOT NULL,
        ActorUserId UNIQUEIDENTIFIER NOT NULL,
        ActorName NVARCHAR(180) NOT NULL,
        Comments NVARCHAR(1000) NULL,
        CreatedAt DATETIME2 NOT NULL
    );
END;

-- 13. PurchaseRequests
IF OBJECT_ID(N'dbo.PurchaseRequests', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PurchaseRequests (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_PurchaseRequests PRIMARY KEY,
        DocumentNumber NVARCHAR(80) NOT NULL,
        Title NVARCHAR(220) NOT NULL,
        Department NVARCHAR(120) NOT NULL,
        VendorName NVARCHAR(180) NOT NULL,
        TotalAmount DECIMAL(18, 2) NOT NULL,
        Currency NVARCHAR(10) NOT NULL,
        Notes NVARCHAR(1000) NULL,
        ApprovalStatus INT NOT NULL CONSTRAINT DF_PurchaseRequests_ApprovalStatus DEFAULT 0,
        CurrentStepOrder INT NOT NULL CONSTRAINT DF_PurchaseRequests_CurrentStep DEFAULT 0,
        TotalSteps INT NOT NULL CONSTRAINT DF_PurchaseRequests_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt DATETIME2 NULL,
        SubmittedBy NVARCHAR(180) NULL,
        FinalizedAt DATETIME2 NULL,
        FinalizedBy NVARCHAR(180) NULL,
        StatusRemarks NVARCHAR(1000) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_PurchaseRequests_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_PurchaseRequests_IsDeleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_PurchaseRequests_DocumentNumber ON dbo.PurchaseRequests(DocumentNumber);
    CREATE INDEX IX_PurchaseRequests_ApprovalStatus ON dbo.PurchaseRequests(ApprovalStatus);
END;
