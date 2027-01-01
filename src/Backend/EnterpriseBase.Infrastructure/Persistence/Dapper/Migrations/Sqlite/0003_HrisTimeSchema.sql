-- =============================================================================
-- HRIS Phase 2 Time, Roster, Hybrid Attendance, Leave Ledger & OT (SQLite)
-- =============================================================================

CREATE TABLE IF NOT EXISTS HrisShiftDefinitions (
    Id TEXT NOT NULL PRIMARY KEY,
    Code TEXT NOT NULL,
    Name TEXT NOT NULL,
    ShiftMode TEXT NOT NULL DEFAULT 'Fixed',
    StartTime TEXT NOT NULL,
    EndTime TEXT NOT NULL,
    IsCrossMidnight INTEGER NOT NULL DEFAULT 0,
    CoreStartTime TEXT NULL,
    CoreEndTime TEXT NULL,
    RequiredWorkMinutes INTEGER NOT NULL DEFAULT 480,
    BreakMinutes INTEGER NOT NULL DEFAULT 60,
    AutoDeductBreakAfterMinutes INTEGER NOT NULL DEFAULT 300,
    CheckInWindowBeforeMinutes INTEGER NOT NULL DEFAULT 180,
    CheckOutWindowAfterMinutes INTEGER NOT NULL DEFAULT 360,
    LateGraceMinutes INTEGER NOT NULL DEFAULT 10,
    EarlyLeaveGraceMinutes INTEGER NOT NULL DEFAULT 0,
    HalfDayThresholdMinutes INTEGER NOT NULL DEFAULT 240,
    IsNightShift INTEGER NOT NULL DEFAULT 0,
    ColorHex TEXT NOT NULL DEFAULT '#1E3A5F',
    IsActive INTEGER NOT NULL DEFAULT 1,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisShiftDefinitions_Code ON HrisShiftDefinitions(Code) WHERE IsDeleted = 0;

CREATE TABLE IF NOT EXISTS HrisOvertimePolicies (
    Id TEXT NOT NULL PRIMARY KEY,
    Code TEXT NOT NULL,
    Name TEXT NOT NULL,
    CalculationMode TEXT NOT NULL,
    TierRulesJson TEXT NOT NULL,
    DailyCapHours REAL NOT NULL DEFAULT 4,
    WeeklyCapHours REAL NOT NULL DEFAULT 18,
    MealAllowanceThresholdHours REAL NOT NULL DEFAULT 4,
    MinOvertimeMinutes INTEGER NOT NULL DEFAULT 30,
    RoundingMinutes INTEGER NOT NULL DEFAULT 15,
    AllowToilConversion INTEGER NOT NULL DEFAULT 1,
    ToilConversionRatio REAL NOT NULL DEFAULT 1.0,
    ToilExpiryDays INTEGER NOT NULL DEFAULT 90,
    RequireActualPunchMatch INTEGER NOT NULL DEFAULT 0,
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
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisOvertimePolicies_Code ON HrisOvertimePolicies(Code) WHERE IsDeleted = 0;

CREATE TABLE IF NOT EXISTS HrisWorkSchedules (
    Id TEXT NOT NULL PRIMARY KEY,
    Code TEXT NOT NULL,
    Name TEXT NOT NULL,
    WorkWeekType TEXT NOT NULL,
    CycleLengthDays INTEGER NOT NULL,
    ReferenceAnchorDate TEXT NOT NULL,
    OvertimePolicyId TEXT NULL REFERENCES HrisOvertimePolicies(Id) ON DELETE RESTRICT,
    IsActive INTEGER NOT NULL DEFAULT 1,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisWorkSchedules_Code ON HrisWorkSchedules(Code) WHERE IsDeleted = 0;

CREATE TABLE IF NOT EXISTS HrisWorkScheduleDays (
    Id TEXT NOT NULL PRIMARY KEY,
    WorkScheduleId TEXT NOT NULL REFERENCES HrisWorkSchedules(Id) ON DELETE CASCADE,
    DayIndex INTEGER NOT NULL,
    DayType TEXT NOT NULL,
    ShiftDefinitionId TEXT NULL REFERENCES HrisShiftDefinitions(Id) ON DELETE RESTRICT
);
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisWorkScheduleDays_Sched_Idx ON HrisWorkScheduleDays(WorkScheduleId, DayIndex);

CREATE TABLE IF NOT EXISTS HrisEmployeeSchedules (
    Id TEXT NOT NULL PRIMARY KEY,
    EmployeeId TEXT NOT NULL REFERENCES HrisEmployees(Id) ON DELETE CASCADE,
    WorkScheduleId TEXT NOT NULL REFERENCES HrisWorkSchedules(Id) ON DELETE RESTRICT,
    CycleOffsetDays INTEGER NOT NULL DEFAULT 0,
    EffectiveFrom TEXT NOT NULL,
    EffectiveTo TEXT NULL,
    Notes TEXT NULL,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE INDEX IF NOT EXISTS IX_HrisEmpSched_Emp_Eff ON HrisEmployeeSchedules(EmployeeId, EffectiveFrom DESC);

CREATE TABLE IF NOT EXISTS HrisShiftRosterOverrides (
    Id TEXT NOT NULL PRIMARY KEY,
    EmployeeId TEXT NOT NULL REFERENCES HrisEmployees(Id) ON DELETE CASCADE,
    WorkDate TEXT NOT NULL,
    DayType TEXT NOT NULL,
    ShiftDefinitionId TEXT NULL REFERENCES HrisShiftDefinitions(Id) ON DELETE RESTRICT,
    SourceType TEXT NOT NULL DEFAULT 'Manual',
    Reason TEXT NULL,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisRoster_Emp_Date ON HrisShiftRosterOverrides(EmployeeId, WorkDate) WHERE IsDeleted = 0;

CREATE TABLE IF NOT EXISTS HrisHolidays (
    Id TEXT NOT NULL PRIMARY KEY,
    HolidayDate TEXT NOT NULL,
    Name TEXT NOT NULL,
    HolidayType TEXT NOT NULL DEFAULT 'National',
    LegalEntityId TEXT NULL,
    WorkLocationId TEXT NULL,
    ReducesAnnualLeave INTEGER NOT NULL DEFAULT 0,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE INDEX IF NOT EXISTS IX_HrisHolidays_Date ON HrisHolidays(HolidayDate);

CREATE TABLE IF NOT EXISTS HrisAttendanceDevices (
    Id TEXT NOT NULL PRIMARY KEY,
    SerialNumber TEXT NOT NULL,
    Name TEXT NOT NULL,
    WorkLocationId TEXT NOT NULL REFERENCES HrisWorkLocations(Id) ON DELETE RESTRICT,
    VendorType TEXT NOT NULL,
    ApiKeyHash TEXT NOT NULL,
    ApiKeyPrefix TEXT NOT NULL,
    DebounceSeconds INTEGER NOT NULL DEFAULT 120,
    LastHeartbeatAtUtc TEXT NULL,
    LastSyncAtUtc TEXT NULL,
    IsActive INTEGER NOT NULL DEFAULT 1,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisAttendanceDevices_SN ON HrisAttendanceDevices(SerialNumber) WHERE IsDeleted = 0;

CREATE TABLE IF NOT EXISTS HrisAttendanceRawLogs (
    Id TEXT NOT NULL PRIMARY KEY,
    ClientEventId TEXT NOT NULL UNIQUE,
    EmployeeId TEXT NOT NULL REFERENCES HrisEmployees(Id) ON DELETE CASCADE,
    DeviceId TEXT NULL,
    DevicePin TEXT NULL,
    Source TEXT NOT NULL,
    PunchTimeUtc TEXT NOT NULL,
    TimeZone TEXT NOT NULL,
    PunchDirection TEXT NOT NULL,
    Latitude REAL NULL,
    Longitude REAL NULL,
    GpsAccuracyMeters REAL NULL,
    DistanceMeters REAL NULL,
    IsWithinGeofence INTEGER NULL,
    IsMockLocationSuspected INTEGER NOT NULL DEFAULT 0,
    LivenessScore REAL NULL,
    PhotoReferenceUrl TEXT NULL,
    IsOfflineSynced INTEGER NOT NULL DEFAULT 0,
    IngestedAtUtc TEXT NOT NULL,
    Notes TEXT NULL
);
CREATE INDEX IF NOT EXISTS IX_HrisRaw_Emp_PunchTime ON HrisAttendanceRawLogs(EmployeeId, PunchTimeUtc);

CREATE TABLE IF NOT EXISTS HrisAttendanceDailySummaries (
    Id TEXT NOT NULL PRIMARY KEY,
    EmployeeId TEXT NOT NULL REFERENCES HrisEmployees(Id) ON DELETE CASCADE,
    WorkDate TEXT NOT NULL,
    WorkScheduleId TEXT NULL,
    ShiftDefinitionId TEXT NULL,
    DayType TEXT NOT NULL,
    PlannedStartUtc TEXT NULL,
    PlannedEndUtc TEXT NULL,
    ActualCheckInUtc TEXT NULL,
    ActualCheckOutUtc TEXT NULL,
    CheckInRawLogId TEXT NULL,
    CheckOutRawLogId TEXT NULL,
    LateMinutes INTEGER NOT NULL DEFAULT 0,
    EarlyLeaveMinutes INTEGER NOT NULL DEFAULT 0,
    WorkedMinutes INTEGER NOT NULL DEFAULT 0,
    BreakMinutes INTEGER NOT NULL DEFAULT 0,
    ApprovedOvertimeMinutes INTEGER NOT NULL DEFAULT 0,
    OvertimeIndexUnits REAL NOT NULL DEFAULT 0,
    OvertimeMealAllowanceEligible INTEGER NOT NULL DEFAULT 0,
    ToilEarnedHours REAL NOT NULL DEFAULT 0,
    AttendanceStatus TEXT NOT NULL,
    AnomalyFlagsJson TEXT NULL,
    IsLockedForPayroll INTEGER NOT NULL DEFAULT 0,
    LockedAtUtc TEXT NULL,
    RecalculatedAtUtc TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisDaily_Emp_Date ON HrisAttendanceDailySummaries(EmployeeId, WorkDate);
CREATE INDEX IF NOT EXISTS IX_HrisDaily_Date_Status ON HrisAttendanceDailySummaries(WorkDate, AttendanceStatus);

CREATE TABLE IF NOT EXISTS HrisAttendanceDeltaAdjustments (
    Id TEXT NOT NULL PRIMARY KEY,
    EmployeeId TEXT NOT NULL REFERENCES HrisEmployees(Id) ON DELETE CASCADE,
    WorkDate TEXT NOT NULL,
    DeltaWorkedMinutes INTEGER NOT NULL,
    DeltaLateMinutes INTEGER NOT NULL,
    DeltaOvertimeIndexUnits REAL NOT NULL,
    DeltaToilEarnedHours REAL NOT NULL,
    PreviousStatus TEXT NOT NULL,
    NewStatus TEXT NOT NULL,
    Reason TEXT NOT NULL,
    AppliedToPayrollRunId TEXT NULL,
    CreatedAtUtc TEXT NOT NULL,
    CreatedBy TEXT NULL
);
CREATE INDEX IF NOT EXISTS IX_HrisDelta_Emp_Date ON HrisAttendanceDeltaAdjustments(EmployeeId, WorkDate);

CREATE TABLE IF NOT EXISTS HrisAttendanceCorrections (
    Id TEXT NOT NULL PRIMARY KEY,
    DocumentNumber TEXT NOT NULL UNIQUE,
    EmployeeId TEXT NOT NULL REFERENCES HrisEmployees(Id) ON DELETE CASCADE,
    WorkDate TEXT NOT NULL,
    RequestedCheckInUtc TEXT NULL,
    RequestedCheckOutUtc TEXT NULL,
    Reason TEXT NOT NULL,
    EvidenceUrl TEXT NULL,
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

CREATE TABLE IF NOT EXISTS HrisLeaveTypes (
    Id TEXT NOT NULL PRIMARY KEY,
    Code TEXT NOT NULL,
    Name TEXT NOT NULL,
    IsPaid INTEGER NOT NULL DEFAULT 1,
    DeductsBalance INTEGER NOT NULL DEFAULT 1,
    AllowHalfDay INTEGER NOT NULL DEFAULT 1,
    RequiresAttachment INTEGER NOT NULL DEFAULT 0,
    AttachmentRequiredAfterDays INTEGER NULL,
    IncludeRestDaysInCount INTEGER NOT NULL DEFAULT 0,
    MaxConsecutiveDays INTEGER NULL,
    ColorHex TEXT NOT NULL DEFAULT '#0369A1',
    IsActive INTEGER NOT NULL DEFAULT 1,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisLeaveTypes_Code ON HrisLeaveTypes(Code) WHERE IsDeleted = 0;

CREATE TABLE IF NOT EXISTS HrisLeavePolicies (
    Id TEXT NOT NULL PRIMARY KEY,
    LeaveTypeId TEXT NOT NULL REFERENCES HrisLeaveTypes(Id) ON DELETE CASCADE,
    Code TEXT NOT NULL,
    Name TEXT NOT NULL,
    AccrualMethod TEXT NOT NULL,
    EntitlementDaysPerYear REAL NOT NULL DEFAULT 12,
    MinTenureMonths INTEGER NOT NULL DEFAULT 0,
    MaxCarryOverDays REAL NOT NULL DEFAULT 5,
    CarryOverExpiryMonths INTEGER NOT NULL DEFAULT 3,
    AllowNegativeBalance INTEGER NOT NULL DEFAULT 0,
    MaxNegativeDays REAL NOT NULL DEFAULT 0,
    BlackoutDatesJson TEXT NULL,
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
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisLeavePolicies_Code ON HrisLeavePolicies(Code) WHERE IsDeleted = 0;

CREATE TABLE IF NOT EXISTS HrisLeaveLedgerEntries (
    Id TEXT NOT NULL PRIMARY KEY,
    EmployeeId TEXT NOT NULL REFERENCES HrisEmployees(Id) ON DELETE CASCADE,
    LeaveTypeId TEXT NOT NULL REFERENCES HrisLeaveTypes(Id) ON DELETE RESTRICT,
    TransactionType TEXT NOT NULL,
    DaysDelta REAL NOT NULL,
    EffectiveDate TEXT NOT NULL,
    ExpiryDate TEXT NULL,
    ReferenceKey TEXT NOT NULL UNIQUE,
    ReferenceEntity TEXT NULL,
    ReferenceId TEXT NULL,
    Notes TEXT NULL,
    CreatedAtUtc TEXT NOT NULL,
    CreatedBy TEXT NULL
);
CREATE INDEX IF NOT EXISTS IX_HrisLedger_Emp_Type ON HrisLeaveLedgerEntries(EmployeeId, LeaveTypeId);

CREATE TABLE IF NOT EXISTS HrisLeaveRequests (
    Id TEXT NOT NULL PRIMARY KEY,
    DocumentNumber TEXT NOT NULL UNIQUE,
    EmployeeId TEXT NOT NULL REFERENCES HrisEmployees(Id) ON DELETE CASCADE,
    LeaveTypeId TEXT NOT NULL REFERENCES HrisLeaveTypes(Id) ON DELETE RESTRICT,
    StartDate TEXT NOT NULL,
    EndDate TEXT NOT NULL,
    IsHalfDay INTEGER NOT NULL DEFAULT 0,
    HalfDaySession TEXT NULL,
    TotalDays REAL NOT NULL,
    Reason TEXT NOT NULL,
    AttachmentUrl TEXT NULL,
    DelegateEmployeeId TEXT NULL,
    CreatedDelegationId TEXT NULL,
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
CREATE INDEX IF NOT EXISTS IX_HrisLr_Emp_Dates ON HrisLeaveRequests(EmployeeId, StartDate, EndDate);

CREATE TABLE IF NOT EXISTS HrisOvertimeRequests (
    Id TEXT NOT NULL PRIMARY KEY,
    DocumentNumber TEXT NOT NULL UNIQUE,
    EmployeeId TEXT NOT NULL REFERENCES HrisEmployees(Id) ON DELETE CASCADE,
    OvertimePolicyId TEXT NOT NULL REFERENCES HrisOvertimePolicies(Id) ON DELETE RESTRICT,
    WorkDate TEXT NOT NULL,
    StartTimeUtc TEXT NOT NULL,
    EndTimeUtc TEXT NOT NULL,
    PlannedMinutes INTEGER NOT NULL,
    ActualMatchedMinutes INTEGER NOT NULL DEFAULT 0,
    ApprovedMinutes INTEGER NOT NULL DEFAULT 0,
    DayType TEXT NOT NULL,
    CalculatedIndexUnits REAL NOT NULL DEFAULT 0,
    CompensationMode TEXT NOT NULL DEFAULT 'CashPayroll',
    ToilHoursCredited REAL NOT NULL DEFAULT 0,
    MealAllowanceEligible INTEGER NOT NULL DEFAULT 0,
    ExceedsRegulatoryCap INTEGER NOT NULL DEFAULT 0,
    CapWarningMessage TEXT NULL,
    Reason TEXT NOT NULL,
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
CREATE INDEX IF NOT EXISTS IX_HrisOt_Emp_Date ON HrisOvertimeRequests(EmployeeId, WorkDate);
