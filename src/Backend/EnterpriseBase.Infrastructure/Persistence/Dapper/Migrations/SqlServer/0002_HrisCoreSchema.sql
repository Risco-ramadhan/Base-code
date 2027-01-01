-- =============================================================================
-- HRIS Phase 1 Core Schema (SQL Server) — Pure Dapper + DbUp
-- Extends EnterpriseBase with:
--   - Dynamic OrgUnit Tree & Multi-Legal-Entity
--   - Work Locations (Geofence & Timezone ready for Mobile/Device integration)
--   - Effective-Dated Employee Assignments & PKWT/PKWTT Contracts
--   - Hybrid Custom Field Definitions + JSON Attributes
--   - Role DataScope + Dynamic Approval Approvers + Out-of-Office Delegations
-- =============================================================================

-- 0. Extend existing AppRoles & MenuApprovalSteps
IF COL_LENGTH(N'dbo.AppRoles', N'DataScope') IS NULL
BEGIN
    ALTER TABLE dbo.AppRoles
        ADD DataScope NVARCHAR(40) NOT NULL CONSTRAINT DF_AppRoles_DataScope DEFAULT N'All';
END;

IF COL_LENGTH(N'dbo.MenuApprovalSteps', N'ApproverType') IS NULL
BEGIN
    ALTER TABLE dbo.MenuApprovalSteps
        ADD ApproverType NVARCHAR(40) NOT NULL CONSTRAINT DF_MenuApprovalSteps_ApproverType DEFAULT N'Role';
END;

IF COL_LENGTH(N'dbo.MenuApprovalSteps', N'ApproverLevel') IS NULL
BEGIN
    ALTER TABLE dbo.MenuApprovalSteps
        ADD ApproverLevel INT NULL;
END;

IF COL_LENGTH(N'dbo.MenuApprovalSteps', N'ApproverOrgUnitTypeCode') IS NULL
BEGIN
    ALTER TABLE dbo.MenuApprovalSteps
        ADD ApproverOrgUnitTypeCode NVARCHAR(80) NULL;
END;

-- 1. HrisLegalEntities
IF OBJECT_ID(N'dbo.HrisLegalEntities', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisLegalEntities (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisLegalEntities PRIMARY KEY,
        Code NVARCHAR(60) NOT NULL,
        Name NVARCHAR(200) NOT NULL,
        TaxId NVARCHAR(60) NULL,
        Address NVARCHAR(500) NULL,
        IsDefault BIT NOT NULL CONSTRAINT DF_HrisLegalEntities_IsDefault DEFAULT 0,
        IsActive BIT NOT NULL CONSTRAINT DF_HrisLegalEntities_IsActive DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisLegalEntities_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisLegalEntities_IsDeleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_HrisLegalEntities_Code ON dbo.HrisLegalEntities(Code) WHERE IsDeleted = 0;
END;

-- 2. HrisWorkLocations
IF OBJECT_ID(N'dbo.HrisWorkLocations', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisWorkLocations (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisWorkLocations PRIMARY KEY,
        LegalEntityId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisWorkLocations_LegalEntity REFERENCES dbo.HrisLegalEntities(Id) ON DELETE NO ACTION,
        Code NVARCHAR(60) NOT NULL,
        Name NVARCHAR(180) NOT NULL,
        Address NVARCHAR(500) NULL,
        TimeZone NVARCHAR(80) NOT NULL CONSTRAINT DF_HrisWorkLocations_TimeZone DEFAULT N'Asia/Jakarta',
        Latitude DECIMAL(9, 6) NULL,
        Longitude DECIMAL(9, 6) NULL,
        GeofenceRadiusMeters INT NOT NULL CONSTRAINT DF_HrisWorkLocations_Radius DEFAULT 150,
        IsActive BIT NOT NULL CONSTRAINT DF_HrisWorkLocations_IsActive DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisWorkLocations_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisWorkLocations_IsDeleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_HrisWorkLocations_Code ON dbo.HrisWorkLocations(Code) WHERE IsDeleted = 0;
END;

-- 3. HrisOrgUnitTypes
IF OBJECT_ID(N'dbo.HrisOrgUnitTypes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisOrgUnitTypes (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisOrgUnitTypes PRIMARY KEY,
        Code NVARCHAR(60) NOT NULL,
        Name NVARCHAR(120) NOT NULL,
        LevelOrder INT NOT NULL CONSTRAINT DF_HrisOrgUnitTypes_LevelOrder DEFAULT 1,
        IsActive BIT NOT NULL CONSTRAINT DF_HrisOrgUnitTypes_IsActive DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisOrgUnitTypes_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisOrgUnitTypes_IsDeleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_HrisOrgUnitTypes_Code ON dbo.HrisOrgUnitTypes(Code) WHERE IsDeleted = 0;
END;

-- 4. HrisOrgUnits
IF OBJECT_ID(N'dbo.HrisOrgUnits', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisOrgUnits (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisOrgUnits PRIMARY KEY,
        ParentId UNIQUEIDENTIFIER NULL CONSTRAINT FK_HrisOrgUnits_Parent REFERENCES dbo.HrisOrgUnits(Id) ON DELETE NO ACTION,
        OrgUnitTypeId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisOrgUnits_Type REFERENCES dbo.HrisOrgUnitTypes(Id) ON DELETE NO ACTION,
        LegalEntityId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisOrgUnits_LegalEntity REFERENCES dbo.HrisLegalEntities(Id) ON DELETE NO ACTION,
        Code NVARCHAR(60) NOT NULL,
        Name NVARCHAR(180) NOT NULL,
        CostCenterCode NVARCHAR(60) NULL,
        HeadEmployeeId UNIQUEIDENTIFIER NULL,
        HierarchyPath NVARCHAR(1000) NOT NULL CONSTRAINT DF_HrisOrgUnits_Path DEFAULT N'/',
        EffectiveFrom DATE NOT NULL,
        EffectiveTo DATE NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_HrisOrgUnits_IsActive DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisOrgUnits_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisOrgUnits_IsDeleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_HrisOrgUnits_Code ON dbo.HrisOrgUnits(Code) WHERE IsDeleted = 0;
    CREATE INDEX IX_HrisOrgUnits_ParentId ON dbo.HrisOrgUnits(ParentId);
    CREATE INDEX IX_HrisOrgUnits_HierarchyPath ON dbo.HrisOrgUnits(HierarchyPath);
END;

-- 5. HrisJobGrades
IF OBJECT_ID(N'dbo.HrisJobGrades', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisJobGrades (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisJobGrades PRIMARY KEY,
        Code NVARCHAR(60) NOT NULL,
        Name NVARCHAR(120) NOT NULL,
        LevelRank INT NOT NULL CONSTRAINT DF_HrisJobGrades_Rank DEFAULT 1,
        MinSalary DECIMAL(18, 2) NULL,
        MaxSalary DECIMAL(18, 2) NULL,
        Description NVARCHAR(400) NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_HrisJobGrades_IsActive DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisJobGrades_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisJobGrades_IsDeleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_HrisJobGrades_Code ON dbo.HrisJobGrades(Code) WHERE IsDeleted = 0;
END;

-- 6. HrisJobPositions
IF OBJECT_ID(N'dbo.HrisJobPositions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisJobPositions (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisJobPositions PRIMARY KEY,
        Code NVARCHAR(60) NOT NULL,
        Title NVARCHAR(180) NOT NULL,
        DefaultOrgUnitId UNIQUEIDENTIFIER NULL CONSTRAINT FK_HrisJobPositions_OrgUnit REFERENCES dbo.HrisOrgUnits(Id) ON DELETE NO ACTION,
        DefaultJobGradeId UNIQUEIDENTIFIER NULL CONSTRAINT FK_HrisJobPositions_Grade REFERENCES dbo.HrisJobGrades(Id) ON DELETE NO ACTION,
        IsActive BIT NOT NULL CONSTRAINT DF_HrisJobPositions_IsActive DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisJobPositions_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisJobPositions_IsDeleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_HrisJobPositions_Code ON dbo.HrisJobPositions(Code) WHERE IsDeleted = 0;
END;

-- 7. HrisEmployees
IF OBJECT_ID(N'dbo.HrisEmployees', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisEmployees (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisEmployees PRIMARY KEY,
        EmployeeNumber NVARCHAR(60) NOT NULL,
        AttendanceDevicePin NVARCHAR(60) NULL,
        UserId UNIQUEIDENTIFIER NULL CONSTRAINT FK_HrisEmployees_User REFERENCES dbo.AppUsers(Id) ON DELETE NO ACTION,
        FullName NVARCHAR(200) NOT NULL,
        PreferredName NVARCHAR(120) NULL,
        Email NVARCHAR(200) NULL,
        Phone NVARCHAR(50) NULL,
        Gender NVARCHAR(20) NULL,
        DateOfBirth DATE NULL,
        NationalId NVARCHAR(60) NULL,
        TaxId NVARCHAR(60) NULL,
        PtkpStatus NVARCHAR(20) NULL,
        BankName NVARCHAR(100) NULL,
        BankAccountNumber NVARCHAR(80) NULL,
        BankAccountHolder NVARCHAR(180) NULL,
        JoinDate DATE NOT NULL,
        ResignDate DATE NULL,
        EmploymentStatus NVARCHAR(40) NOT NULL CONSTRAINT DF_HrisEmployees_Status DEFAULT N'Active',
        EmploymentType NVARCHAR(40) NOT NULL CONSTRAINT DF_HrisEmployees_Type DEFAULT N'PKWTT',
        CustomAttributesJson NVARCHAR(MAX) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisEmployees_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisEmployees_IsDeleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_HrisEmployees_Number ON dbo.HrisEmployees(EmployeeNumber) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX IX_HrisEmployees_DevicePin ON dbo.HrisEmployees(AttendanceDevicePin) WHERE AttendanceDevicePin IS NOT NULL AND IsDeleted = 0;
    CREATE UNIQUE INDEX IX_HrisEmployees_UserId ON dbo.HrisEmployees(UserId) WHERE UserId IS NOT NULL AND IsDeleted = 0;
    CREATE INDEX IX_HrisEmployees_Status ON dbo.HrisEmployees(EmploymentStatus);
END;

-- 8. HrisEmployeeAssignments (Effective-Dated SCD Type-2)
IF OBJECT_ID(N'dbo.HrisEmployeeAssignments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisEmployeeAssignments (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisEmployeeAssignments PRIMARY KEY,
        EmployeeId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisEmpAssign_Employee REFERENCES dbo.HrisEmployees(Id) ON DELETE CASCADE,
        EffectiveFrom DATE NOT NULL,
        EffectiveTo DATE NULL,
        ChangeReason NVARCHAR(50) NOT NULL CONSTRAINT DF_HrisEmpAssign_Reason DEFAULT N'Hire',
        LegalEntityId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisEmpAssign_LegalEntity REFERENCES dbo.HrisLegalEntities(Id) ON DELETE NO ACTION,
        OrgUnitId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisEmpAssign_OrgUnit REFERENCES dbo.HrisOrgUnits(Id) ON DELETE NO ACTION,
        WorkLocationId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisEmpAssign_Location REFERENCES dbo.HrisWorkLocations(Id) ON DELETE NO ACTION,
        JobPositionId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisEmpAssign_Position REFERENCES dbo.HrisJobPositions(Id) ON DELETE NO ACTION,
        JobGradeId UNIQUEIDENTIFIER NULL CONSTRAINT FK_HrisEmpAssign_Grade REFERENCES dbo.HrisJobGrades(Id) ON DELETE NO ACTION,
        DirectManagerEmployeeId UNIQUEIDENTIFIER NULL CONSTRAINT FK_HrisEmpAssign_DirectMgr REFERENCES dbo.HrisEmployees(Id) ON DELETE NO ACTION,
        MatrixManagerEmployeeId UNIQUEIDENTIFIER NULL CONSTRAINT FK_HrisEmpAssign_MatrixMgr REFERENCES dbo.HrisEmployees(Id) ON DELETE NO ACTION,
        Notes NVARCHAR(500) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisEmpAssign_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisEmpAssign_IsDeleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE INDEX IX_HrisEmpAssign_Employee_Effective ON dbo.HrisEmployeeAssignments(EmployeeId, EffectiveFrom DESC);
    CREATE INDEX IX_HrisEmpAssign_OrgUnit ON dbo.HrisEmployeeAssignments(OrgUnitId);
    CREATE INDEX IX_HrisEmpAssign_DirectMgr ON dbo.HrisEmployeeAssignments(DirectManagerEmployeeId);
END;

-- 9. HrisEmployeeContracts
IF OBJECT_ID(N'dbo.HrisEmployeeContracts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisEmployeeContracts (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisEmployeeContracts PRIMARY KEY,
        EmployeeId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisEmpContracts_Employee REFERENCES dbo.HrisEmployees(Id) ON DELETE CASCADE,
        ContractNumber NVARCHAR(80) NOT NULL,
        ContractType NVARCHAR(40) NOT NULL CONSTRAINT DF_HrisEmpContracts_Type DEFAULT N'PKWTT',
        StartDate DATE NOT NULL,
        EndDate DATE NULL,
        ProbationEndDate DATE NULL,
        Status NVARCHAR(40) NOT NULL CONSTRAINT DF_HrisEmpContracts_Status DEFAULT N'Active',
        Notes NVARCHAR(500) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisEmpContracts_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisEmpContracts_IsDeleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE INDEX IX_HrisEmpContracts_Employee ON dbo.HrisEmployeeContracts(EmployeeId, StartDate DESC);
    CREATE INDEX IX_HrisEmpContracts_EndDate ON dbo.HrisEmployeeContracts(EndDate);
END;

-- 10. HrisCustomFieldDefinitions
IF OBJECT_ID(N'dbo.HrisCustomFieldDefinitions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisCustomFieldDefinitions (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisCustomFieldDefinitions PRIMARY KEY,
        EntityType NVARCHAR(60) NOT NULL CONSTRAINT DF_HrisCustomFields_Entity DEFAULT N'Employee',
        FieldKey NVARCHAR(80) NOT NULL,
        Label NVARCHAR(150) NOT NULL,
        SectionName NVARCHAR(120) NOT NULL CONSTRAINT DF_HrisCustomFields_Section DEFAULT N'Additional Information',
        DataType NVARCHAR(30) NOT NULL CONSTRAINT DF_HrisCustomFields_DataType DEFAULT N'Text',
        OptionsJson NVARCHAR(MAX) NULL,
        IsRequired BIT NOT NULL CONSTRAINT DF_HrisCustomFields_Required DEFAULT 0,
        IsVisibleInList BIT NOT NULL CONSTRAINT DF_HrisCustomFields_Visible DEFAULT 0,
        SortOrder INT NOT NULL CONSTRAINT DF_HrisCustomFields_Sort DEFAULT 10,
        IsActive BIT NOT NULL CONSTRAINT DF_HrisCustomFields_Active DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisCustomFields_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisCustomFields_IsDeleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_HrisCustomFields_Entity_Key ON dbo.HrisCustomFieldDefinitions(EntityType, FieldKey) WHERE IsDeleted = 0;
END;

-- 11. HrisApprovalDelegations
IF OBJECT_ID(N'dbo.HrisApprovalDelegations', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisApprovalDelegations (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisApprovalDelegations PRIMARY KEY,
        DelegatorUserId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisDeleg_Delegator REFERENCES dbo.AppUsers(Id) ON DELETE NO ACTION,
        DelegateUserId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisDeleg_Delegate REFERENCES dbo.AppUsers(Id) ON DELETE NO ACTION,
        StartDate DATE NOT NULL,
        EndDate DATE NOT NULL,
        MenuCode NVARCHAR(100) NULL,
        Reason NVARCHAR(400) NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_HrisDeleg_IsActive DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisDeleg_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisDeleg_IsDeleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE INDEX IX_HrisDeleg_Delegate_Dates ON dbo.HrisApprovalDelegations(DelegateUserId, StartDate, EndDate);
    CREATE INDEX IX_HrisDeleg_Delegator_Dates ON dbo.HrisApprovalDelegations(DelegatorUserId, StartDate, EndDate);
END;
