-- =============================================================================
-- HRIS Phase 3 Hardening (SQL Server)
-- Adds exact TaxableGross snapshot for PMK 168/2023 YTD/multi-run aggregation
-- and installment audit tracking for recurring adjustments.
-- =============================================================================

IF COL_LENGTH(N'dbo.HrisPayrollRunItems', N'TaxableGross') IS NULL
BEGIN
    ALTER TABLE dbo.HrisPayrollRunItems
        ADD TaxableGross DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisPayItem_TaxGross DEFAULT 0;
END;

IF OBJECT_ID(N'dbo.HrisPayrollRecurringConsumptions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisPayrollRecurringConsumptions (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisPayRecCons PRIMARY KEY,
        PayrollRunId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisRecCons_Run REFERENCES dbo.HrisPayrollRuns(Id) ON DELETE CASCADE,
        RecurringAdjustmentId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisRecCons_Adj REFERENCES dbo.HrisEmployeeRecurringAdjustments(Id) ON DELETE CASCADE,
        ConsumedAtUtc DATETIME2 NOT NULL CONSTRAINT DF_HrisRecCons_At DEFAULT SYSUTCDATETIME()
    );
    CREATE UNIQUE INDEX IX_HrisRecCons_Run_Adj ON dbo.HrisPayrollRecurringConsumptions(PayrollRunId, RecurringAdjustmentId);
END;
