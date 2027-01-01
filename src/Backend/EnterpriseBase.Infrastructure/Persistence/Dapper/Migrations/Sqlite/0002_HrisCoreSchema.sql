-- =============================================================================
-- HRIS Phase 1 Core Schema (SQLite — Unit Tests / Lightweight Store)
-- =============================================================================

ALTER TABLE AppRoles ADD COLUMN DataScope TEXT NOT NULL DEFAULT 'All';
ALTER TABLE MenuApprovalSteps ADD COLUMN ApproverType TEXT NOT NULL DEFAULT 'Role';
ALTER TABLE MenuApprovalSteps ADD COLUMN ApproverLevel INTEGER NULL;
ALTER TABLE MenuApprovalSteps ADD COLUMN ApproverOrgUnitTypeCode TEXT NULL;

CREATE TABLE IF NOT EXISTS HrisLegalEntities (
    Id TEXT NOT NULL PRIMARY KEY,
    Code TEXT NOT NULL,
    Name TEXT NOT NULL,
    TaxId TEXT NULL,
    Address TEXT NULL,
    IsDefault INTEGER NOT NULL DEFAULT 0,
    IsActive INTEGER NOT NULL DEFAULT 1,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisLegalEntities_Code ON HrisLegalEntities(Code) WHERE IsDeleted = 0;

CREATE TABLE IF NOT EXISTS HrisWorkLocations (
    Id TEXT NOT NULL PRIMARY KEY,
    LegalEntityId TEXT NOT NULL REFERENCES HrisLegalEntities(Id) ON DELETE RESTRICT,
    Code TEXT NOT NULL,
    Name TEXT NOT NULL,
    Address TEXT NULL,
    TimeZone TEXT NOT NULL DEFAULT 'Asia/Jakarta',
    Latitude REAL NULL,
    Longitude REAL NULL,
    GeofenceRadiusMeters INTEGER NOT NULL DEFAULT 150,
    IsActive INTEGER NOT NULL DEFAULT 1,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisWorkLocations_Code ON HrisWorkLocations(Code) WHERE IsDeleted = 0;

CREATE TABLE IF NOT EXISTS HrisOrgUnitTypes (
    Id TEXT NOT NULL PRIMARY KEY,
    Code TEXT NOT NULL,
    Name TEXT NOT NULL,
    LevelOrder INTEGER NOT NULL DEFAULT 1,
    IsActive INTEGER NOT NULL DEFAULT 1,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisOrgUnitTypes_Code ON HrisOrgUnitTypes(Code) WHERE IsDeleted = 0;

CREATE TABLE IF NOT EXISTS HrisOrgUnits (
    Id TEXT NOT NULL PRIMARY KEY,
    ParentId TEXT NULL REFERENCES HrisOrgUnits(Id) ON DELETE RESTRICT,
    OrgUnitTypeId TEXT NOT NULL REFERENCES HrisOrgUnitTypes(Id) ON DELETE RESTRICT,
    LegalEntityId TEXT NOT NULL REFERENCES HrisLegalEntities(Id) ON DELETE RESTRICT,
    Code TEXT NOT NULL,
    Name TEXT NOT NULL,
    CostCenterCode TEXT NULL,
    HeadEmployeeId TEXT NULL,
    HierarchyPath TEXT NOT NULL DEFAULT '/',
    EffectiveFrom TEXT NOT NULL,
    EffectiveTo TEXT NULL,
    IsActive INTEGER NOT NULL DEFAULT 1,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisOrgUnits_Code ON HrisOrgUnits(Code) WHERE IsDeleted = 0;
CREATE INDEX IF NOT EXISTS IX_HrisOrgUnits_ParentId ON HrisOrgUnits(ParentId);
CREATE INDEX IF NOT EXISTS IX_HrisOrgUnits_HierarchyPath ON HrisOrgUnits(HierarchyPath);

CREATE TABLE IF NOT EXISTS HrisJobGrades (
    Id TEXT NOT NULL PRIMARY KEY,
    Code TEXT NOT NULL,
    Name TEXT NOT NULL,
    LevelRank INTEGER NOT NULL DEFAULT 1,
    MinSalary REAL NULL,
    MaxSalary REAL NULL,
    Description TEXT NULL,
    IsActive INTEGER NOT NULL DEFAULT 1,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisJobGrades_Code ON HrisJobGrades(Code) WHERE IsDeleted = 0;

CREATE TABLE IF NOT EXISTS HrisJobPositions (
    Id TEXT NOT NULL PRIMARY KEY,
    Code TEXT NOT NULL,
    Title TEXT NOT NULL,
    DefaultOrgUnitId TEXT NULL REFERENCES HrisOrgUnits(Id) ON DELETE RESTRICT,
    DefaultJobGradeId TEXT NULL REFERENCES HrisJobGrades(Id) ON DELETE RESTRICT,
    IsActive INTEGER NOT NULL DEFAULT 1,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisJobPositions_Code ON HrisJobPositions(Code) WHERE IsDeleted = 0;

CREATE TABLE IF NOT EXISTS HrisEmployees (
    Id TEXT NOT NULL PRIMARY KEY,
    EmployeeNumber TEXT NOT NULL,
    AttendanceDevicePin TEXT NULL,
    UserId TEXT NULL REFERENCES AppUsers(Id) ON DELETE RESTRICT,
    FullName TEXT NOT NULL,
    PreferredName TEXT NULL,
    Email TEXT NULL,
    Phone TEXT NULL,
    Gender TEXT NULL,
    DateOfBirth TEXT NULL,
    NationalId TEXT NULL,
    TaxId TEXT NULL,
    PtkpStatus TEXT NULL,
    BankName TEXT NULL,
    BankAccountNumber TEXT NULL,
    BankAccountHolder TEXT NULL,
    JoinDate TEXT NOT NULL,
    ResignDate TEXT NULL,
    EmploymentStatus TEXT NOT NULL DEFAULT 'Active',
    EmploymentType TEXT NOT NULL DEFAULT 'PKWTT',
    CustomAttributesJson TEXT NULL,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisEmployees_Number ON HrisEmployees(EmployeeNumber) WHERE IsDeleted = 0;
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisEmployees_DevicePin ON HrisEmployees(AttendanceDevicePin) WHERE AttendanceDevicePin IS NOT NULL AND IsDeleted = 0;
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisEmployees_UserId ON HrisEmployees(UserId) WHERE UserId IS NOT NULL AND IsDeleted = 0;
CREATE INDEX IF NOT EXISTS IX_HrisEmployees_Status ON HrisEmployees(EmploymentStatus);

CREATE TABLE IF NOT EXISTS HrisEmployeeAssignments (
    Id TEXT NOT NULL PRIMARY KEY,
    EmployeeId TEXT NOT NULL REFERENCES HrisEmployees(Id) ON DELETE CASCADE,
    EffectiveFrom TEXT NOT NULL,
    EffectiveTo TEXT NULL,
    ChangeReason TEXT NOT NULL DEFAULT 'Hire',
    LegalEntityId TEXT NOT NULL REFERENCES HrisLegalEntities(Id) ON DELETE RESTRICT,
    OrgUnitId TEXT NOT NULL REFERENCES HrisOrgUnits(Id) ON DELETE RESTRICT,
    WorkLocationId TEXT NOT NULL REFERENCES HrisWorkLocations(Id) ON DELETE RESTRICT,
    JobPositionId TEXT NOT NULL REFERENCES HrisJobPositions(Id) ON DELETE RESTRICT,
    JobGradeId TEXT NULL REFERENCES HrisJobGrades(Id) ON DELETE RESTRICT,
    DirectManagerEmployeeId TEXT NULL REFERENCES HrisEmployees(Id) ON DELETE RESTRICT,
    MatrixManagerEmployeeId TEXT NULL REFERENCES HrisEmployees(Id) ON DELETE RESTRICT,
    Notes TEXT NULL,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE INDEX IF NOT EXISTS IX_HrisEmpAssign_Employee_Effective ON HrisEmployeeAssignments(EmployeeId, EffectiveFrom DESC);
CREATE INDEX IF NOT EXISTS IX_HrisEmpAssign_OrgUnit ON HrisEmployeeAssignments(OrgUnitId);
CREATE INDEX IF NOT EXISTS IX_HrisEmpAssign_DirectMgr ON HrisEmployeeAssignments(DirectManagerEmployeeId);

CREATE TABLE IF NOT EXISTS HrisEmployeeContracts (
    Id TEXT NOT NULL PRIMARY KEY,
    EmployeeId TEXT NOT NULL REFERENCES HrisEmployees(Id) ON DELETE CASCADE,
    ContractNumber TEXT NOT NULL,
    ContractType TEXT NOT NULL DEFAULT 'PKWTT',
    StartDate TEXT NOT NULL,
    EndDate TEXT NULL,
    ProbationEndDate TEXT NULL,
    Status TEXT NOT NULL DEFAULT 'Active',
    Notes TEXT NULL,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE INDEX IF NOT EXISTS IX_HrisEmpContracts_Employee ON HrisEmployeeContracts(EmployeeId, StartDate DESC);
CREATE INDEX IF NOT EXISTS IX_HrisEmpContracts_EndDate ON HrisEmployeeContracts(EndDate);

CREATE TABLE IF NOT EXISTS HrisCustomFieldDefinitions (
    Id TEXT NOT NULL PRIMARY KEY,
    EntityType TEXT NOT NULL DEFAULT 'Employee',
    FieldKey TEXT NOT NULL,
    Label TEXT NOT NULL,
    SectionName TEXT NOT NULL DEFAULT 'Additional Information',
    DataType TEXT NOT NULL DEFAULT 'Text',
    OptionsJson TEXT NULL,
    IsRequired INTEGER NOT NULL DEFAULT 0,
    IsVisibleInList INTEGER NOT NULL DEFAULT 0,
    SortOrder INTEGER NOT NULL DEFAULT 10,
    IsActive INTEGER NOT NULL DEFAULT 1,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisCustomFields_Entity_Key ON HrisCustomFieldDefinitions(EntityType, FieldKey) WHERE IsDeleted = 0;

CREATE TABLE IF NOT EXISTS HrisApprovalDelegations (
    Id TEXT NOT NULL PRIMARY KEY,
    DelegatorUserId TEXT NOT NULL REFERENCES AppUsers(Id) ON DELETE RESTRICT,
    DelegateUserId TEXT NOT NULL REFERENCES AppUsers(Id) ON DELETE RESTRICT,
    StartDate TEXT NOT NULL,
    EndDate TEXT NOT NULL,
    MenuCode TEXT NULL,
    Reason TEXT NULL,
    IsActive INTEGER NOT NULL DEFAULT 1,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE INDEX IF NOT EXISTS IX_HrisDeleg_Delegate_Dates ON HrisApprovalDelegations(DelegateUserId, StartDate, EndDate);
CREATE INDEX IF NOT EXISTS IX_HrisDeleg_Delegator_Dates ON HrisApprovalDelegations(DelegatorUserId, StartDate, EndDate);
