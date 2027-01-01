-- =============================================================================
-- HRIS Phase 2 Time, Roster, Hybrid Attendance, Leave Ledger & OT (SQL Server)
-- =============================================================================

-- 1. HrisShiftDefinitions
IF OBJECT_ID(N'dbo.HrisShiftDefinitions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisShiftDefinitions (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisShiftDefinitions PRIMARY KEY,
        Code NVARCHAR(60) NOT NULL,
        Name NVARCHAR(150) NOT NULL,
        ShiftMode NVARCHAR(30) NOT NULL CONSTRAINT DF_HrisShift_Mode DEFAULT N'Fixed',
        StartTime NVARCHAR(10) NOT NULL,
        EndTime NVARCHAR(10) NOT NULL,
        IsCrossMidnight BIT NOT NULL CONSTRAINT DF_HrisShift_Cross DEFAULT 0,
        CoreStartTime NVARCHAR(10) NULL,
        CoreEndTime NVARCHAR(10) NULL,
        RequiredWorkMinutes INT NOT NULL CONSTRAINT DF_HrisShift_ReqMin DEFAULT 480,
        BreakMinutes INT NOT NULL CONSTRAINT DF_HrisShift_Break DEFAULT 60,
        AutoDeductBreakAfterMinutes INT NOT NULL CONSTRAINT DF_HrisShift_AutoBreak DEFAULT 300,
        CheckInWindowBeforeMinutes INT NOT NULL CONSTRAINT DF_HrisShift_InWin DEFAULT 180,
        CheckOutWindowAfterMinutes INT NOT NULL CONSTRAINT DF_HrisShift_OutWin DEFAULT 360,
        LateGraceMinutes INT NOT NULL CONSTRAINT DF_HrisShift_LateGrace DEFAULT 10,
        EarlyLeaveGraceMinutes INT NOT NULL CONSTRAINT DF_HrisShift_EarlyGrace DEFAULT 0,
        HalfDayThresholdMinutes INT NOT NULL CONSTRAINT DF_HrisShift_HalfDay DEFAULT 240,
        IsNightShift BIT NOT NULL CONSTRAINT DF_HrisShift_Night DEFAULT 0,
        ColorHex NVARCHAR(20) NOT NULL CONSTRAINT DF_HrisShift_Color DEFAULT N'#1E3A5F',
        IsActive BIT NOT NULL CONSTRAINT DF_HrisShift_Active DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisShift_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisShift_Deleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_HrisShiftDefinitions_Code ON dbo.HrisShiftDefinitions(Code) WHERE IsDeleted = 0;
END;

-- 2. HrisOvertimePolicies
IF OBJECT_ID(N'dbo.HrisOvertimePolicies', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisOvertimePolicies (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisOvertimePolicies PRIMARY KEY,
        Code NVARCHAR(60) NOT NULL,
        Name NVARCHAR(150) NOT NULL,
        CalculationMode NVARCHAR(40) NOT NULL,
        TierRulesJson NVARCHAR(MAX) NOT NULL,
        DailyCapHours DECIMAL(6, 2) NOT NULL CONSTRAINT DF_HrisOtPol_Daily DEFAULT 4,
        WeeklyCapHours DECIMAL(6, 2) NOT NULL CONSTRAINT DF_HrisOtPol_Weekly DEFAULT 18,
        MealAllowanceThresholdHours DECIMAL(6, 2) NOT NULL CONSTRAINT DF_HrisOtPol_Meal DEFAULT 4,
        MinOvertimeMinutes INT NOT NULL CONSTRAINT DF_HrisOtPol_Min DEFAULT 30,
        RoundingMinutes INT NOT NULL CONSTRAINT DF_HrisOtPol_Round DEFAULT 15,
        AllowToilConversion BIT NOT NULL CONSTRAINT DF_HrisOtPol_Toil DEFAULT 1,
        ToilConversionRatio DECIMAL(6, 2) NOT NULL CONSTRAINT DF_HrisOtPol_Ratio DEFAULT 1.0,
        ToilExpiryDays INT NOT NULL CONSTRAINT DF_HrisOtPol_Expiry DEFAULT 90,
        RequireActualPunchMatch BIT NOT NULL CONSTRAINT DF_HrisOtPol_Match DEFAULT 0,
        IsDefault BIT NOT NULL CONSTRAINT DF_HrisOtPol_Default DEFAULT 0,
        IsActive BIT NOT NULL CONSTRAINT DF_HrisOtPol_Active DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisOtPol_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisOtPol_Deleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_HrisOvertimePolicies_Code ON dbo.HrisOvertimePolicies(Code) WHERE IsDeleted = 0;
END;

-- 3. HrisWorkSchedules
IF OBJECT_ID(N'dbo.HrisWorkSchedules', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisWorkSchedules (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisWorkSchedules PRIMARY KEY,
        Code NVARCHAR(60) NOT NULL,
        Name NVARCHAR(150) NOT NULL,
        WorkWeekType NVARCHAR(30) NOT NULL,
        CycleLengthDays INT NOT NULL,
        ReferenceAnchorDate DATE NOT NULL,
        OvertimePolicyId UNIQUEIDENTIFIER NULL CONSTRAINT FK_HrisWorkSched_OtPol REFERENCES dbo.HrisOvertimePolicies(Id) ON DELETE NO ACTION,
        IsActive BIT NOT NULL CONSTRAINT DF_HrisWorkSched_Active DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisWorkSched_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisWorkSched_Deleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_HrisWorkSchedules_Code ON dbo.HrisWorkSchedules(Code) WHERE IsDeleted = 0;
END;

-- 4. HrisWorkScheduleDays
IF OBJECT_ID(N'dbo.HrisWorkScheduleDays', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisWorkScheduleDays (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisWorkScheduleDays PRIMARY KEY,
        WorkScheduleId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisSchedDay_Sched REFERENCES dbo.HrisWorkSchedules(Id) ON DELETE CASCADE,
        DayIndex INT NOT NULL,
        DayType NVARCHAR(30) NOT NULL,
        ShiftDefinitionId UNIQUEIDENTIFIER NULL CONSTRAINT FK_HrisSchedDay_Shift REFERENCES dbo.HrisShiftDefinitions(Id) ON DELETE NO ACTION
    );
    CREATE UNIQUE INDEX IX_HrisWorkScheduleDays_Sched_Idx ON dbo.HrisWorkScheduleDays(WorkScheduleId, DayIndex);
END;

-- 5. HrisEmployeeSchedules (Effective-Dated)
IF OBJECT_ID(N'dbo.HrisEmployeeSchedules', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisEmployeeSchedules (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisEmployeeSchedules PRIMARY KEY,
        EmployeeId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisEmpSched_Emp REFERENCES dbo.HrisEmployees(Id) ON DELETE CASCADE,
        WorkScheduleId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisEmpSched_Sched REFERENCES dbo.HrisWorkSchedules(Id) ON DELETE NO ACTION,
        CycleOffsetDays INT NOT NULL CONSTRAINT DF_HrisEmpSched_Offset DEFAULT 0,
        EffectiveFrom DATE NOT NULL,
        EffectiveTo DATE NULL,
        Notes NVARCHAR(400) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisEmpSched_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisEmpSched_Deleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE INDEX IX_HrisEmpSched_Emp_Eff ON dbo.HrisEmployeeSchedules(EmployeeId, EffectiveFrom DESC);
END;

-- 6. HrisShiftRosterOverrides
IF OBJECT_ID(N'dbo.HrisShiftRosterOverrides', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisShiftRosterOverrides (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisShiftRosterOverrides PRIMARY KEY,
        EmployeeId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisRoster_Emp REFERENCES dbo.HrisEmployees(Id) ON DELETE CASCADE,
        WorkDate DATE NOT NULL,
        DayType NVARCHAR(30) NOT NULL,
        ShiftDefinitionId UNIQUEIDENTIFIER NULL CONSTRAINT FK_HrisRoster_Shift REFERENCES dbo.HrisShiftDefinitions(Id) ON DELETE NO ACTION,
        SourceType NVARCHAR(30) NOT NULL CONSTRAINT DF_HrisRoster_Src DEFAULT N'Manual',
        Reason NVARCHAR(400) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisRoster_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisRoster_Deleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_HrisRoster_Emp_Date ON dbo.HrisShiftRosterOverrides(EmployeeId, WorkDate) WHERE IsDeleted = 0;
END;

-- 7. HrisHolidays
IF OBJECT_ID(N'dbo.HrisHolidays', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisHolidays (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisHolidays PRIMARY KEY,
        HolidayDate DATE NOT NULL,
        Name NVARCHAR(200) NOT NULL,
        HolidayType NVARCHAR(30) NOT NULL CONSTRAINT DF_HrisHol_Type DEFAULT N'National',
        LegalEntityId UNIQUEIDENTIFIER NULL,
        WorkLocationId UNIQUEIDENTIFIER NULL,
        ReducesAnnualLeave BIT NOT NULL CONSTRAINT DF_HrisHol_Reduces DEFAULT 0,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisHol_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisHol_Deleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE INDEX IX_HrisHolidays_Date ON dbo.HrisHolidays(HolidayDate);
END;

-- 8. HrisAttendanceDevices
IF OBJECT_ID(N'dbo.HrisAttendanceDevices', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisAttendanceDevices (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisAttendanceDevices PRIMARY KEY,
        SerialNumber NVARCHAR(100) NOT NULL,
        Name NVARCHAR(180) NOT NULL,
        WorkLocationId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisDev_Loc REFERENCES dbo.HrisWorkLocations(Id) ON DELETE NO ACTION,
        VendorType NVARCHAR(40) NOT NULL,
        ApiKeyHash NVARCHAR(128) NOT NULL,
        ApiKeyPrefix NVARCHAR(24) NOT NULL,
        DebounceSeconds INT NOT NULL CONSTRAINT DF_HrisDev_Debounce DEFAULT 120,
        LastHeartbeatAtUtc DATETIME2 NULL,
        LastSyncAtUtc DATETIME2 NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_HrisDev_Active DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisDev_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisDev_Deleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_HrisAttendanceDevices_SN ON dbo.HrisAttendanceDevices(SerialNumber) WHERE IsDeleted = 0;
END;

-- 9. HrisAttendanceRawLogs (Append-Only Immutable)
IF OBJECT_ID(N'dbo.HrisAttendanceRawLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisAttendanceRawLogs (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisAttendanceRawLogs PRIMARY KEY,
        ClientEventId NVARCHAR(120) NOT NULL,
        EmployeeId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisRaw_Emp REFERENCES dbo.HrisEmployees(Id) ON DELETE CASCADE,
        DeviceId UNIQUEIDENTIFIER NULL,
        DevicePin NVARCHAR(60) NULL,
        Source NVARCHAR(40) NOT NULL,
        PunchTimeUtc DATETIME2 NOT NULL,
        TimeZone NVARCHAR(80) NOT NULL,
        PunchDirection NVARCHAR(10) NOT NULL,
        Latitude DECIMAL(9, 6) NULL,
        Longitude DECIMAL(9, 6) NULL,
        GpsAccuracyMeters DECIMAL(9, 2) NULL,
        DistanceMeters DECIMAL(12, 2) NULL,
        IsWithinGeofence BIT NULL,
        IsMockLocationSuspected BIT NOT NULL CONSTRAINT DF_HrisRaw_Mock DEFAULT 0,
        LivenessScore DECIMAL(5, 2) NULL,
        PhotoReferenceUrl NVARCHAR(500) NULL,
        IsOfflineSynced BIT NOT NULL CONSTRAINT DF_HrisRaw_Offline DEFAULT 0,
        IngestedAtUtc DATETIME2 NOT NULL CONSTRAINT DF_HrisRaw_Ingested DEFAULT SYSUTCDATETIME(),
        Notes NVARCHAR(400) NULL
    );
    CREATE UNIQUE INDEX IX_HrisRaw_ClientEventId ON dbo.HrisAttendanceRawLogs(ClientEventId);
    CREATE INDEX IX_HrisRaw_Emp_PunchTime ON dbo.HrisAttendanceRawLogs(EmployeeId, PunchTimeUtc);
END;

-- 10. HrisAttendanceDailySummaries
IF OBJECT_ID(N'dbo.HrisAttendanceDailySummaries', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisAttendanceDailySummaries (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisAttendanceDailySummaries PRIMARY KEY,
        EmployeeId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisDaily_Emp REFERENCES dbo.HrisEmployees(Id) ON DELETE CASCADE,
        WorkDate DATE NOT NULL,
        WorkScheduleId UNIQUEIDENTIFIER NULL,
        ShiftDefinitionId UNIQUEIDENTIFIER NULL,
        DayType NVARCHAR(30) NOT NULL,
        PlannedStartUtc DATETIME2 NULL,
        PlannedEndUtc DATETIME2 NULL,
        ActualCheckInUtc DATETIME2 NULL,
        ActualCheckOutUtc DATETIME2 NULL,
        CheckInRawLogId UNIQUEIDENTIFIER NULL,
        CheckOutRawLogId UNIQUEIDENTIFIER NULL,
        LateMinutes INT NOT NULL CONSTRAINT DF_HrisDaily_Late DEFAULT 0,
        EarlyLeaveMinutes INT NOT NULL CONSTRAINT DF_HrisDaily_Early DEFAULT 0,
        WorkedMinutes INT NOT NULL CONSTRAINT DF_HrisDaily_Worked DEFAULT 0,
        BreakMinutes INT NOT NULL CONSTRAINT DF_HrisDaily_Break DEFAULT 0,
        ApprovedOvertimeMinutes INT NOT NULL CONSTRAINT DF_HrisDaily_OtMin DEFAULT 0,
        OvertimeIndexUnits DECIMAL(10, 2) NOT NULL CONSTRAINT DF_HrisDaily_OtIdx DEFAULT 0,
        OvertimeMealAllowanceEligible BIT NOT NULL CONSTRAINT DF_HrisDaily_Meal DEFAULT 0,
        ToilEarnedHours DECIMAL(8, 2) NOT NULL CONSTRAINT DF_HrisDaily_Toil DEFAULT 0,
        AttendanceStatus NVARCHAR(40) NOT NULL,
        AnomalyFlagsJson NVARCHAR(1000) NULL,
        IsLockedForPayroll BIT NOT NULL CONSTRAINT DF_HrisDaily_Locked DEFAULT 0,
        LockedAtUtc DATETIME2 NULL,
        RecalculatedAtUtc DATETIME2 NOT NULL CONSTRAINT DF_HrisDaily_Recalc DEFAULT SYSUTCDATETIME()
    );
    CREATE UNIQUE INDEX IX_HrisDaily_Emp_Date ON dbo.HrisAttendanceDailySummaries(EmployeeId, WorkDate);
    CREATE INDEX IX_HrisDaily_Date_Status ON dbo.HrisAttendanceDailySummaries(WorkDate, AttendanceStatus);
END;

-- 11. HrisAttendanceDeltaAdjustments
IF OBJECT_ID(N'dbo.HrisAttendanceDeltaAdjustments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisAttendanceDeltaAdjustments (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisAttendanceDeltaAdjustments PRIMARY KEY,
        EmployeeId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisDelta_Emp REFERENCES dbo.HrisEmployees(Id) ON DELETE CASCADE,
        WorkDate DATE NOT NULL,
        DeltaWorkedMinutes INT NOT NULL,
        DeltaLateMinutes INT NOT NULL,
        DeltaOvertimeIndexUnits DECIMAL(10, 2) NOT NULL,
        DeltaToilEarnedHours DECIMAL(8, 2) NOT NULL,
        PreviousStatus NVARCHAR(40) NOT NULL,
        NewStatus NVARCHAR(40) NOT NULL,
        Reason NVARCHAR(500) NOT NULL,
        AppliedToPayrollRunId UNIQUEIDENTIFIER NULL,
        CreatedAtUtc DATETIME2 NOT NULL CONSTRAINT DF_HrisDelta_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL
    );
    CREATE INDEX IX_HrisDelta_Emp_Date ON dbo.HrisAttendanceDeltaAdjustments(EmployeeId, WorkDate);
END;

-- 12. HrisAttendanceCorrections (ApprovableEntity)
IF OBJECT_ID(N'dbo.HrisAttendanceCorrections', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisAttendanceCorrections (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisAttendanceCorrections PRIMARY KEY,
        DocumentNumber NVARCHAR(80) NOT NULL,
        EmployeeId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisCorr_Emp REFERENCES dbo.HrisEmployees(Id) ON DELETE CASCADE,
        WorkDate DATE NOT NULL,
        RequestedCheckInUtc DATETIME2 NULL,
        RequestedCheckOutUtc DATETIME2 NULL,
        Reason NVARCHAR(500) NOT NULL,
        EvidenceUrl NVARCHAR(500) NULL,
        ApprovalStatus INT NOT NULL CONSTRAINT DF_HrisCorr_Status DEFAULT 0,
        CurrentStepOrder INT NOT NULL CONSTRAINT DF_HrisCorr_Step DEFAULT 0,
        TotalSteps INT NOT NULL CONSTRAINT DF_HrisCorr_Total DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt DATETIME2 NULL,
        SubmittedBy NVARCHAR(150) NULL,
        FinalizedAt DATETIME2 NULL,
        FinalizedBy NVARCHAR(150) NULL,
        StatusRemarks NVARCHAR(1000) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisCorr_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisCorr_Deleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_HrisCorr_DocNo ON dbo.HrisAttendanceCorrections(DocumentNumber);
END;

-- 13. HrisLeaveTypes
IF OBJECT_ID(N'dbo.HrisLeaveTypes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisLeaveTypes (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisLeaveTypes PRIMARY KEY,
        Code NVARCHAR(60) NOT NULL,
        Name NVARCHAR(150) NOT NULL,
        IsPaid BIT NOT NULL CONSTRAINT DF_HrisLt_Paid DEFAULT 1,
        DeductsBalance BIT NOT NULL CONSTRAINT DF_HrisLt_Deduct DEFAULT 1,
        AllowHalfDay BIT NOT NULL CONSTRAINT DF_HrisLt_Half DEFAULT 1,
        RequiresAttachment BIT NOT NULL CONSTRAINT DF_HrisLt_Attach DEFAULT 0,
        AttachmentRequiredAfterDays INT NULL,
        IncludeRestDaysInCount BIT NOT NULL CONSTRAINT DF_HrisLt_Sandwich DEFAULT 0,
        MaxConsecutiveDays INT NULL,
        ColorHex NVARCHAR(20) NOT NULL CONSTRAINT DF_HrisLt_Color DEFAULT N'#0369A1',
        IsActive BIT NOT NULL CONSTRAINT DF_HrisLt_Active DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisLt_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisLt_Deleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_HrisLeaveTypes_Code ON dbo.HrisLeaveTypes(Code) WHERE IsDeleted = 0;
END;

-- 14. HrisLeavePolicies
IF OBJECT_ID(N'dbo.HrisLeavePolicies', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisLeavePolicies (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisLeavePolicies PRIMARY KEY,
        LeaveTypeId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisLp_Type REFERENCES dbo.HrisLeaveTypes(Id) ON DELETE CASCADE,
        Code NVARCHAR(60) NOT NULL,
        Name NVARCHAR(150) NOT NULL,
        AccrualMethod NVARCHAR(30) NOT NULL,
        EntitlementDaysPerYear DECIMAL(6, 2) NOT NULL CONSTRAINT DF_HrisLp_Ent DEFAULT 12,
        MinTenureMonths INT NOT NULL CONSTRAINT DF_HrisLp_Tenure DEFAULT 0,
        MaxCarryOverDays DECIMAL(6, 2) NOT NULL CONSTRAINT DF_HrisLp_Carry DEFAULT 5,
        CarryOverExpiryMonths INT NOT NULL CONSTRAINT DF_HrisLp_CarryExp DEFAULT 3,
        AllowNegativeBalance BIT NOT NULL CONSTRAINT DF_HrisLp_Neg DEFAULT 0,
        MaxNegativeDays DECIMAL(6, 2) NOT NULL CONSTRAINT DF_HrisLp_MaxNeg DEFAULT 0,
        BlackoutDatesJson NVARCHAR(MAX) NULL,
        IsDefault BIT NOT NULL CONSTRAINT DF_HrisLp_Def DEFAULT 0,
        IsActive BIT NOT NULL CONSTRAINT DF_HrisLp_Active DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisLp_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisLp_Deleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_HrisLeavePolicies_Code ON dbo.HrisLeavePolicies(Code) WHERE IsDeleted = 0;
END;

-- 15. HrisLeaveLedgerEntries (Double-Entry Immutable)
IF OBJECT_ID(N'dbo.HrisLeaveLedgerEntries', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisLeaveLedgerEntries (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisLeaveLedgerEntries PRIMARY KEY,
        EmployeeId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisLed_Emp REFERENCES dbo.HrisEmployees(Id) ON DELETE CASCADE,
        LeaveTypeId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisLed_Type REFERENCES dbo.HrisLeaveTypes(Id) ON DELETE NO ACTION,
        TransactionType NVARCHAR(40) NOT NULL,
        DaysDelta DECIMAL(8, 2) NOT NULL,
        EffectiveDate DATE NOT NULL,
        ExpiryDate DATE NULL,
        ReferenceKey NVARCHAR(180) NOT NULL,
        ReferenceEntity NVARCHAR(100) NULL,
        ReferenceId UNIQUEIDENTIFIER NULL,
        Notes NVARCHAR(400) NULL,
        CreatedAtUtc DATETIME2 NOT NULL CONSTRAINT DF_HrisLed_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_HrisLedger_RefKey ON dbo.HrisLeaveLedgerEntries(ReferenceKey);
    CREATE INDEX IX_HrisLedger_Emp_Type ON dbo.HrisLeaveLedgerEntries(EmployeeId, LeaveTypeId);
END;

-- 16. HrisLeaveRequests (ApprovableEntity)
IF OBJECT_ID(N'dbo.HrisLeaveRequests', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisLeaveRequests (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisLeaveRequests PRIMARY KEY,
        DocumentNumber NVARCHAR(80) NOT NULL,
        EmployeeId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisLr_Emp REFERENCES dbo.HrisEmployees(Id) ON DELETE CASCADE,
        LeaveTypeId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisLr_Type REFERENCES dbo.HrisLeaveTypes(Id) ON DELETE NO ACTION,
        StartDate DATE NOT NULL,
        EndDate DATE NOT NULL,
        IsHalfDay BIT NOT NULL CONSTRAINT DF_HrisLr_Half DEFAULT 0,
        HalfDaySession NVARCHAR(10) NULL,
        TotalDays DECIMAL(6, 2) NOT NULL,
        Reason NVARCHAR(500) NOT NULL,
        AttachmentUrl NVARCHAR(500) NULL,
        DelegateEmployeeId UNIQUEIDENTIFIER NULL,
        CreatedDelegationId UNIQUEIDENTIFIER NULL,
        ApprovalStatus INT NOT NULL CONSTRAINT DF_HrisLr_Status DEFAULT 0,
        CurrentStepOrder INT NOT NULL CONSTRAINT DF_HrisLr_Step DEFAULT 0,
        TotalSteps INT NOT NULL CONSTRAINT DF_HrisLr_Total DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt DATETIME2 NULL,
        SubmittedBy NVARCHAR(150) NULL,
        FinalizedAt DATETIME2 NULL,
        FinalizedBy NVARCHAR(150) NULL,
        StatusRemarks NVARCHAR(1000) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisLr_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisLr_Deleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_HrisLr_DocNo ON dbo.HrisLeaveRequests(DocumentNumber);
    CREATE INDEX IX_HrisLr_Emp_Dates ON dbo.HrisLeaveRequests(EmployeeId, StartDate, EndDate);
END;

-- 17. HrisOvertimeRequests (ApprovableEntity)
IF OBJECT_ID(N'dbo.HrisOvertimeRequests', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisOvertimeRequests (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisOvertimeRequests PRIMARY KEY,
        DocumentNumber NVARCHAR(80) NOT NULL,
        EmployeeId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisOt_Emp REFERENCES dbo.HrisEmployees(Id) ON DELETE CASCADE,
        OvertimePolicyId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisOt_Pol REFERENCES dbo.HrisOvertimePolicies(Id) ON DELETE NO ACTION,
        WorkDate DATE NOT NULL,
        StartTimeUtc DATETIME2 NOT NULL,
        EndTimeUtc DATETIME2 NOT NULL,
        PlannedMinutes INT NOT NULL,
        ActualMatchedMinutes INT NOT NULL CONSTRAINT DF_HrisOt_Actual DEFAULT 0,
        ApprovedMinutes INT NOT NULL CONSTRAINT DF_HrisOt_Appr DEFAULT 0,
        DayType NVARCHAR(30) NOT NULL,
        CalculatedIndexUnits DECIMAL(10, 2) NOT NULL CONSTRAINT DF_HrisOt_Idx DEFAULT 0,
        CompensationMode NVARCHAR(30) NOT NULL CONSTRAINT DF_HrisOt_Mode DEFAULT N'CashPayroll',
        ToilHoursCredited DECIMAL(8, 2) NOT NULL CONSTRAINT DF_HrisOt_Toil DEFAULT 0,
        MealAllowanceEligible BIT NOT NULL CONSTRAINT DF_HrisOt_Meal DEFAULT 0,
        ExceedsRegulatoryCap BIT NOT NULL CONSTRAINT DF_HrisOt_Cap DEFAULT 0,
        CapWarningMessage NVARCHAR(400) NULL,
        Reason NVARCHAR(500) NOT NULL,
        ApprovalStatus INT NOT NULL CONSTRAINT DF_HrisOt_Status DEFAULT 0,
        CurrentStepOrder INT NOT NULL CONSTRAINT DF_HrisOt_Step DEFAULT 0,
        TotalSteps INT NOT NULL CONSTRAINT DF_HrisOt_Total DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt DATETIME2 NULL,
        SubmittedBy NVARCHAR(150) NULL,
        FinalizedAt DATETIME2 NULL,
        FinalizedBy NVARCHAR(150) NULL,
        StatusRemarks NVARCHAR(1000) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisOt_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisOt_Deleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_HrisOt_DocNo ON dbo.HrisOvertimeRequests(DocumentNumber);
    CREATE INDEX IX_HrisOt_Emp_Date ON dbo.HrisOvertimeRequests(EmployeeId, WorkDate);
END;
