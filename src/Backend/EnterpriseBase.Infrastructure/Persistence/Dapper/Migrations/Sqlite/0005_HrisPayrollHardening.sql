-- =============================================================================
-- HRIS Phase 3 Hardening (SQLite)
-- =============================================================================

ALTER TABLE HrisPayrollRunItems ADD COLUMN TaxableGross NUMERIC NOT NULL DEFAULT 0;

CREATE TABLE IF NOT EXISTS HrisPayrollRecurringConsumptions (
    Id TEXT NOT NULL PRIMARY KEY,
    PayrollRunId TEXT NOT NULL REFERENCES HrisPayrollRuns(Id) ON DELETE CASCADE,
    RecurringAdjustmentId TEXT NOT NULL REFERENCES HrisEmployeeRecurringAdjustments(Id) ON DELETE CASCADE,
    ConsumedAtUtc TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisRecCons_Run_Adj ON HrisPayrollRecurringConsumptions(PayrollRunId, RecurringAdjustmentId);
