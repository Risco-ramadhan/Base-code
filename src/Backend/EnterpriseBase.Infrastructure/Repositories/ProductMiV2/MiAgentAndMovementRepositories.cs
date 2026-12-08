using System.Data;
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
// 6. Selling Agent Repository (MI_Agents + Recursive CTE Restructure)
// =============================================================================
public sealed class MiAgentRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_Agents";
    public const string MenuCode = "MI_AGENTS";

    public async Task<MiListResultDto<MiAgentDto>> GetListAsync(
        ApprovalStatus? status, bool? isGroup, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "a.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND a.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (isGroup.HasValue) { where += " AND a.IsGroup = @IsGroup"; param.Add("IsGroup", isGroup.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (a.Code LIKE @Search OR a.Name LIKE @Search OR a.WaperdNo LIKE @Search OR a.DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_Agents a WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<AgentRow>(new CommandDefinition($"""
            SELECT a.*,
                   pa.Code AS ParentAgentCode, pa.Name AS ParentAgentName,
                   d.Code AS DepartmentCode,
                   (SELECT COUNT(1) FROM dbo.MI_Agents c WHERE c.ParentAgentId = a.Id AND c.IsDeleted = 0) AS ChildCount
            FROM dbo.MI_Agents a
            LEFT JOIN dbo.MI_Agents pa ON pa.Id = a.ParentAgentId
            LEFT JOIN dbo.MI_Departments d ON d.Id = a.DepartmentId
            WHERE {where}
            ORDER BY a.Depth ASC, a.Code ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, param, cancellationToken: ct))).ToList();

        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiAgentDto>(
            new PagedResponse<MiAgentDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<AgentRestructureResultDto> RestructureHierarchyAsync(CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        const string sql = """
            WITH AgentTree AS (
                SELECT Id, ParentAgentId, 0 AS CalcDepth
                FROM dbo.MI_Agents
                WHERE IsDeleted = 0 AND ParentAgentId IS NULL
                UNION ALL
                SELECT c.Id, c.ParentAgentId, p.CalcDepth + 1
                FROM dbo.MI_Agents c
                INNER JOIN AgentTree p ON c.ParentAgentId = p.Id
                WHERE c.IsDeleted = 0 AND p.CalcDepth < 20
            )
            UPDATE a
            SET a.Depth = t.CalcDepth,
                a.UpdatedAt = SYSUTCDATETIME(),
                a.UpdatedBy = @User
            FROM dbo.MI_Agents a
            INNER JOIN AgentTree t ON t.Id = a.Id;

            SELECT COUNT(1) AS UpdatedCount, COALESCE(MAX(Depth), 0) AS MaxDepth
            FROM dbo.MI_Agents
            WHERE IsDeleted = 0;
            """;

        var stats = await scope.Connection.QueryFirstAsync<(int UpdatedCount, int MaxDepth)>(
            new CommandDefinition(sql, new { User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return new AgentRestructureResultDto(stats.UpdatedCount, stats.MaxDepth, DateTime.UtcNow);
    }

    public async Task<MiAgentDto> CreateAsync(UpsertMiAgentRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Code)) throw new ValidationException("Agent Code is required.");
        if (string.IsNullOrWhiteSpace(req.Name)) throw new ValidationException("Agent Name is required.");
        if (req.Pph23Percent is < 0 or > 100) throw new ValidationException("PPh 23 Percent must be between 0% and 100%.");
        var code = req.Code.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_Agents WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND Code = @Code;", new { Code = code }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException($"Agent code '{code}' already exists.");

        var depth = await ComputeDepthFromParentAsync(scope.Connection, scope.Transaction, req.ParentAgentId, ct);
        var docNo = await sequenceService.NextAsync("MI_AGN", "AGN", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var user = currentUser.Username ?? "system";

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_Agents (
                Id, DocumentNumber, Code, Name, TypeCode, BusinessType, MFeeMethod, SharingFeeCalculation, AgentFeePercent,
                Email, Phone, Fax, Address, NpwpNo, BankAccountNo, BankInformation, BeneficiaryName,
                ParentAgentId, ParentEffectiveDate, HierarchyLevel, IsGroup, Depth, DepartmentId,
                BitIsAgentBank, BitIsAgentCsr, BitAllowedFifo, EnableTransaction, BitPpn, BitPph23, Pph23Percent, BitPph21, BitNotActive,
                JoinDate, WaperdNo, WaperdExpiredDate, AajiNo, AajiExpiredDate, Description,
                ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted
            ) VALUES (
                @Id, @DocNo, @Code, @Name, @TypeCode, @BusinessType, @MFeeMethod, @SharingFeeCalculation, @AgentFeePercent,
                @Email, @Phone, @Fax, @Address, @NpwpNo, @BankAccountNo, @BankInformation, @BeneficiaryName,
                @ParentAgentId, @ParentEffectiveDate, @HierarchyLevel, @IsGroup, @Depth, @DepartmentId,
                @BitIsAgentBank, @BitIsAgentCsr, @BitAllowedFifo, @EnableTransaction, @BitPpn, @BitPph23, @Pph23Percent, @BitPph21, @BitNotActive,
                @JoinDate, @WaperdNo, @WaperdExpiredDate, @AajiNo, @AajiExpiredDate, @Description,
                0, 0, 0, SYSUTCDATETIME(), @User, 0
            );
            """, BuildWriteParams(id, docNo, code, depth, req, user), scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Agent {code} — {req.Name.Trim()}", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiAgentDto> UpdateAsync(Guid id, UpsertMiAgentRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Code)) throw new ValidationException("Agent Code is required.");
        if (string.IsNullOrWhiteSpace(req.Name)) throw new ValidationException("Agent Name is required.");
        if (req.ParentAgentId == id) throw new ValidationException("An Agent cannot be its own parent.");
        var code = req.Code.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_Agents WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Agent not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' agents can be edited.");

        if (req.ParentAgentId.HasValue)
            await EnsureNoCycleAsync(scope.Connection, scope.Transaction, id, req.ParentAgentId.Value, ct);

        var depth = await ComputeDepthFromParentAsync(scope.Connection, scope.Transaction, req.ParentAgentId, ct);
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_Agents SET
                Code = @Code, Name = @Name, TypeCode = @TypeCode, BusinessType = @BusinessType,
                MFeeMethod = @MFeeMethod, SharingFeeCalculation = @SharingFeeCalculation, AgentFeePercent = @AgentFeePercent,
                Email = @Email, Phone = @Phone, Fax = @Fax, Address = @Address, NpwpNo = @NpwpNo,
                BankAccountNo = @BankAccountNo, BankInformation = @BankInformation, BeneficiaryName = @BeneficiaryName,
                ParentAgentId = @ParentAgentId, ParentEffectiveDate = @ParentEffectiveDate, HierarchyLevel = @HierarchyLevel,
                IsGroup = @IsGroup, Depth = @Depth, DepartmentId = @DepartmentId,
                BitIsAgentBank = @BitIsAgentBank, BitIsAgentCsr = @BitIsAgentCsr, BitAllowedFifo = @BitAllowedFifo,
                EnableTransaction = @EnableTransaction, BitPpn = @BitPpn, BitPph23 = @BitPph23, Pph23Percent = @Pph23Percent,
                BitPph21 = @BitPph21, BitNotActive = @BitNotActive, JoinDate = @JoinDate,
                WaperdNo = @WaperdNo, WaperdExpiredDate = @WaperdExpiredDate, AajiNo = @AajiNo, AajiExpiredDate = @AajiExpiredDate,
                Description = @Description, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
            WHERE Id = @Id;
            """, BuildWriteParams(id, string.Empty, code, depth, req, currentUser.Username ?? "system"), scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_Agents WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Agent not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' agents can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_Agents SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiAgentDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name)>(new CommandDefinition("SELECT DocumentNumber, Code, Name FROM dbo.MI_Agents WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Agent not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Agent {m.Code} — {m.Name}", null), remarks, ct);
                break;
            case "approve": await approvalEngine.ApproveAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct); break;
            case "reject": await approvalEngine.RejectAsync(scope.Connection, scope.Transaction, TableName, id, remarks ?? string.Empty, ct); break;
            case "void": await approvalEngine.VoidAsync(scope.Connection, scope.Transaction, TableName, id, remarks ?? string.Empty, ct); break;
            default: throw new ValidationException($"Unsupported action '{action}'.");
        }
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiBulkActionResultDto> BulkActionAsync(MiBulkActionRequest req, CancellationToken ct = default)
    {
        var r = await approvalEngine.BulkActionAsync(TableName, req.Ids, req.Action, req.Remarks, async (conn, tx, id, token) =>
        {
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name)>(new CommandDefinition("SELECT DocumentNumber, Code, Name FROM dbo.MI_Agents WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Agent not found.");
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Agent {m.Code} — {m.Name}", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    public static async Task EnsureNoCycleAsync(IDbConnection conn, IDbTransaction tx, Guid agentId, Guid candidateParentId, CancellationToken ct)
    {
        if (agentId == candidateParentId)
            throw new ValidationException("An Agent cannot be assigned as its own parent.");

        const string sql = """
            WITH Descendants AS (
                SELECT Id FROM dbo.MI_Agents WHERE ParentAgentId = @AgentId AND IsDeleted = 0
                UNION ALL
                SELECT c.Id FROM dbo.MI_Agents c INNER JOIN Descendants d ON c.ParentAgentId = d.Id WHERE c.IsDeleted = 0
            )
            SELECT COUNT(1) FROM Descendants WHERE Id = @CandidateParentId;
            """;
        var isDesc = await conn.ExecuteScalarAsync<int>(new CommandDefinition(sql, new { AgentId = agentId, CandidateParentId = candidateParentId }, tx, cancellationToken: ct));
        if (isDesc > 0)
            throw new ValidationException("Invalid parent assignment: target parent is a descendant of this agent (cycle detected).");
    }

    private static async Task<int> ComputeDepthFromParentAsync(IDbConnection conn, IDbTransaction tx, Guid? parentId, CancellationToken ct)
    {
        if (!parentId.HasValue) return 0;
        var parentDepth = await conn.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT Depth FROM dbo.MI_Agents WHERE Id = @Id AND IsDeleted = 0;", new { Id = parentId.Value }, tx, cancellationToken: ct))
            ?? throw new ValidationException("Selected Parent Agent does not exist.");
        return parentDepth + 1;
    }

    private static object BuildWriteParams(Guid id, string docNo, string code, int depth, UpsertMiAgentRequest req, string user) => new
    {
        Id = id, DocNo = docNo, Code = code, Name = req.Name.Trim(),
        TypeCode = string.IsNullOrWhiteSpace(req.TypeCode) ? "APERD" : req.TypeCode.Trim(),
        BusinessType = string.IsNullOrWhiteSpace(req.BusinessType) ? "Bank" : req.BusinessType.Trim(),
        MFeeMethod = string.IsNullOrWhiteSpace(req.MFeeMethod) ? "MarkToMarket" : req.MFeeMethod.Trim(),
        SharingFeeCalculation = string.IsNullOrWhiteSpace(req.SharingFeeCalculation) ? "ManagementFee" : req.SharingFeeCalculation.Trim(),
        req.AgentFeePercent, Email = req.Email?.Trim(), Phone = req.Phone?.Trim(), Fax = req.Fax?.Trim(),
        Address = req.Address?.Trim(), NpwpNo = req.NpwpNo?.Trim(), BankAccountNo = req.BankAccountNo?.Trim(),
        BankInformation = req.BankInformation?.Trim(), BeneficiaryName = req.BeneficiaryName?.Trim(),
        req.ParentAgentId, req.ParentEffectiveDate, HierarchyLevel = req.HierarchyLevel < 1 ? 1 : req.HierarchyLevel,
        req.IsGroup, Depth = depth, req.DepartmentId,
        req.BitIsAgentBank, req.BitIsAgentCsr, req.BitAllowedFifo, req.EnableTransaction,
        req.BitPpn, req.BitPph23, req.Pph23Percent, req.BitPph21, req.BitNotActive,
        req.JoinDate, WaperdNo = req.WaperdNo?.Trim(), req.WaperdExpiredDate,
        AajiNo = req.AajiNo?.Trim(), req.AajiExpiredDate, Description = req.Description?.Trim(), User = user
    };

    private async Task<MiAgentDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<AgentRow>(new CommandDefinition("""
            SELECT a.*, pa.Code AS ParentAgentCode, pa.Name AS ParentAgentName, d.Code AS DepartmentCode,
                   (SELECT COUNT(1) FROM dbo.MI_Agents c WHERE c.ParentAgentId = a.Id AND c.IsDeleted = 0) AS ChildCount
            FROM dbo.MI_Agents a
            LEFT JOIN dbo.MI_Agents pa ON pa.Id = a.ParentAgentId
            LEFT JOIN dbo.MI_Departments d ON d.Id = a.DepartmentId
            WHERE a.Id = @Id AND a.IsDeleted = 0;
            """, new { Id = id }, tx, cancellationToken: ct)) ?? throw new NotFoundException("Agent not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiAgentDto MapRow(AgentRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.Code, r.Name, r.TypeCode, r.BusinessType, r.MFeeMethod, r.SharingFeeCalculation, r.AgentFeePercent,
        r.Email, r.Phone, r.Fax, r.Address, r.NpwpNo, r.BankAccountNo, r.BankInformation, r.BeneficiaryName,
        r.ParentAgentId, r.ParentAgentCode, r.ParentAgentName, r.ParentEffectiveDate, r.HierarchyLevel, r.IsGroup, r.Depth,
        r.DepartmentId, r.DepartmentCode, r.BitIsAgentBank, r.BitIsAgentCsr, r.BitAllowedFifo, r.EnableTransaction,
        r.BitPpn, r.BitPph23, r.Pph23Percent, r.BitPph21, r.BitNotActive, r.JoinDate, r.WaperdNo, r.WaperdExpiredDate,
        r.AajiNo, r.AajiExpiredDate, r.Description, r.ChildCount,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks, r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class AgentRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string TypeCode { get; set; } = string.Empty;
        public string BusinessType { get; set; } = string.Empty;
        public string MFeeMethod { get; set; } = string.Empty;
        public string SharingFeeCalculation { get; set; } = string.Empty;
        public decimal AgentFeePercent { get; set; }
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public string? Fax { get; set; }
        public string? Address { get; set; }
        public string? NpwpNo { get; set; }
        public string? BankAccountNo { get; set; }
        public string? BankInformation { get; set; }
        public string? BeneficiaryName { get; set; }
        public Guid? ParentAgentId { get; set; }
        public string? ParentAgentCode { get; set; }
        public string? ParentAgentName { get; set; }
        public DateOnly? ParentEffectiveDate { get; set; }
        public int HierarchyLevel { get; set; }
        public bool IsGroup { get; set; }
        public int Depth { get; set; }
        public Guid? DepartmentId { get; set; }
        public string? DepartmentCode { get; set; }
        public bool BitIsAgentBank { get; set; }
        public bool BitIsAgentCsr { get; set; }
        public bool BitAllowedFifo { get; set; }
        public bool EnableTransaction { get; set; }
        public bool BitPpn { get; set; }
        public bool BitPph23 { get; set; }
        public decimal Pph23Percent { get; set; }
        public bool BitPph21 { get; set; }
        public bool BitNotActive { get; set; }
        public DateOnly? JoinDate { get; set; }
        public string? WaperdNo { get; set; }
        public DateOnly? WaperdExpiredDate { get; set; }
        public string? AajiNo { get; set; }
        public DateOnly? AajiExpiredDate { get; set; }
        public string? Description { get; set; }
        public int ChildCount { get; set; }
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
// 7. Agent Fee Setup Repository (MI_AgentFeeSetups)
// =============================================================================
public sealed class MiAgentFeeSetupRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_AgentFeeSetups";
    public const string MenuCode = "MI_AGENT_FEES";

    public static void ValidateRequest(UpsertMiAgentFeeSetupRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.TypeTrx)) throw new ValidationException("Transaction Type (TypeTrx) is required.");
        if (string.IsNullOrWhiteSpace(req.FeeType)) throw new ValidationException("Fee Type is required.");
        if (req.RangeTo.HasValue && req.RangeTo.Value < req.RangeFrom)
            throw new ValidationException("Range To cannot be less than Range From.");
        if (string.Equals(req.FeeType, "Amortization", StringComparison.OrdinalIgnoreCase) && !req.DateAmortize.HasValue)
            throw new ValidationException("Amortization End Date (DateAmortize) is required for Amortization fee type.");
        if ((string.Equals(req.FeeType, "Tiering", StringComparison.OrdinalIgnoreCase) || string.Equals(req.FeeType, "Progressive", StringComparison.OrdinalIgnoreCase))
            && req.MiFeePercent <= 0)
            throw new ValidationException("MI Fee Percent must be greater than 0 for Tiering / Progressive fee types.");
        if (string.Equals(req.FeeType, "FlatAmount", StringComparison.OrdinalIgnoreCase) && req.MiFeeAmount <= 0)
            throw new ValidationException("MI Fee Amount must be greater than 0 for Flat Amount fee type.");
    }

    public async Task<MiListResultDto<MiAgentFeeSetupDto>> GetListAsync(
        ApprovalStatus? status, Guid? agentId, Guid? fundId, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "afs.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND afs.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (agentId.HasValue) { where += " AND afs.AgentId = @AgentId"; param.Add("AgentId", agentId.Value); }
        if (fundId.HasValue) { where += " AND afs.FundId = @FundId"; param.Add("FundId", fundId.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (a.Code LIKE @Search OR f.Code LIKE @Search OR afs.TypeTrx LIKE @Search OR afs.PksNumber LIKE @Search OR afs.DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_AgentFeeSetups afs INNER JOIN dbo.MI_Funds f ON f.Id = afs.FundId INNER JOIN dbo.MI_Agents a ON a.Id = afs.AgentId WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<AgentFeeRow>(new CommandDefinition($"""
            SELECT afs.*, f.Code AS FundCode, f.Name AS FundName, a.Code AS AgentCode, a.Name AS AgentName
            FROM dbo.MI_AgentFeeSetups afs
            INNER JOIN dbo.MI_Funds f ON f.Id = afs.FundId
            INNER JOIN dbo.MI_Agents a ON a.Id = afs.AgentId
            WHERE {where}
            ORDER BY afs.EffectiveDate DESC, a.Code ASC, f.Code ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, param, cancellationToken: ct))).ToList();

        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiAgentFeeSetupDto>(
            new PagedResponse<MiAgentFeeSetupDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<MiAgentFeeSetupDto> CreateAsync(UpsertMiAgentFeeSetupRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var docNo = await sequenceService.NextAsync("MI_AFS", "AFS", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_AgentFeeSetups
                (Id, DocumentNumber, EffectiveDate, FundId, AgentId, TypeTrx, FeeType, DateAmortize, RangeFrom, RangeTo,
                 MiFeePercent, MiFeeAmount, OjkFee, PksNumber, MinimumDays, Remarks,
                 ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocNo, @EffectiveDate, @FundId, @AgentId, @TypeTrx, @FeeType, @DateAmortize, @RangeFrom, @RangeTo,
                 @MiFeePercent, @MiFeeAmount, @OjkFee, @PksNumber, @MinimumDays, @Remarks,
                 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new
        {
            Id = id, DocNo = docNo, req.EffectiveDate, req.FundId, req.AgentId, TypeTrx = req.TypeTrx.Trim(), FeeType = req.FeeType.Trim(),
            req.DateAmortize, req.RangeFrom, req.RangeTo, req.MiFeePercent, req.MiFeeAmount, req.OjkFee,
            PksNumber = req.PksNumber?.Trim(), req.MinimumDays, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system"
        }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Agent Fee {req.TypeTrx.Trim()} ({req.EffectiveDate:yyyy-MM-dd})", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiAgentFeeSetupDto> UpdateAsync(Guid id, UpsertMiAgentFeeSetupRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_AgentFeeSetups WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Agent Fee Setup not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' Agent Fee Setups can be edited.");

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_AgentFeeSetups SET
                EffectiveDate = @EffectiveDate, FundId = @FundId, AgentId = @AgentId, TypeTrx = @TypeTrx, FeeType = @FeeType,
                DateAmortize = @DateAmortize, RangeFrom = @RangeFrom, RangeTo = @RangeTo, MiFeePercent = @MiFeePercent,
                MiFeeAmount = @MiFeeAmount, OjkFee = @OjkFee, PksNumber = @PksNumber, MinimumDays = @MinimumDays,
                Remarks = @Remarks, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
            WHERE Id = @Id;
            """, new
        {
            Id = id, req.EffectiveDate, req.FundId, req.AgentId, TypeTrx = req.TypeTrx.Trim(), FeeType = req.FeeType.Trim(),
            req.DateAmortize, req.RangeFrom, req.RangeTo, req.MiFeePercent, req.MiFeeAmount, req.OjkFee,
            PksNumber = req.PksNumber?.Trim(), req.MinimumDays, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system"
        }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_AgentFeeSetups WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Agent Fee Setup not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' Agent Fee Setups can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_AgentFeeSetups SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiAgentFeeSetupDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, string ACode, string FCode)>(new CommandDefinition("SELECT afs.DocumentNumber, a.Code AS ACode, f.Code AS FCode FROM dbo.MI_AgentFeeSetups afs INNER JOIN dbo.MI_Agents a ON a.Id = afs.AgentId INNER JOIN dbo.MI_Funds f ON f.Id = afs.FundId WHERE afs.Id = @Id AND afs.IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Agent Fee Setup not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Agent Fee {m.ACode} / {m.FCode}", null), remarks, ct);
                break;
            case "approve": await approvalEngine.ApproveAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct); break;
            case "reject": await approvalEngine.RejectAsync(scope.Connection, scope.Transaction, TableName, id, remarks ?? string.Empty, ct); break;
            case "void": await approvalEngine.VoidAsync(scope.Connection, scope.Transaction, TableName, id, remarks ?? string.Empty, ct); break;
            default: throw new ValidationException($"Unsupported action '{action}'.");
        }
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiBulkActionResultDto> BulkActionAsync(MiBulkActionRequest req, CancellationToken ct = default)
    {
        var r = await approvalEngine.BulkActionAsync(TableName, req.Ids, req.Action, req.Remarks, async (conn, tx, id, token) =>
        {
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string ACode, string FCode)>(new CommandDefinition("SELECT afs.DocumentNumber, a.Code AS ACode, f.Code AS FCode FROM dbo.MI_AgentFeeSetups afs INNER JOIN dbo.MI_Agents a ON a.Id = afs.AgentId INNER JOIN dbo.MI_Funds f ON f.Id = afs.FundId WHERE afs.Id = @Id AND afs.IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Agent Fee Setup not found.");
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Agent Fee {m.ACode} / {m.FCode}", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    private async Task<MiAgentFeeSetupDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<AgentFeeRow>(new CommandDefinition("SELECT afs.*, f.Code AS FundCode, f.Name AS FundName, a.Code AS AgentCode, a.Name AS AgentName FROM dbo.MI_AgentFeeSetups afs INNER JOIN dbo.MI_Funds f ON f.Id = afs.FundId INNER JOIN dbo.MI_Agents a ON a.Id = afs.AgentId WHERE afs.Id = @Id AND afs.IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Agent Fee Setup not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiAgentFeeSetupDto MapRow(AgentFeeRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.EffectiveDate, r.FundId, r.FundCode, r.FundName, r.AgentId, r.AgentCode, r.AgentName,
        r.TypeTrx, r.FeeType, r.DateAmortize, r.RangeFrom, r.RangeTo, r.MiFeePercent, r.MiFeeAmount, r.OjkFee,
        r.PksNumber, r.MinimumDays, r.Remarks, (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks, r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class AgentFeeRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public DateOnly EffectiveDate { get; set; }
        public Guid FundId { get; set; }
        public string FundCode { get; set; } = string.Empty;
        public string FundName { get; set; } = string.Empty;
        public Guid AgentId { get; set; }
        public string AgentCode { get; set; } = string.Empty;
        public string AgentName { get; set; } = string.Empty;
        public string TypeTrx { get; set; } = string.Empty;
        public string FeeType { get; set; } = string.Empty;
        public DateOnly? DateAmortize { get; set; }
        public decimal RangeFrom { get; set; }
        public decimal? RangeTo { get; set; }
        public decimal MiFeePercent { get; set; }
        public decimal MiFeeAmount { get; set; }
        public decimal OjkFee { get; set; }
        public string? PksNumber { get; set; }
        public int MinimumDays { get; set; }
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

// =============================================================================
// 8. Parent Agent Movement Repository (MI_ParentAgentMovements + Auto-Sync)
// =============================================================================
public sealed class MiParentAgentMovementRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_ParentAgentMovements";
    public const string MenuCode = "MI_PARENT_AGENT_MOVEMENTS";

    public async Task<MiListResultDto<MiParentAgentMovementDto>> GetListAsync(
        ApprovalStatus? status, Guid? agentId, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "pm.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND pm.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (agentId.HasValue) { where += " AND pm.AgentId = @AgentId"; param.Add("AgentId", agentId.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (a.Code LIKE @Search OR np.Code LIKE @Search OR pm.Memo LIKE @Search OR pm.DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_ParentAgentMovements pm INNER JOIN dbo.MI_Agents a ON a.Id = pm.AgentId INNER JOIN dbo.MI_Agents np ON np.Id = pm.NewParentAgentId WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<MovementRow>(new CommandDefinition($"""
            SELECT pm.*, a.Code AS AgentCode, a.Name AS AgentName,
                   op.Code AS OldParentAgentCode, op.Name AS OldParentAgentName,
                   np.Code AS NewParentAgentCode, np.Name AS NewParentAgentName
            FROM dbo.MI_ParentAgentMovements pm
            INNER JOIN dbo.MI_Agents a ON a.Id = pm.AgentId
            LEFT JOIN dbo.MI_Agents op ON op.Id = pm.OldParentAgentId
            INNER JOIN dbo.MI_Agents np ON np.Id = pm.NewParentAgentId
            WHERE {where}
            ORDER BY pm.MovementDate DESC, pm.CreatedAt DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, param, cancellationToken: ct))).ToList();

        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiParentAgentMovementDto>(
            new PagedResponse<MiParentAgentMovementDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<MiParentAgentMovementDto> CreateAsync(UpsertMiParentAgentMovementRequest req, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await MiAgentRepository.EnsureNoCycleAsync(scope.Connection, scope.Transaction, req.AgentId, req.NewParentAgentId, ct);

        var oldParentId = await scope.Connection.QueryFirstOrDefaultAsync<Guid?>(new CommandDefinition("SELECT ParentAgentId FROM dbo.MI_Agents WHERE Id = @Id AND IsDeleted = 0;", new { Id = req.AgentId }, scope.Transaction, cancellationToken: ct));
        var docNo = await sequenceService.NextAsync("MI_PAM", "PAM", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var user = currentUser.Username ?? "system";

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_ParentAgentMovements
                (Id, DocumentNumber, MovementDate, AgentId, OldParentAgentId, NewParentAgentId, Memo, IsApplied,
                 ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocNo, @MovementDate, @AgentId, @OldParentAgentId, @NewParentAgentId, @Memo, 0,
                 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, DocNo = docNo, req.MovementDate, req.AgentId, OldParentAgentId = oldParentId, req.NewParentAgentId, Memo = req.Memo?.Trim(), User = user }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
        {
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Parent Movement {docNo}", null), null, ct);
            var st = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_ParentAgentMovements WHERE Id = @Id;", new { Id = id }, scope.Transaction, cancellationToken: ct));
            if (st == (int)ApprovalStatus.Approved)
                await DapperApprovalEngine.ApplyParentAgentMovementAsync(scope.Connection, scope.Transaction, id, user, ct);
        }

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiParentAgentMovementDto> UpdateAsync(Guid id, UpsertMiParentAgentMovementRequest req, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_ParentAgentMovements WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Parent Agent Movement not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' movement requests can be edited.");
        await MiAgentRepository.EnsureNoCycleAsync(scope.Connection, scope.Transaction, req.AgentId, req.NewParentAgentId, ct);

        var oldParentId = await scope.Connection.QueryFirstOrDefaultAsync<Guid?>(new CommandDefinition("SELECT ParentAgentId FROM dbo.MI_Agents WHERE Id = @Id AND IsDeleted = 0;", new { Id = req.AgentId }, scope.Transaction, cancellationToken: ct));
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_ParentAgentMovements
            SET MovementDate = @MovementDate, AgentId = @AgentId, OldParentAgentId = @OldParentAgentId,
                NewParentAgentId = @NewParentAgentId, Memo = @Memo, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
            WHERE Id = @Id;
            """, new { Id = id, req.MovementDate, req.AgentId, OldParentAgentId = oldParentId, req.NewParentAgentId, Memo = req.Memo?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_ParentAgentMovements WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Parent Agent Movement not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' movement requests can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_ParentAgentMovements SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiParentAgentMovementDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var user = currentUser.Username ?? "system";
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, string ACode, string NCode)>(new CommandDefinition("SELECT pm.DocumentNumber, a.Code AS ACode, np.Code AS NCode FROM dbo.MI_ParentAgentMovements pm INNER JOIN dbo.MI_Agents a ON a.Id = pm.AgentId INNER JOIN dbo.MI_Agents np ON np.Id = pm.NewParentAgentId WHERE pm.Id = @Id AND pm.IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Parent Agent Movement not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Move {m.ACode} -> {m.NCode}", null), remarks, ct);
                break;
            case "approve":
                await approvalEngine.ApproveAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
                break;
            case "reject":
                await approvalEngine.RejectAsync(scope.Connection, scope.Transaction, TableName, id, remarks ?? string.Empty, ct);
                break;
            case "void":
                await approvalEngine.VoidAsync(scope.Connection, scope.Transaction, TableName, id, remarks ?? string.Empty, ct);
                break;
            default:
                throw new ValidationException($"Unsupported action '{action}'.");
        }

        // If the document reached Approved status, apply the hierarchy move atomically
        var newStatus = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_ParentAgentMovements WHERE Id = @Id;", new { Id = id }, scope.Transaction, cancellationToken: ct));
        if (newStatus == (int)ApprovalStatus.Approved)
        {
            await DapperApprovalEngine.ApplyParentAgentMovementAsync(scope.Connection, scope.Transaction, id, user, ct);
        }

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiBulkActionResultDto> BulkActionAsync(MiBulkActionRequest req, CancellationToken ct = default)
    {
        var r = await approvalEngine.BulkActionAsync(TableName, req.Ids, req.Action, req.Remarks, async (conn, tx, id, token) =>
        {
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string ACode, string NCode)>(new CommandDefinition("SELECT pm.DocumentNumber, a.Code AS ACode, np.Code AS NCode FROM dbo.MI_ParentAgentMovements pm INNER JOIN dbo.MI_Agents a ON a.Id = pm.AgentId INNER JOIN dbo.MI_Agents np ON np.Id = pm.NewParentAgentId WHERE pm.Id = @Id AND pm.IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Movement not found.");
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Move {m.ACode} -> {m.NCode}", null);
        }, null, ct);

        // Apply hierarchy updates for any movement that transitioned to Approved
        var approvedIds = r.Results.Where(x => x.Success && x.NewStatus == ApprovalStatus.Approved).Select(x => x.Id).ToList();
        if (approvedIds.Count > 0)
        {
            await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
            var user = currentUser.Username ?? "system";
            foreach (var id in approvedIds)
                await DapperApprovalEngine.ApplyParentAgentMovementAsync(conn, null, id, user, ct);
        }

        return MiRepositoryHelpers.MapBulkResult(r);
    }

    private async Task<MiParentAgentMovementDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<MovementRow>(new CommandDefinition("""
            SELECT pm.*, a.Code AS AgentCode, a.Name AS AgentName,
                   op.Code AS OldParentAgentCode, op.Name AS OldParentAgentName,
                   np.Code AS NewParentAgentCode, np.Name AS NewParentAgentName
            FROM dbo.MI_ParentAgentMovements pm
            INNER JOIN dbo.MI_Agents a ON a.Id = pm.AgentId
            LEFT JOIN dbo.MI_Agents op ON op.Id = pm.OldParentAgentId
            INNER JOIN dbo.MI_Agents np ON np.Id = pm.NewParentAgentId
            WHERE pm.Id = @Id AND pm.IsDeleted = 0;
            """, new { Id = id }, tx, cancellationToken: ct)) ?? throw new NotFoundException("Parent Agent Movement not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiParentAgentMovementDto MapRow(MovementRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.MovementDate, r.AgentId, r.AgentCode, r.AgentName,
        r.OldParentAgentId, r.OldParentAgentCode, r.OldParentAgentName,
        r.NewParentAgentId, r.NewParentAgentCode, r.NewParentAgentName, r.Memo, r.IsApplied,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks, r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class MovementRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public DateOnly MovementDate { get; set; }
        public Guid AgentId { get; set; }
        public string AgentCode { get; set; } = string.Empty;
        public string AgentName { get; set; } = string.Empty;
        public Guid? OldParentAgentId { get; set; }
        public string? OldParentAgentCode { get; set; }
        public string? OldParentAgentName { get; set; }
        public Guid NewParentAgentId { get; set; }
        public string NewParentAgentCode { get; set; } = string.Empty;
        public string NewParentAgentName { get; set; } = string.Empty;
        public string? Memo { get; set; }
        public bool IsApplied { get; set; }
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
