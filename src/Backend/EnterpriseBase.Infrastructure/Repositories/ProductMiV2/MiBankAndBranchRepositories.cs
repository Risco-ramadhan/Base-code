using System.Data;
using System.Text.RegularExpressions;
using Dapper;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.ProductMiV2;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence.Dapper;
using EnterpriseBase.Infrastructure.Services;

namespace EnterpriseBase.Infrastructure.Repositories.ProductMiV2;

// =============================================================================
// 3. Bank Repository (MI_Banks — ClientCode = "00")
// =============================================================================
public sealed class MiBankRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_Banks";
    public const string MenuCode = "MI_BANKS";

    public async Task<MiListResultDto<MiBankDto>> GetListAsync(
        ApprovalStatus? status,
        bool? isSyariah,
        string? search,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApproval, stepCount) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "b.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue)
        {
            where += " AND b.ApprovalStatus = @Status";
            param.Add("Status", (int)status.Value);
        }
        if (isSyariah.HasValue)
        {
            where += " AND b.IsSyariah = @IsSyariah";
            param.Add("IsSyariah", isSyariah.Value);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (b.Code LIKE @Search OR b.Name LIKE @Search OR b.DocumentNumber LIKE @Search OR b.BICode LIKE @Search OR b.RTGSCode LIKE @Search OR b.SinvestCode LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(
            new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_Banks b WHERE {where};", param, cancellationToken: ct));

        var sql = $"""
            SELECT
                b.*,
                i.Code AS IssuerCode,
                i.Name AS IssuerName,
                (SELECT COUNT(1) FROM dbo.MI_BankBranches bb WHERE bb.BankId = b.Id AND bb.IsDeleted = 0) AS BranchCount
            FROM dbo.MI_Banks b
            LEFT JOIN dbo.MI_Issuers i ON i.Id = b.IssuerId
            WHERE {where}
            ORDER BY b.Code ASC, b.CreatedAt DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        var rows = (await conn.QueryAsync<BankRow>(new CommandDefinition(sql, param, cancellationToken: ct))).ToList();
        var canApproveMap = await approvalEngine.ComputeCanApproveMapAsync(
            conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value),
            ct);

        var items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApproveMap.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList();
        return new MiListResultDto<MiBankDto>(
            new PagedResponse<MiBankDto> { Items = items, Page = p, PageSize = ps, TotalCount = total },
            counts, reqApproval, stepCount);
    }

    public async Task<MiBankDto> CreateAsync(UpsertMiBankRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        var code = req.Code.Trim().ToUpperInvariant();
        var specificDay = req.InterestPaymentType.Equals("FixedDate", StringComparison.OrdinalIgnoreCase)
            ? req.PaymentInterestSpecificDay
            : null;

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await EnsureUniqueCodeAsync(scope.Connection, scope.Transaction, code, null, ct);

        var docNo = await sequenceService.NextAsync("MI_BANK", "BNK", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var user = currentUser.Username ?? "system";

        const string sql = """
            INSERT INTO dbo.MI_Banks
                (Id, DocumentNumber, Code, Name, BICode, ClearingCode, RTGSCode, SinvestCode,
                 PTPCodeIDR, PTPCodeUSD, NKPDCode, CountryCode, IssuerId, IsSyariah,
                 FeeLLG, FeeRTGS, MinForRTGS, StampDuty, JournalRoundingMode, JournalDecimalPlaces,
                 InterestDaysType, InterestPaymentType, PaymentInterestSpecificDay, PaymentModeOnMaturity,
                 ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocumentNumber, @Code, @Name, @BICode, @ClearingCode, @RTGSCode, @SinvestCode,
                 @PTPCodeIDR, @PTPCodeUSD, @NKPDCode, @CountryCode, @IssuerId, @IsSyariah,
                 @FeeLLG, @FeeRTGS, @MinForRTGS, @StampDuty, @JournalRoundingMode, @JournalDecimalPlaces,
                 @InterestDaysType, @InterestPaymentType, @PaymentInterestSpecificDay, @PaymentModeOnMaturity,
                 0, 0, 0, @Now, @User, 0);
            """;

        await scope.Connection.ExecuteAsync(new CommandDefinition(sql, new
        {
            Id = id,
            DocumentNumber = docNo,
            Code = code,
            Name = req.Name.Trim(),
            BICode = TrimOrNull(req.BICode),
            ClearingCode = TrimOrNull(req.ClearingCode),
            RTGSCode = TrimOrNull(req.RTGSCode),
            SinvestCode = TrimOrNull(req.SinvestCode),
            PTPCodeIDR = TrimOrNull(req.PTPCodeIDR),
            PTPCodeUSD = TrimOrNull(req.PTPCodeUSD),
            NKPDCode = TrimOrNull(req.NKPDCode),
            CountryCode = string.IsNullOrWhiteSpace(req.CountryCode) ? "ID" : req.CountryCode.Trim().ToUpperInvariant(),
            req.IssuerId,
            req.IsSyariah,
            req.FeeLLG,
            req.FeeRTGS,
            req.MinForRTGS,
            req.StampDuty,
            JournalRoundingMode = string.IsNullOrWhiteSpace(req.JournalRoundingMode) ? "Normal" : req.JournalRoundingMode.Trim(),
            req.JournalDecimalPlaces,
            InterestDaysType = string.IsNullOrWhiteSpace(req.InterestDaysType) ? "Actual365" : req.InterestDaysType.Trim(),
            InterestPaymentType = string.IsNullOrWhiteSpace(req.InterestPaymentType) ? "Maturity" : req.InterestPaymentType.Trim(),
            PaymentInterestSpecificDay = specificDay,
            PaymentModeOnMaturity = string.IsNullOrWhiteSpace(req.PaymentModeOnMaturity) ? "Normal" : req.PaymentModeOnMaturity.Trim(),
            Now = now,
            User = user
        }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
        {
            var target = await LoadSubmitTargetAsync(scope.Connection, scope.Transaction, id, ct);
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, target, null, ct);
        }

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiBankDto> UpdateAsync(Guid id, UpsertMiBankRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        var code = req.Code.Trim().ToUpperInvariant();
        var specificDay = req.InterestPaymentType.Equals("FixedDate", StringComparison.OrdinalIgnoreCase)
            ? req.PaymentInterestSpecificDay
            : null;

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var existing = await scope.Connection.QueryFirstOrDefaultAsync<(int ApprovalStatus, string DocumentNumber)>(
            new CommandDefinition("SELECT ApprovalStatus, DocumentNumber FROM dbo.MI_Banks WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
        if (string.IsNullOrEmpty(existing.DocumentNumber))
            throw new NotFoundException("Bank record not found.");
        if (existing.ApprovalStatus != (int)ApprovalStatus.Draft)
            throw new ConflictException($"Only 'Draft' records can be edited. Current status: {(ApprovalStatus)existing.ApprovalStatus}.");

        await EnsureUniqueCodeAsync(scope.Connection, scope.Transaction, code, id, ct);

        const string sql = """
            UPDATE dbo.MI_Banks
            SET Code = @Code, Name = @Name, BICode = @BICode, ClearingCode = @ClearingCode,
                RTGSCode = @RTGSCode, SinvestCode = @SinvestCode, PTPCodeIDR = @PTPCodeIDR,
                PTPCodeUSD = @PTPCodeUSD, NKPDCode = @NKPDCode, CountryCode = @CountryCode,
                IssuerId = @IssuerId, IsSyariah = @IsSyariah, FeeLLG = @FeeLLG, FeeRTGS = @FeeRTGS,
                MinForRTGS = @MinForRTGS, StampDuty = @StampDuty,
                JournalRoundingMode = @JournalRoundingMode, JournalDecimalPlaces = @JournalDecimalPlaces,
                InterestDaysType = @InterestDaysType, InterestPaymentType = @InterestPaymentType,
                PaymentInterestSpecificDay = @PaymentInterestSpecificDay, PaymentModeOnMaturity = @PaymentModeOnMaturity,
                UpdatedAt = @Now, UpdatedBy = @User
            WHERE Id = @Id;
            """;

        await scope.Connection.ExecuteAsync(new CommandDefinition(sql, new
        {
            Id = id,
            Code = code,
            Name = req.Name.Trim(),
            BICode = TrimOrNull(req.BICode),
            ClearingCode = TrimOrNull(req.ClearingCode),
            RTGSCode = TrimOrNull(req.RTGSCode),
            SinvestCode = TrimOrNull(req.SinvestCode),
            PTPCodeIDR = TrimOrNull(req.PTPCodeIDR),
            PTPCodeUSD = TrimOrNull(req.PTPCodeUSD),
            NKPDCode = TrimOrNull(req.NKPDCode),
            CountryCode = string.IsNullOrWhiteSpace(req.CountryCode) ? "ID" : req.CountryCode.Trim().ToUpperInvariant(),
            req.IssuerId,
            req.IsSyariah,
            req.FeeLLG,
            req.FeeRTGS,
            req.MinForRTGS,
            req.StampDuty,
            JournalRoundingMode = string.IsNullOrWhiteSpace(req.JournalRoundingMode) ? "Normal" : req.JournalRoundingMode.Trim(),
            req.JournalDecimalPlaces,
            InterestDaysType = string.IsNullOrWhiteSpace(req.InterestDaysType) ? "Actual365" : req.InterestDaysType.Trim(),
            InterestPaymentType = string.IsNullOrWhiteSpace(req.InterestPaymentType) ? "Maturity" : req.InterestPaymentType.Trim(),
            PaymentInterestSpecificDay = specificDay,
            PaymentModeOnMaturity = string.IsNullOrWhiteSpace(req.PaymentModeOnMaturity) ? "Normal" : req.PaymentModeOnMaturity.Trim(),
            Now = DateTime.UtcNow,
            User = currentUser.Username ?? "system"
        }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(
            new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_Banks WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Bank record not found.");
        if (status != (int)ApprovalStatus.Draft)
            throw new ConflictException("Only 'Draft' records can be deleted. Use Void for Approved records.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE dbo.MI_Banks SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;",
            new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiBankDto> SubmitAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var target = await LoadSubmitTargetAsync(scope.Connection, scope.Transaction, id, ct);
        await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, target, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiBankDto> ApproveAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.ApproveAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiBankDto> RejectAsync(Guid id, string remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.RejectAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiBankDto> VoidAsync(Guid id, string reason, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.VoidAsync(scope.Connection, scope.Transaction, TableName, id, reason, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiBulkActionResultDto> BulkActionAsync(MiBulkActionRequest req, CancellationToken ct = default)
    {
        var result = await approvalEngine.BulkActionAsync(TableName, req.Ids, req.Action, req.Remarks, LoadSubmitTargetAsync, null, ct);
        return MiRepositoryHelpers.MapBulkResult(result);
    }

    public static void ValidateRequest(UpsertMiBankRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Code) || req.Code.Trim().Length > 50)
            throw new ValidationException("Bank Code is required (max 50 characters).");
        if (string.IsNullOrWhiteSpace(req.Name) || req.Name.Trim().Length > 200)
            throw new ValidationException("Bank Name is required (max 200 characters).");
        if (req.FeeLLG < 0 || req.FeeRTGS < 0 || req.MinForRTGS < 0 || req.StampDuty < 0)
            throw new ValidationException("Transfer fees, MinForRTGS, and Stamp Duty cannot be negative.");
        if (req.JournalDecimalPlaces > 8)
            throw new ValidationException("Journal Decimal Places must be between 0 and 8.");

        if (req.InterestPaymentType.Equals("FixedDate", StringComparison.OrdinalIgnoreCase))
        {
            if (!req.PaymentInterestSpecificDay.HasValue || req.PaymentInterestSpecificDay.Value < 1 || req.PaymentInterestSpecificDay.Value > 31)
                throw new ValidationException("Specific Interest Payment Day (1–31) is required when Interest Payment Type is 'FixedDate'.");
        }
    }

    private static async Task EnsureUniqueCodeAsync(IDbConnection conn, IDbTransaction tx, string code, Guid? excludeId, CancellationToken ct)
    {
        var dup = await conn.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT COUNT(1) FROM dbo.MI_Banks
            WHERE Code = @Code AND IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2)
              AND (@ExcludeId IS NULL OR Id <> @ExcludeId);
            """, new { Code = code, ExcludeId = excludeId }, tx, cancellationToken: ct));
        if (dup > 0)
            throw new ConflictException($"Bank Code '{code}' already exists in Draft, Pending, or Approved records.");
    }

    private static async Task<MiApprovalTarget> LoadSubmitTargetAsync(IDbConnection conn, IDbTransaction tx, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name, string? BICode, bool IsSyariah)>(
            new CommandDefinition("SELECT DocumentNumber, Code, Name, BICode, IsSyariah FROM dbo.MI_Banks WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct));
        if (string.IsNullOrEmpty(row.DocumentNumber))
            throw new NotFoundException("Bank record not found.");
        return new MiApprovalTarget(TableName, MenuCode, id, row.DocumentNumber, $"{row.Code} — {row.Name}", $"BI: {row.BICode ?? "-"} • {(row.IsSyariah ? "Syariah" : "Conventional")}");
    }

    private async Task<MiBankDto> LoadDtoAsync(IDbConnection conn, IDbTransaction? tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        const string sql = """
            SELECT
                b.*,
                i.Code AS IssuerCode,
                i.Name AS IssuerName,
                (SELECT COUNT(1) FROM dbo.MI_BankBranches bb WHERE bb.BankId = b.Id AND bb.IsDeleted = 0) AS BranchCount
            FROM dbo.MI_Banks b
            LEFT JOIN dbo.MI_Issuers i ON i.Id = b.IssuerId
            WHERE b.Id = @Id AND b.IsDeleted = 0;
            """;
        var row = await conn.QueryFirstOrDefaultAsync<BankRow>(new CommandDefinition(sql, new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Bank record not found.");

        var canApprove = false;
        if (row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue)
        {
            var map = await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct);
            canApprove = map.GetValueOrDefault(row.ApprovalInstanceId.Value);
        }
        return MapRow(row, canApprove);
    }

    private static MiBankDto MapRow(BankRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.Code, r.Name, r.BICode, r.ClearingCode, r.RTGSCode, r.SinvestCode,
        r.PTPCodeIDR, r.PTPCodeUSD, r.NKPDCode, r.CountryCode, r.IssuerId, r.IssuerCode, r.IssuerName,
        r.IsSyariah, r.FeeLLG, r.FeeRTGS, r.MinForRTGS, r.StampDuty,
        r.JournalRoundingMode, r.JournalDecimalPlaces, r.InterestDaysType, r.InterestPaymentType,
        r.PaymentInterestSpecificDay, r.PaymentModeOnMaturity, r.BranchCount,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
        r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private static string? TrimOrNull(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    private sealed class BankRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? BICode { get; set; }
        public string? ClearingCode { get; set; }
        public string? RTGSCode { get; set; }
        public string? SinvestCode { get; set; }
        public string? PTPCodeIDR { get; set; }
        public string? PTPCodeUSD { get; set; }
        public string? NKPDCode { get; set; }
        public string CountryCode { get; set; } = "ID";
        public Guid? IssuerId { get; set; }
        public string? IssuerCode { get; set; }
        public string? IssuerName { get; set; }
        public bool IsSyariah { get; set; }
        public decimal FeeLLG { get; set; }
        public decimal FeeRTGS { get; set; }
        public decimal MinForRTGS { get; set; }
        public decimal StampDuty { get; set; }
        public string JournalRoundingMode { get; set; } = "Normal";
        public byte JournalDecimalPlaces { get; set; }
        public string InterestDaysType { get; set; } = "Actual365";
        public string InterestPaymentType { get; set; } = "Maturity";
        public byte? PaymentInterestSpecificDay { get; set; }
        public string PaymentModeOnMaturity { get; set; } = "Normal";
        public int BranchCount { get; set; }
        public int ApprovalStatus { get; set; }
        public int CurrentStepOrder { get; set; }
        public int TotalSteps { get; set; }
        public Guid? ApprovalInstanceId { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public string? SubmittedBy { get; set; }
        public DateTime? FinalizedAt { get; set; }
        public string? FinalizedBy { get; set; }
        public string? StatusRemarks { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? CreatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? UpdatedBy { get; set; }
    }
}

// =============================================================================
// 4. Bank Branch Repository (MI_BankBranches + MI_BankBranchContacts)
// =============================================================================
public sealed partial class MiBankBranchRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_BankBranches";
    public const string MenuCode = "MI_BANK_BRANCHES";

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailRegex();

    public async Task<MiListResultDto<MiBankBranchDto>> GetListAsync(
        ApprovalStatus? status,
        Guid? bankId,
        string? branchType,
        string? search,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApproval, stepCount) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "bb.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue)
        {
            where += " AND bb.ApprovalStatus = @Status";
            param.Add("Status", (int)status.Value);
        }
        if (bankId.HasValue)
        {
            where += " AND bb.BankId = @BankId";
            param.Add("BankId", bankId.Value);
        }
        if (!string.IsNullOrWhiteSpace(branchType))
        {
            where += " AND bb.BranchType = @BranchType";
            param.Add("BranchType", branchType.Trim());
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (bb.Code LIKE @Search OR bb.Name LIKE @Search OR bb.DocumentNumber LIKE @Search OR b.Code LIKE @Search OR b.Name LIKE @Search OR bb.BankAccountNo LIKE @Search OR bb.CityName LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"""
            SELECT COUNT(1)
            FROM dbo.MI_BankBranches bb
            INNER JOIN dbo.MI_Banks b ON b.Id = bb.BankId
            WHERE {where};
            """, param, cancellationToken: ct));

        var sql = $"""
            SELECT
                bb.*,
                b.Code AS BankCode,
                b.Name AS BankName
            FROM dbo.MI_BankBranches bb
            INNER JOIN dbo.MI_Banks b ON b.Id = bb.BankId
            WHERE {where}
            ORDER BY b.Code ASC, bb.IsDefault DESC, bb.Code ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        var rows = (await conn.QueryAsync<BranchRow>(new CommandDefinition(sql, param, cancellationToken: ct))).ToList();

        var branchIds = rows.Select(r => r.Id).ToArray();
        var contactsByBranch = new Dictionary<Guid, List<MiBankBranchContactDto>>();
        if (branchIds.Length > 0)
        {
            var contactRows = await conn.QueryAsync<ContactRow>(new CommandDefinition("""
                SELECT Id, BankBranchId, SortOrder, ContactName, Attn, Phone, Fax, Email, IsPrimary
                FROM dbo.MI_BankBranchContacts
                WHERE BankBranchId IN @BranchIds
                ORDER BY SortOrder ASC, ContactName ASC;
                """, new { BranchIds = branchIds }, cancellationToken: ct));

            foreach (var c in contactRows)
            {
                if (!contactsByBranch.TryGetValue(c.BankBranchId, out var list))
                {
                    list = [];
                    contactsByBranch[c.BankBranchId] = list;
                }
                list.Add(new MiBankBranchContactDto(c.Id, c.SortOrder, c.ContactName, c.Attn, c.Phone, c.Fax, c.Email, c.IsPrimary));
            }
        }

        var canApproveMap = await approvalEngine.ComputeCanApproveMapAsync(
            conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value),
            ct);

        var items = rows.Select(r =>
        {
            var contacts = contactsByBranch.GetValueOrDefault(r.Id) ?? [];
            return MapRow(r, contacts, r.ApprovalInstanceId.HasValue && canApproveMap.GetValueOrDefault(r.ApprovalInstanceId.Value));
        }).ToList();

        return new MiListResultDto<MiBankBranchDto>(
            new PagedResponse<MiBankBranchDto> { Items = items, Page = p, PageSize = ps, TotalCount = total },
            counts, reqApproval, stepCount);
    }

    public async Task<MiBankBranchDto> CreateAsync(UpsertMiBankBranchRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        var code = req.Code.Trim().ToUpperInvariant();
        var isCustodian = req.BranchType.Equals("Custodian", StringComparison.OrdinalIgnoreCase);
        var normalizedType = isCustodian ? "Custodian" : "BankAccount";

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await EnsureUniqueCodeAsync(scope.Connection, scope.Transaction, code, null, ct);

        var isDefault = !isCustodian && req.IsDefault;
        if (!isCustodian)
        {
            var existingBranchCount = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("""
                SELECT COUNT(1) FROM dbo.MI_BankBranches
                WHERE BankId = @BankId AND BranchType = 'BankAccount' AND IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
                """, new { req.BankId }, scope.Transaction, cancellationToken: ct));

            if (existingBranchCount == 0)
                isDefault = true;

            if (isDefault)
            {
                await scope.Connection.ExecuteAsync(new CommandDefinition("""
                    UPDATE dbo.MI_BankBranches
                    SET IsDefault = 0
                    WHERE BankId = @BankId AND BranchType = 'BankAccount' AND IsDeleted = 0;
                    """, new { req.BankId }, scope.Transaction, cancellationToken: ct));
            }
        }

        var docNo = await sequenceService.NextAsync("MI_BANK_BRANCH", "BRN", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var user = currentUser.Username ?? "system";

        const string insertSql = """
            INSERT INTO dbo.MI_BankBranches
                (Id, DocumentNumber, Code, Name, BankId, BranchType, BankAccountNo, BankAccountName,
                 PTPCode, CityName, Address, ContactPerson, InterestDaysType, IsEnabled, IsDefault, Remarks,
                 ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocumentNumber, @Code, @Name, @BankId, @BranchType, @BankAccountNo, @BankAccountName,
                 @PTPCode, @CityName, @Address, @ContactPerson, @InterestDaysType, @IsEnabled, @IsDefault, @Remarks,
                 0, 0, 0, @Now, @User, 0);
            """;

        await scope.Connection.ExecuteAsync(new CommandDefinition(insertSql, new
        {
            Id = id,
            DocumentNumber = docNo,
            Code = code,
            Name = req.Name.Trim(),
            req.BankId,
            BranchType = normalizedType,
            BankAccountNo = TrimOrNull(req.BankAccountNo),
            BankAccountName = TrimOrNull(req.BankAccountName),
            PTPCode = isCustodian ? null : TrimOrNull(req.PTPCode),
            CityName = TrimOrNull(req.CityName),
            Address = TrimOrNull(req.Address),
            ContactPerson = TrimOrNull(req.ContactPerson),
            InterestDaysType = isCustodian ? null : (string.IsNullOrWhiteSpace(req.InterestDaysType) ? "Actual365" : req.InterestDaysType.Trim()),
            req.IsEnabled,
            IsDefault = isDefault,
            Remarks = TrimOrNull(req.Remarks),
            Now = now,
            User = user
        }, scope.Transaction, cancellationToken: ct));

        await ReplaceContactsAsync(scope.Connection, scope.Transaction, id, req.Contacts, now, user, ct);

        if (req.SubmitImmediately)
        {
            var target = await LoadSubmitTargetAsync(scope.Connection, scope.Transaction, id, ct);
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, target, null, ct);
        }

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiBankBranchDto> UpdateAsync(Guid id, UpsertMiBankBranchRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        var code = req.Code.Trim().ToUpperInvariant();
        var isCustodian = req.BranchType.Equals("Custodian", StringComparison.OrdinalIgnoreCase);
        var normalizedType = isCustodian ? "Custodian" : "BankAccount";
        var isDefault = !isCustodian && req.IsDefault;

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var existing = await scope.Connection.QueryFirstOrDefaultAsync<(int ApprovalStatus, string DocumentNumber)>(
            new CommandDefinition("SELECT ApprovalStatus, DocumentNumber FROM dbo.MI_BankBranches WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
        if (string.IsNullOrEmpty(existing.DocumentNumber))
            throw new NotFoundException("Bank Branch record not found.");
        if (existing.ApprovalStatus != (int)ApprovalStatus.Draft)
            throw new ConflictException($"Only 'Draft' records can be edited. Current status: {(ApprovalStatus)existing.ApprovalStatus}.");

        await EnsureUniqueCodeAsync(scope.Connection, scope.Transaction, code, id, ct);

        if (isDefault)
        {
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                UPDATE dbo.MI_BankBranches
                SET IsDefault = 0
                WHERE BankId = @BankId AND BranchType = 'BankAccount' AND IsDeleted = 0 AND Id <> @Id;
                """, new { req.BankId, Id = id }, scope.Transaction, cancellationToken: ct));
        }

        var now = DateTime.UtcNow;
        var user = currentUser.Username ?? "system";

        const string sql = """
            UPDATE dbo.MI_BankBranches
            SET Code = @Code, Name = @Name, BankId = @BankId, BranchType = @BranchType,
                BankAccountNo = @BankAccountNo, BankAccountName = @BankAccountName,
                PTPCode = @PTPCode, CityName = @CityName, Address = @Address,
                ContactPerson = @ContactPerson, InterestDaysType = @InterestDaysType,
                IsEnabled = @IsEnabled, IsDefault = @IsDefault, Remarks = @Remarks,
                UpdatedAt = @Now, UpdatedBy = @User
            WHERE Id = @Id;
            """;

        await scope.Connection.ExecuteAsync(new CommandDefinition(sql, new
        {
            Id = id,
            Code = code,
            Name = req.Name.Trim(),
            req.BankId,
            BranchType = normalizedType,
            BankAccountNo = TrimOrNull(req.BankAccountNo),
            BankAccountName = TrimOrNull(req.BankAccountName),
            PTPCode = isCustodian ? null : TrimOrNull(req.PTPCode),
            CityName = TrimOrNull(req.CityName),
            Address = TrimOrNull(req.Address),
            ContactPerson = TrimOrNull(req.ContactPerson),
            InterestDaysType = isCustodian ? null : (string.IsNullOrWhiteSpace(req.InterestDaysType) ? "Actual365" : req.InterestDaysType.Trim()),
            req.IsEnabled,
            IsDefault = isDefault,
            Remarks = TrimOrNull(req.Remarks),
            Now = now,
            User = user
        }, scope.Transaction, cancellationToken: ct));

        await ReplaceContactsAsync(scope.Connection, scope.Transaction, id, req.Contacts, now, user, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(
            new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_BankBranches WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Bank Branch record not found.");
        if (status != (int)ApprovalStatus.Draft)
            throw new ConflictException("Only 'Draft' records can be deleted. Use Void for Approved records.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE dbo.MI_BankBranches SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;",
            new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiBankBranchDto> SubmitAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var target = await LoadSubmitTargetAsync(scope.Connection, scope.Transaction, id, ct);
        await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, target, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiBankBranchDto> ApproveAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.ApproveAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiBankBranchDto> RejectAsync(Guid id, string remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.RejectAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiBankBranchDto> VoidAsync(Guid id, string reason, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.VoidAsync(scope.Connection, scope.Transaction, TableName, id, reason, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiBulkActionResultDto> BulkActionAsync(MiBulkActionRequest req, CancellationToken ct = default)
    {
        var result = await approvalEngine.BulkActionAsync(TableName, req.Ids, req.Action, req.Remarks, LoadSubmitTargetAsync, null, ct);
        return MiRepositoryHelpers.MapBulkResult(result);
    }

    public static void ValidateRequest(UpsertMiBankBranchRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Code) || req.Code.Trim().Length > 50)
            throw new ValidationException("Branch Code is required (max 50 characters).");
        if (string.IsNullOrWhiteSpace(req.Name) || req.Name.Trim().Length > 200)
            throw new ValidationException("Branch Name is required (max 200 characters).");
        if (req.BankId == Guid.Empty)
            throw new ValidationException("Parent Bank is required.");
        if (!req.BranchType.Equals("BankAccount", StringComparison.OrdinalIgnoreCase) &&
            !req.BranchType.Equals("Custodian", StringComparison.OrdinalIgnoreCase))
            throw new ValidationException("Branch Type must be either 'BankAccount' or 'Custodian'.");

        if (req.Contacts is not null)
        {
            foreach (var c in req.Contacts)
            {
                if (string.IsNullOrWhiteSpace(c.ContactName))
                    throw new ValidationException("Each branch contact row must have a Contact Name.");
                if (!string.IsNullOrWhiteSpace(c.Email) && !EmailRegex().IsMatch(c.Email.Trim()))
                    throw new ValidationException($"Invalid contact email format: '{c.Email}'.");
            }
        }
    }

    private static async Task ReplaceContactsAsync(
        IDbConnection conn, IDbTransaction tx, Guid branchId,
        IReadOnlyList<UpsertMiBankBranchContactItem>? contacts, DateTime now, string user, CancellationToken ct)
    {
        await conn.ExecuteAsync(new CommandDefinition(
            "DELETE FROM dbo.MI_BankBranchContacts WHERE BankBranchId = @BranchId;",
            new { BranchId = branchId }, tx, cancellationToken: ct));

        if (contacts is null || contacts.Count == 0)
            return;

        int order = 1;
        foreach (var c in contacts)
        {
            await conn.ExecuteAsync(new CommandDefinition("""
                INSERT INTO dbo.MI_BankBranchContacts
                    (Id, BankBranchId, SortOrder, ContactName, Attn, Phone, Fax, Email, IsPrimary, CreatedAt, CreatedBy)
                VALUES
                    (@Id, @BankBranchId, @SortOrder, @ContactName, @Attn, @Phone, @Fax, @Email, @IsPrimary, @Now, @User);
                """,
                new
                {
                    Id = Guid.NewGuid(),
                    BankBranchId = branchId,
                    SortOrder = c.SortOrder > 0 ? c.SortOrder : order,
                    ContactName = c.ContactName.Trim(),
                    Attn = TrimOrNull(c.Attn),
                    Phone = TrimOrNull(c.Phone),
                    Fax = TrimOrNull(c.Fax),
                    Email = TrimOrNull(c.Email),
                    c.IsPrimary,
                    Now = now,
                    User = user
                }, tx, cancellationToken: ct));
            order++;
        }
    }

    private static async Task EnsureUniqueCodeAsync(IDbConnection conn, IDbTransaction tx, string code, Guid? excludeId, CancellationToken ct)
    {
        var dup = await conn.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT COUNT(1) FROM dbo.MI_BankBranches
            WHERE Code = @Code AND IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2)
              AND (@ExcludeId IS NULL OR Id <> @ExcludeId);
            """, new { Code = code, ExcludeId = excludeId }, tx, cancellationToken: ct));
        if (dup > 0)
            throw new ConflictException($"Bank Branch Code '{code}' already exists in Draft, Pending, or Approved records.");
    }

    private static async Task<MiApprovalTarget> LoadSubmitTargetAsync(IDbConnection conn, IDbTransaction tx, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name, string BranchType, string BankCode)>(
            new CommandDefinition("""
                SELECT bb.DocumentNumber, bb.Code, bb.Name, bb.BranchType, b.Code AS BankCode
                FROM dbo.MI_BankBranches bb
                INNER JOIN dbo.MI_Banks b ON b.Id = bb.BankId
                WHERE bb.Id = @Id AND bb.IsDeleted = 0;
                """, new { Id = id }, tx, cancellationToken: ct));
        if (string.IsNullOrEmpty(row.DocumentNumber))
            throw new NotFoundException("Bank Branch record not found.");
        return new MiApprovalTarget(TableName, MenuCode, id, row.DocumentNumber, $"{row.Code} — {row.Name}", $"Bank: {row.BankCode} • Type: {row.BranchType}");
    }

    private async Task<MiBankBranchDto> LoadDtoAsync(IDbConnection conn, IDbTransaction? tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        const string sql = """
            SELECT bb.*, b.Code AS BankCode, b.Name AS BankName
            FROM dbo.MI_BankBranches bb
            INNER JOIN dbo.MI_Banks b ON b.Id = bb.BankId
            WHERE bb.Id = @Id AND bb.IsDeleted = 0;
            """;
        var row = await conn.QueryFirstOrDefaultAsync<BranchRow>(new CommandDefinition(sql, new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Bank Branch record not found.");

        var contacts = (await conn.QueryAsync<ContactRow>(new CommandDefinition("""
            SELECT Id, BankBranchId, SortOrder, ContactName, Attn, Phone, Fax, Email, IsPrimary
            FROM dbo.MI_BankBranchContacts
            WHERE BankBranchId = @Id
            ORDER BY SortOrder ASC, ContactName ASC;
            """, new { Id = id }, tx, cancellationToken: ct)))
            .Select(c => new MiBankBranchContactDto(c.Id, c.SortOrder, c.ContactName, c.Attn, c.Phone, c.Fax, c.Email, c.IsPrimary))
            .ToList();

        var canApprove = false;
        if (row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue)
        {
            var map = await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct);
            canApprove = map.GetValueOrDefault(row.ApprovalInstanceId.Value);
        }
        return MapRow(row, contacts, canApprove);
    }

    private static MiBankBranchDto MapRow(BranchRow r, List<MiBankBranchContactDto> contacts, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.Code, r.Name, r.BankId, r.BankCode, r.BankName, r.BranchType,
        r.BankAccountNo, r.BankAccountName, r.PTPCode, r.CityName, r.Address, r.ContactPerson,
        r.InterestDaysType, r.IsEnabled, r.IsDefault, r.Remarks, contacts.Count, contacts,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
        r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private static string? TrimOrNull(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    private sealed class BranchRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public Guid BankId { get; set; }
        public string BankCode { get; set; } = string.Empty;
        public string BankName { get; set; } = string.Empty;
        public string BranchType { get; set; } = "BankAccount";
        public string? BankAccountNo { get; set; }
        public string? BankAccountName { get; set; }
        public string? PTPCode { get; set; }
        public string? CityName { get; set; }
        public string? Address { get; set; }
        public string? ContactPerson { get; set; }
        public string? InterestDaysType { get; set; }
        public bool IsEnabled { get; set; }
        public bool IsDefault { get; set; }
        public string? Remarks { get; set; }
        public int ApprovalStatus { get; set; }
        public int CurrentStepOrder { get; set; }
        public int TotalSteps { get; set; }
        public Guid? ApprovalInstanceId { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public string? SubmittedBy { get; set; }
        public DateTime? FinalizedAt { get; set; }
        public string? FinalizedBy { get; set; }
        public string? StatusRemarks { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? CreatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? UpdatedBy { get; set; }
    }

    private sealed class ContactRow
    {
        public Guid Id { get; set; }
        public Guid BankBranchId { get; set; }
        public int SortOrder { get; set; }
        public string ContactName { get; set; } = string.Empty;
        public string? Attn { get; set; }
        public string? Phone { get; set; }
        public string? Fax { get; set; }
        public string? Email { get; set; }
        public bool IsPrimary { get; set; }
    }
}

// =============================================================================
// 5. Bank Interest Setup Repository (MI_BankInterestSetups)
// =============================================================================
public sealed class MiBankInterestSetupRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_BankInterestSetups";
    public const string MenuCode = "MI_BANK_INTEREST_SETUPS";

    public async Task<MiListResultDto<MiBankInterestSetupDto>> GetListAsync(
        ApprovalStatus? status,
        Guid? bankBranchId,
        string? feeType,
        string? search,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApproval, stepCount) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "s.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue)
        {
            where += " AND s.ApprovalStatus = @Status";
            param.Add("Status", (int)status.Value);
        }
        if (bankBranchId.HasValue)
        {
            where += " AND s.BankBranchId = @BankBranchId";
            param.Add("BankBranchId", bankBranchId.Value);
        }
        if (!string.IsNullOrWhiteSpace(feeType))
        {
            where += " AND s.FeeType = @FeeType";
            param.Add("FeeType", feeType.Trim());
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (s.DocumentNumber LIKE @Search OR bb.Code LIKE @Search OR bb.Name LIKE @Search OR b.Code LIKE @Search OR s.Remarks LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"""
            SELECT COUNT(1)
            FROM dbo.MI_BankInterestSetups s
            LEFT JOIN dbo.MI_BankBranches bb ON bb.Id = s.BankBranchId
            LEFT JOIN dbo.MI_Banks b ON b.Id = bb.BankId
            WHERE {where};
            """, param, cancellationToken: ct));

        var sql = $"""
            SELECT
                s.*,
                bb.Code AS BankBranchCode,
                bb.Name AS BankBranchName,
                b.Code AS BankCode
            FROM dbo.MI_BankInterestSetups s
            LEFT JOIN dbo.MI_BankBranches bb ON bb.Id = s.BankBranchId
            LEFT JOIN dbo.MI_Banks b ON b.Id = bb.BankId
            WHERE {where}
            ORDER BY s.EffectiveDate DESC, s.CreatedAt DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        var rows = (await conn.QueryAsync<InterestRow>(new CommandDefinition(sql, param, cancellationToken: ct))).ToList();
        var canApproveMap = await approvalEngine.ComputeCanApproveMapAsync(
            conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value),
            ct);

        var items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApproveMap.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList();
        return new MiListResultDto<MiBankInterestSetupDto>(
            new PagedResponse<MiBankInterestSetupDto> { Items = items, Page = p, PageSize = ps, TotalCount = total },
            counts, reqApproval, stepCount);
    }

    public async Task<MiBankInterestSetupDto> CreateAsync(UpsertMiBankInterestSetupRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        var isTiering = req.FeeType.Equals("Tiering", StringComparison.OrdinalIgnoreCase);

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var docNo = await sequenceService.NextAsync("MI_BANK_INT", "BIS", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var user = currentUser.Username ?? "system";

        const string sql = """
            INSERT INTO dbo.MI_BankInterestSetups
                (Id, DocumentNumber, EffectiveDate, BankBranchId, FeeType, MinimumBalance,
                 InterestPercent, InterestDays, RangeFrom, RangeTo, Remarks,
                 ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocumentNumber, @EffectiveDate, @BankBranchId, @FeeType, @MinimumBalance,
                 @InterestPercent, @InterestDays, @RangeFrom, @RangeTo, @Remarks,
                 0, 0, 0, @Now, @User, 0);
            """;

        await scope.Connection.ExecuteAsync(new CommandDefinition(sql, new
        {
            Id = id,
            DocumentNumber = docNo,
            req.EffectiveDate,
            req.BankBranchId,
            FeeType = isTiering ? "Tiering" : "Flat",
            req.MinimumBalance,
            req.InterestPercent,
            req.InterestDays,
            RangeFrom = isTiering ? req.RangeFrom : null,
            RangeTo = isTiering ? req.RangeTo : null,
            Remarks = TrimOrNull(req.Remarks),
            Now = now,
            User = user
        }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
        {
            var target = await LoadSubmitTargetAsync(scope.Connection, scope.Transaction, id, ct);
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, target, null, ct);
        }

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiBankInterestSetupDto> UpdateAsync(Guid id, UpsertMiBankInterestSetupRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        var isTiering = req.FeeType.Equals("Tiering", StringComparison.OrdinalIgnoreCase);

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var existing = await scope.Connection.QueryFirstOrDefaultAsync<(int ApprovalStatus, string DocumentNumber)>(
            new CommandDefinition("SELECT ApprovalStatus, DocumentNumber FROM dbo.MI_BankInterestSetups WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
        if (string.IsNullOrEmpty(existing.DocumentNumber))
            throw new NotFoundException("Bank Interest Setup record not found.");
        if (existing.ApprovalStatus != (int)ApprovalStatus.Draft)
            throw new ConflictException($"Only 'Draft' records can be edited. Current status: {(ApprovalStatus)existing.ApprovalStatus}.");

        const string sql = """
            UPDATE dbo.MI_BankInterestSetups
            SET EffectiveDate = @EffectiveDate, BankBranchId = @BankBranchId, FeeType = @FeeType,
                MinimumBalance = @MinimumBalance, InterestPercent = @InterestPercent, InterestDays = @InterestDays,
                RangeFrom = @RangeFrom, RangeTo = @RangeTo, Remarks = @Remarks,
                UpdatedAt = @Now, UpdatedBy = @User
            WHERE Id = @Id;
            """;

        await scope.Connection.ExecuteAsync(new CommandDefinition(sql, new
        {
            Id = id,
            req.EffectiveDate,
            req.BankBranchId,
            FeeType = isTiering ? "Tiering" : "Flat",
            req.MinimumBalance,
            req.InterestPercent,
            req.InterestDays,
            RangeFrom = isTiering ? req.RangeFrom : null,
            RangeTo = isTiering ? req.RangeTo : null,
            Remarks = TrimOrNull(req.Remarks),
            Now = DateTime.UtcNow,
            User = currentUser.Username ?? "system"
        }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(
            new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_BankInterestSetups WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Bank Interest Setup record not found.");
        if (status != (int)ApprovalStatus.Draft)
            throw new ConflictException("Only 'Draft' records can be deleted. Use Void for Approved records.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE dbo.MI_BankInterestSetups SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;",
            new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiBankInterestSetupDto> SubmitAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var target = await LoadSubmitTargetAsync(scope.Connection, scope.Transaction, id, ct);
        await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, target, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiBankInterestSetupDto> ApproveAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.ApproveAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiBankInterestSetupDto> RejectAsync(Guid id, string remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.RejectAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiBankInterestSetupDto> VoidAsync(Guid id, string reason, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.VoidAsync(scope.Connection, scope.Transaction, TableName, id, reason, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiBulkActionResultDto> BulkActionAsync(MiBulkActionRequest req, CancellationToken ct = default)
    {
        var result = await approvalEngine.BulkActionAsync(TableName, req.Ids, req.Action, req.Remarks, LoadSubmitTargetAsync, null, ct);
        return MiRepositoryHelpers.MapBulkResult(result);
    }

    public static void ValidateRequest(UpsertMiBankInterestSetupRequest req)
    {
        if (!req.FeeType.Equals("Flat", StringComparison.OrdinalIgnoreCase) &&
            !req.FeeType.Equals("Tiering", StringComparison.OrdinalIgnoreCase))
            throw new ValidationException("Fee Type must be 'Flat' or 'Tiering'.");
        if (req.InterestDays < 1 || req.InterestDays > 366)
            throw new ValidationException("Interest Days must be between 1 and 366.");
        if (req.MinimumBalance < 0)
            throw new ValidationException("Minimum Balance cannot be negative.");
        if (req.InterestPercent < 0 || req.InterestPercent > 100)
            throw new ValidationException("Interest Percent must be between 0 and 100.");

        if (req.FeeType.Equals("Tiering", StringComparison.OrdinalIgnoreCase))
        {
            if (!req.RangeFrom.HasValue || req.RangeFrom.Value < 0)
                throw new ValidationException("Range From (>= 0) is required when Fee Type is 'Tiering'.");
            if (req.RangeTo.HasValue && req.RangeTo.Value <= req.RangeFrom.Value)
                throw new ValidationException("Range To must be greater than Range From for Tiering setup.");
        }
    }

    private static async Task<MiApprovalTarget> LoadSubmitTargetAsync(IDbConnection conn, IDbTransaction tx, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, DateOnly EffectiveDate, string FeeType, decimal InterestPercent, string? BranchCode)>(
            new CommandDefinition("""
                SELECT s.DocumentNumber, s.EffectiveDate, s.FeeType, s.InterestPercent, bb.Code AS BranchCode
                FROM dbo.MI_BankInterestSetups s
                LEFT JOIN dbo.MI_BankBranches bb ON bb.Id = s.BankBranchId
                WHERE s.Id = @Id AND s.IsDeleted = 0;
                """, new { Id = id }, tx, cancellationToken: ct));
        if (string.IsNullOrEmpty(row.DocumentNumber))
            throw new NotFoundException("Bank Interest Setup record not found.");
        var scopeLabel = string.IsNullOrWhiteSpace(row.BranchCode) ? "All Branches" : row.BranchCode;
        return new MiApprovalTarget(TableName, MenuCode, id, row.DocumentNumber, $"{scopeLabel} ({row.EffectiveDate:yyyy-MM-dd})", $"{row.FeeType} • {row.InterestPercent:N4}%");
    }

    private async Task<MiBankInterestSetupDto> LoadDtoAsync(IDbConnection conn, IDbTransaction? tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        const string sql = """
            SELECT s.*, bb.Code AS BankBranchCode, bb.Name AS BankBranchName, b.Code AS BankCode
            FROM dbo.MI_BankInterestSetups s
            LEFT JOIN dbo.MI_BankBranches bb ON bb.Id = s.BankBranchId
            LEFT JOIN dbo.MI_Banks b ON b.Id = bb.BankId
            WHERE s.Id = @Id AND s.IsDeleted = 0;
            """;
        var row = await conn.QueryFirstOrDefaultAsync<InterestRow>(new CommandDefinition(sql, new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Bank Interest Setup record not found.");

        var canApprove = false;
        if (row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue)
        {
            var map = await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct);
            canApprove = map.GetValueOrDefault(row.ApprovalInstanceId.Value);
        }
        return MapRow(row, canApprove);
    }

    private static MiBankInterestSetupDto MapRow(InterestRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.EffectiveDate, r.BankBranchId, r.BankBranchCode, r.BankBranchName, r.BankCode,
        r.FeeType, r.MinimumBalance, r.InterestPercent, r.InterestDays, r.RangeFrom, r.RangeTo, r.Remarks,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
        r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private static string? TrimOrNull(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    private sealed class InterestRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public DateOnly EffectiveDate { get; set; }
        public Guid? BankBranchId { get; set; }
        public string? BankBranchCode { get; set; }
        public string? BankBranchName { get; set; }
        public string? BankCode { get; set; }
        public string FeeType { get; set; } = "Flat";
        public decimal MinimumBalance { get; set; }
        public decimal InterestPercent { get; set; }
        public int InterestDays { get; set; }
        public decimal? RangeFrom { get; set; }
        public decimal? RangeTo { get; set; }
        public string? Remarks { get; set; }
        public int ApprovalStatus { get; set; }
        public int CurrentStepOrder { get; set; }
        public int TotalSteps { get; set; }
        public Guid? ApprovalInstanceId { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public string? SubmittedBy { get; set; }
        public DateTime? FinalizedAt { get; set; }
        public string? FinalizedBy { get; set; }
        public string? StatusRemarks { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? CreatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? UpdatedBy { get; set; }
    }
}
