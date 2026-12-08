-- =============================================================================
-- Migration 0003: Sync MI_DocumentSequences with any pre-seeded records
-- Ensures DapperDocumentSequenceService never collides with seeded DocumentNumbers
-- =============================================================================

;WITH ExistingSeq AS (
    SELECT 'MI_CURRATE' AS SeqBase, 'CRT' AS Prefix,
           SUBSTRING(DocumentNumber, 5, 6) AS Period,
           MAX(TRY_CAST(RIGHT(DocumentNumber, 4) AS INT)) AS MaxVal
    FROM dbo.MI_CurrencyRates
    WHERE DocumentNumber LIKE 'CRT-[0-9][0-9][0-9][0-9][0-9][0-9]-[0-9][0-9][0-9][0-9]'
    GROUP BY SUBSTRING(DocumentNumber, 5, 6)
)
MERGE dbo.MI_DocumentSequences AS tgt
USING (
    SELECT CONCAT(SeqBase, '_', Period) AS SequenceKey, Prefix, Period, ISNULL(MaxVal, 0) AS MaxVal
    FROM ExistingSeq
) AS src
ON tgt.SequenceKey = src.SequenceKey
WHEN MATCHED AND tgt.CurrentValue < src.MaxVal THEN
    UPDATE SET CurrentValue = src.MaxVal, UpdatedAt = SYSUTCDATETIME()
WHEN NOT MATCHED THEN
    INSERT (SequenceKey, Prefix, Period, CurrentValue, UpdatedAt)
    VALUES (src.SequenceKey, src.Prefix, src.Period, src.MaxVal, SYSUTCDATETIME());
