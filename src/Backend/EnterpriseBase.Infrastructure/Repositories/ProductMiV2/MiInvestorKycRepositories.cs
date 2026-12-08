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
// 4. Direct Investor Master KYC Repository (MI_FundClientMasters + 4 Children)
// =============================================================================
public sealed class MiFundClientMasterRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_FundClientMasters";
    public const string MenuCode = "MI_FUND_CLIENTS";

    public static void ValidateRequest(UpsertMiFundClientMasterRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.ClientCode))
            throw new ValidationException("Client Code is required.");
        if (req.InvestorType is not (1 or 2))
            throw new ValidationException("Investor Type must be 1 (Individual) or 2 (Institution).");

        if (req.InvestorType == 1)
        {
            if (string.IsNullOrWhiteSpace(req.FirstName) && string.IsNullOrWhiteSpace(req.Name))
                throw new ValidationException("Individual Investor requires First Name (or Full Name).");
        }
        else
        {
            if (string.IsNullOrWhiteSpace(req.CompanyName) && string.IsNullOrWhiteSpace(req.Name))
                throw new ValidationException("Institution Investor requires Company Name.");
        }
    }

    public static string ResolveDisplayName(UpsertMiFundClientMasterRequest req)
    {
        if (req.InvestorType == 1)
        {
            var joined = string.Join(" ", new[] { req.FirstName, req.MiddleName, req.LastName }
                .Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s!.Trim()));
            return !string.IsNullOrWhiteSpace(joined) ? joined : (req.Name ?? string.Empty).Trim();
        }
        return !string.IsNullOrWhiteSpace(req.CompanyName) ? req.CompanyName.Trim() : (req.Name ?? string.Empty).Trim();
    }

    public async Task<MiListResultDto<MiFundClientMasterDto>> GetListAsync(
        ApprovalStatus? status, int? investorType, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (investorType.HasValue) { where += " AND InvestorType = @InvestorType"; param.Add("InvestorType", investorType.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (ClientCode LIKE @Search OR Name LIKE @Search OR Sid LIKE @Search OR Npwp LIKE @Search OR IdentityNumber LIKE @Search OR DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_FundClientMasters WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<MasterRow>(new CommandDefinition($"""
            SELECT * FROM dbo.MI_FundClientMasters WHERE {where}
            ORDER BY CreatedAt DESC, ClientCode ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, param, cancellationToken: ct))).ToList();

        var ids = rows.Select(r => r.Id).ToArray();
        var (accMap, bankMap, partyMap, ansMap) = await LoadChildrenMapsAsync(conn, null, ids, ct);
        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiFundClientMasterDto>(
            new PagedResponse<MiFundClientMasterDto>
            {
                Items = rows.Select(r => MapRow(r,
                    accMap.GetValueOrDefault(r.Id) ?? [],
                    bankMap.GetValueOrDefault(r.Id) ?? [],
                    partyMap.GetValueOrDefault(r.Id) ?? [],
                    ansMap.GetValueOrDefault(r.Id) ?? [],
                    r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(),
                Page = p, PageSize = ps, TotalCount = total
            },
            counts, reqApp, stepCnt);
    }

    public async Task<MiFundClientMasterDto> CreateAsync(UpsertMiFundClientMasterRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        var code = req.ClientCode.Trim().ToUpperInvariant();
        var displayName = ResolveDisplayName(req);

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM dbo.MI_FundClientMasters WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND ClientCode = @Code;",
            new { Code = code }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException($"Client Code '{code}' already exists.");

        var docNo = await sequenceService.NextAsync("MI_FCM", "FCM", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var user = currentUser.Username ?? "system";

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_FundClientMasters (
                Id, DocumentNumber, ClientCode, OldClientCode, Name, InvestorType, ClientCategoryCode, InternalCategoryCode,
                Sid, Npwp, NpwpRegistrationDate, CountryCode, NationalityCode, ProvinceCode, CityCode,
                Email, MobilePhone, HomePhone, OfficePhone, Fax,
                FirstName, MiddleName, LastName, BirthPlace, BirthDate, GenderCode, MaritalStatusCode, ReligionCode,
                EducationCode, OccupationCode, OtherOccupation, IncomeRangeCode, SourceOfFundCode, InvestmentObjectiveCode,
                IdentityTypeCode, IdentityNumber, IdentityExpiredDate, IdentityAddress, DomicileAddress, SpouseName, MotherMaidenName,
                CompanyName, CompanyTypeCode, CharacteristicCode, LineOfBusinessCode, DomicileTypeCode,
                NibNumber, SiupNo, SiupExpiredDate, SkdNo, SkdExpiredDate, ArticlesOfAssocNo, EstablishedDate, EstablishedPlace,
                Asset1Year, Profit1Year, CompanyAddress,
                IsPep, PepRelationCode, PepName, IsFaceToFace, ReferralCode,
                FatcaStatusCode, FatcaCrsCode, TinNumber, TinIssuanceCountry, GiinNumber,
                SubstantialUsOwnerName, SubstantialUsOwnerAddress, SubstantialUsOwnerTin,
                KycAmendmentDate, Remarks,
                ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted
            ) VALUES (
                @Id, @DocNo, @ClientCode, @OldClientCode, @Name, @InvestorType, @ClientCategoryCode, @InternalCategoryCode,
                @Sid, @Npwp, @NpwpRegistrationDate, @CountryCode, @NationalityCode, @ProvinceCode, @CityCode,
                @Email, @MobilePhone, @HomePhone, @OfficePhone, @Fax,
                @FirstName, @MiddleName, @LastName, @BirthPlace, @BirthDate, @GenderCode, @MaritalStatusCode, @ReligionCode,
                @EducationCode, @OccupationCode, @OtherOccupation, @IncomeRangeCode, @SourceOfFundCode, @InvestmentObjectiveCode,
                @IdentityTypeCode, @IdentityNumber, @IdentityExpiredDate, @IdentityAddress, @DomicileAddress, @SpouseName, @MotherMaidenName,
                @CompanyName, @CompanyTypeCode, @CharacteristicCode, @LineOfBusinessCode, @DomicileTypeCode,
                @NibNumber, @SiupNo, @SiupExpiredDate, @SkdNo, @SkdExpiredDate, @ArticlesOfAssocNo, @EstablishedDate, @EstablishedPlace,
                @Asset1Year, @Profit1Year, @CompanyAddress,
                @IsPep, @PepRelationCode, @PepName, @IsFaceToFace, @ReferralCode,
                @FatcaStatusCode, @FatcaCrsCode, @TinNumber, @TinIssuanceCountry, @GiinNumber,
                @SubstantialUsOwnerName, @SubstantialUsOwnerAddress, @SubstantialUsOwnerTin,
                @KycAmendmentDate, @Remarks,
                0, 0, 0, SYSUTCDATETIME(), @User, 0
            );
            """, BuildParams(id, docNo, code, displayName, req, user), scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Investor {code} — {displayName}", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiFundClientMasterDto> UpdateAsync(Guid id, UpsertMiFundClientMasterRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        var code = req.ClientCode.Trim().ToUpperInvariant();
        var displayName = ResolveDisplayName(req);

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition(
            "SELECT ApprovalStatus FROM dbo.MI_FundClientMasters WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Investor Master not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' Investors can be edited.");

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_FundClientMasters SET
                ClientCode = @ClientCode, OldClientCode = @OldClientCode, Name = @Name, InvestorType = @InvestorType,
                ClientCategoryCode = @ClientCategoryCode, InternalCategoryCode = @InternalCategoryCode,
                Sid = @Sid, Npwp = @Npwp, NpwpRegistrationDate = @NpwpRegistrationDate,
                CountryCode = @CountryCode, NationalityCode = @NationalityCode, ProvinceCode = @ProvinceCode, CityCode = @CityCode,
                Email = @Email, MobilePhone = @MobilePhone, HomePhone = @HomePhone, OfficePhone = @OfficePhone, Fax = @Fax,
                FirstName = @FirstName, MiddleName = @MiddleName, LastName = @LastName, BirthPlace = @BirthPlace, BirthDate = @BirthDate,
                GenderCode = @GenderCode, MaritalStatusCode = @MaritalStatusCode, ReligionCode = @ReligionCode,
                EducationCode = @EducationCode, OccupationCode = @OccupationCode, OtherOccupation = @OtherOccupation,
                IncomeRangeCode = @IncomeRangeCode, SourceOfFundCode = @SourceOfFundCode, InvestmentObjectiveCode = @InvestmentObjectiveCode,
                IdentityTypeCode = @IdentityTypeCode, IdentityNumber = @IdentityNumber, IdentityExpiredDate = @IdentityExpiredDate,
                IdentityAddress = @IdentityAddress, DomicileAddress = @DomicileAddress, SpouseName = @SpouseName, MotherMaidenName = @MotherMaidenName,
                CompanyName = @CompanyName, CompanyTypeCode = @CompanyTypeCode, CharacteristicCode = @CharacteristicCode,
                LineOfBusinessCode = @LineOfBusinessCode, DomicileTypeCode = @DomicileTypeCode,
                NibNumber = @NibNumber, SiupNo = @SiupNo, SiupExpiredDate = @SiupExpiredDate, SkdNo = @SkdNo, SkdExpiredDate = @SkdExpiredDate,
                ArticlesOfAssocNo = @ArticlesOfAssocNo, EstablishedDate = @EstablishedDate, EstablishedPlace = @EstablishedPlace,
                Asset1Year = @Asset1Year, Profit1Year = @Profit1Year, CompanyAddress = @CompanyAddress,
                IsPep = @IsPep, PepRelationCode = @PepRelationCode, PepName = @PepName, IsFaceToFace = @IsFaceToFace, ReferralCode = @ReferralCode,
                FatcaStatusCode = @FatcaStatusCode, FatcaCrsCode = @FatcaCrsCode, TinNumber = @TinNumber,
                TinIssuanceCountry = @TinIssuanceCountry, GiinNumber = @GiinNumber,
                SubstantialUsOwnerName = @SubstantialUsOwnerName, SubstantialUsOwnerAddress = @SubstantialUsOwnerAddress, SubstantialUsOwnerTin = @SubstantialUsOwnerTin,
                KycAmendmentDate = @KycAmendmentDate, Remarks = @Remarks,
                UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
            WHERE Id = @Id;
            """, BuildParams(id, string.Empty, code, displayName, req, currentUser.Username ?? "system"), scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    // ---- Child 1: Sub-Account / IFUA ----
    public async Task<MiFundClientAccountDto> AddAccountAsync(Guid masterId, UpsertMiFundClientAccountRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.AccountCode)) throw new ValidationException("Account Code is required.");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await EnsureMasterExistsAsync(scope.Connection, scope.Transaction, masterId, ct);
        var id = Guid.NewGuid();
        var user = currentUser.Username ?? "system";
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_FundClientAccounts
                (Id, FundClientMasterId, AccountCode, IfuaCode, AgentId, OpeningDateSinvest, BitIsSuspend,
                 CantSubscription, CantRedemption, CantSwitching, DormantDate, StatusApuppt, Remarks, CreatedAt, CreatedBy)
            VALUES
                (@Id, @MasterId, @AccountCode, @IfuaCode, @AgentId, @OpeningDateSinvest, @BitIsSuspend,
                 @CantSubscription, @CantRedemption, @CantSwitching, @DormantDate, @StatusApuppt, @Remarks, SYSUTCDATETIME(), @User);
            """, new
        {
            Id = id, MasterId = masterId, AccountCode = req.AccountCode.Trim().ToUpperInvariant(),
            IfuaCode = req.IfuaCode?.Trim(), req.AgentId, req.OpeningDateSinvest, req.BitIsSuspend,
            req.CantSubscription, req.CantRedemption, req.CantSwitching, req.DormantDate,
            StatusApuppt = req.StatusApuppt?.Trim(), Remarks = req.Remarks?.Trim(), User = user
        }, scope.Transaction, cancellationToken: ct));

        var dto = await scope.Connection.QueryFirstAsync<MiFundClientAccountDto>(new CommandDefinition("""
            SELECT a.Id, a.FundClientMasterId, a.AccountCode, a.IfuaCode, a.AgentId, ag.Code AS AgentCode,
                   a.OpeningDateSinvest, a.BitIsSuspend, a.CantSubscription, a.CantRedemption, a.CantSwitching,
                   a.DormantDate, a.StatusApuppt, a.Remarks, a.CreatedAt, a.CreatedBy
            FROM dbo.MI_FundClientAccounts a LEFT JOIN dbo.MI_Agents ag ON ag.Id = a.AgentId WHERE a.Id = @Id;
            """, new { Id = id }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAccountAsync(Guid masterId, Guid accountId, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM dbo.MI_FundClientAccounts WHERE Id = @Id AND FundClientMasterId = @MasterId;",
            new { Id = accountId, MasterId = masterId }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    // ---- Child 2: Bank Accounts ----
    public async Task<MiFundClientBankDto> AddBankAsync(Guid masterId, UpsertMiFundClientBankRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.AccountNo) || string.IsNullOrWhiteSpace(req.AccountName))
            throw new ValidationException("Bank Account No and Account Name are required.");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await EnsureMasterExistsAsync(scope.Connection, scope.Transaction, masterId, ct);
        if (req.BitIsDefault)
            await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_FundClientBanks SET BitIsDefault = 0 WHERE FundClientMasterId = @MasterId;", new { MasterId = masterId }, scope.Transaction, cancellationToken: ct));

        var id = Guid.NewGuid();
        var user = currentUser.Username ?? "system";
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_FundClientBanks
                (Id, FundClientMasterId, BankBranchId, BankBranchName, CurrencyId, AccountNo, AccountName, AccountType, BitIsDefault, IsActive, CreatedAt, CreatedBy)
            VALUES
                (@Id, @MasterId, @BankBranchId, @BankBranchName, @CurrencyId, @AccountNo, @AccountName, @AccountType, @BitIsDefault, @IsActive, SYSUTCDATETIME(), @User);
            """, new
        {
            Id = id, MasterId = masterId, req.BankBranchId, BankBranchName = req.BankBranchName?.Trim(),
            req.CurrencyId, AccountNo = req.AccountNo.Trim(), AccountName = req.AccountName.Trim(),
            AccountType = req.AccountType?.Trim(), req.BitIsDefault, req.IsActive, User = user
        }, scope.Transaction, cancellationToken: ct));

        var dto = await scope.Connection.QueryFirstAsync<MiFundClientBankDto>(new CommandDefinition("""
            SELECT b.Id, b.FundClientMasterId, b.BankBranchId, bb.Code AS BankBranchCode,
                   COALESCE(b.BankBranchName, bb.Name) AS BankBranchName, b.CurrencyId, c.Code AS CurrencyCode,
                   b.AccountNo, b.AccountName, b.AccountType, b.BitIsDefault, b.IsActive, b.CreatedAt, b.CreatedBy
            FROM dbo.MI_FundClientBanks b
            INNER JOIN dbo.MI_Currencies c ON c.Id = b.CurrencyId
            LEFT JOIN dbo.MI_BankBranches bb ON bb.Id = b.BankBranchId
            WHERE b.Id = @Id;
            """, new { Id = id }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteBankAsync(Guid masterId, Guid bankId, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM dbo.MI_FundClientBanks WHERE Id = @Id AND FundClientMasterId = @MasterId;",
            new { Id = bankId, MasterId = masterId }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    // ---- Child 3: Parties (Shareholder / BOD / AuthorizedOfficer / BeneficialOwner / Heir) ----
    public async Task<MiFundClientPartyDto> AddPartyAsync(Guid masterId, UpsertMiFundClientPartyRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.PartyRole) || string.IsNullOrWhiteSpace(req.FullName))
            throw new ValidationException("Party Role and Full Name are required.");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await EnsureMasterExistsAsync(scope.Connection, scope.Transaction, masterId, ct);
        var id = Guid.NewGuid();
        var user = currentUser.Username ?? "system";
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_FundClientParties
                (Id, FundClientMasterId, PartyRole, FullName, JobPosition, IdentityTypeCode, IdentityNumber, IdentityExpiredDate,
                 NpwpNo, NationalityCode, OwnershipPercent, RelationshipCode, Email, Phone, Address, CreatedAt, CreatedBy)
            VALUES
                (@Id, @MasterId, @PartyRole, @FullName, @JobPosition, @IdentityTypeCode, @IdentityNumber, @IdentityExpiredDate,
                 @NpwpNo, @NationalityCode, @OwnershipPercent, @RelationshipCode, @Email, @Phone, @Address, SYSUTCDATETIME(), @User);
            """, new
        {
            Id = id, MasterId = masterId, PartyRole = req.PartyRole.Trim(), FullName = req.FullName.Trim(),
            JobPosition = req.JobPosition?.Trim(), IdentityTypeCode = req.IdentityTypeCode?.Trim(),
            IdentityNumber = req.IdentityNumber?.Trim(), req.IdentityExpiredDate, NpwpNo = req.NpwpNo?.Trim(),
            NationalityCode = req.NationalityCode?.Trim(), req.OwnershipPercent, RelationshipCode = req.RelationshipCode?.Trim(),
            Email = req.Email?.Trim(), Phone = req.Phone?.Trim(), Address = req.Address?.Trim(), User = user
        }, scope.Transaction, cancellationToken: ct));

        var dto = await scope.Connection.QueryFirstAsync<MiFundClientPartyDto>(new CommandDefinition(
            "SELECT * FROM dbo.MI_FundClientParties WHERE Id = @Id;", new { Id = id }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeletePartyAsync(Guid masterId, Guid partyId, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM dbo.MI_FundClientParties WHERE Id = @Id AND FundClientMasterId = @MasterId;",
            new { Id = partyId, MasterId = masterId }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    // ---- Child 4: Risk Questionnaire Answers + Auto Score & Risk Appetite Mapping ----
    public async Task<ClientRiskScoreSummaryDto> SaveRiskAnswersAsync(Guid masterId, SaveClientRiskAnswersRequest req, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var invType = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition(
            "SELECT InvestorType FROM dbo.MI_FundClientMasters WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = masterId }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Investor Master not found.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM dbo.MI_FundClientRiskAnswers WHERE FundClientMasterId = @MasterId;",
            new { MasterId = masterId }, scope.Transaction, cancellationToken: ct));

        var totalScore = 0;
        var user = currentUser.Username ?? "system";
        foreach (var entry in req.Answers)
        {
            var score = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition(
                "SELECT Score FROM dbo.MI_RiskQuestionnaireAnswers WHERE Id = @AnswerId AND QuestionnaireId = @QId;",
                new { entry.AnswerId, QId = entry.QuestionnaireId }, scope.Transaction, cancellationToken: ct))
                ?? throw new ValidationException("Invalid Risk Questionnaire Answer selected.");

            totalScore += score;
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO dbo.MI_FundClientRiskAnswers
                    (Id, FundClientMasterId, QuestionnaireId, AnswerId, ScoreSnapshot, AnsweredAt, AnsweredBy)
                VALUES (@Id, @MasterId, @QId, @AnswerId, @Score, SYSUTCDATETIME(), @User);
                """, new { Id = Guid.NewGuid(), MasterId = masterId, QId = entry.QuestionnaireId, entry.AnswerId, Score = score, User = user }, scope.Transaction, cancellationToken: ct));
        }

        var mapped = await scope.Connection.QueryFirstOrDefaultAsync<(string Code, string Label)>(new CommandDefinition("""
            SELECT TOP 1 RiskProfileCode AS Code, RiskProfileLabel AS Label
            FROM dbo.MI_RiskProfileScores
            WHERE IsDeleted = 0 AND ApprovalStatus = 2 AND InvestorType = @InvType
              AND @TotalScore BETWEEN FromValue AND ToValue
            ORDER BY FromValue ASC;
            """, new { InvType = invType, TotalScore = (decimal)totalScore }, scope.Transaction, cancellationToken: ct));

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_FundClientMasters
            SET TotalQuestionnaireScore = @TotalScore,
                InvestorRiskProfileCode = @RiskCode,
                UpdatedAt = SYSUTCDATETIME(),
                UpdatedBy = @User
            WHERE Id = @MasterId;
            """, new { MasterId = masterId, TotalScore = totalScore, RiskCode = string.IsNullOrEmpty(mapped.Code) ? null : mapped.Code, User = user }, scope.Transaction, cancellationToken: ct));

        var saved = (await scope.Connection.QueryAsync<MiFundClientRiskAnswerDto>(new CommandDefinition("""
            SELECT ra.Id, ra.FundClientMasterId, ra.QuestionnaireId, q.QuestionIdText,
                   ra.AnswerId, a.PrefixAnswer, a.AnswerIdText, ra.ScoreSnapshot, ra.AnsweredAt
            FROM dbo.MI_FundClientRiskAnswers ra
            INNER JOIN dbo.MI_RiskQuestionnaires q ON q.Id = ra.QuestionnaireId
            INNER JOIN dbo.MI_RiskQuestionnaireAnswers a ON a.Id = ra.AnswerId
            WHERE ra.FundClientMasterId = @MasterId
            ORDER BY q.PriorityNo ASC;
            """, new { MasterId = masterId }, scope.Transaction, cancellationToken: ct))).ToList();

        await scope.CommitAsync(ct);
        return new ClientRiskScoreSummaryDto(masterId, totalScore, string.IsNullOrEmpty(mapped.Code) ? null : mapped.Code, string.IsNullOrEmpty(mapped.Label) ? null : mapped.Label, saved);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition(
            "SELECT ApprovalStatus FROM dbo.MI_FundClientMasters WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Investor Master not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' Investors can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE dbo.MI_FundClientMasters SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;",
            new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiFundClientMasterDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, string ClientCode, string Name)>(new CommandDefinition(
                    "SELECT DocumentNumber, ClientCode, Name FROM dbo.MI_FundClientMasters WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Investor Master not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Investor {m.ClientCode} — {m.Name}", null), remarks, ct);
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
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string ClientCode, string Name)>(new CommandDefinition(
                "SELECT DocumentNumber, ClientCode, Name FROM dbo.MI_FundClientMasters WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Investor Master not found.");
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Investor {m.ClientCode} — {m.Name}", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    private static async Task EnsureMasterExistsAsync(IDbConnection conn, IDbTransaction tx, Guid masterId, CancellationToken ct)
    {
        var exists = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM dbo.MI_FundClientMasters WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = masterId }, tx, cancellationToken: ct));
        if (exists == 0) throw new NotFoundException("Investor Master not found.");
    }

    private static async Task<(
        Dictionary<Guid, IReadOnlyList<MiFundClientAccountDto>> Accounts,
        Dictionary<Guid, IReadOnlyList<MiFundClientBankDto>> Banks,
        Dictionary<Guid, IReadOnlyList<MiFundClientPartyDto>> Parties,
        Dictionary<Guid, IReadOnlyList<MiFundClientRiskAnswerDto>> Answers)>
        LoadChildrenMapsAsync(IDbConnection conn, IDbTransaction? tx, Guid[] ids, CancellationToken ct)
    {
        if (ids.Length == 0)
            return ([], [], [], []);

        const string sql = """
            SELECT a.Id, a.FundClientMasterId, a.AccountCode, a.IfuaCode, a.AgentId, ag.Code AS AgentCode,
                   a.OpeningDateSinvest, a.BitIsSuspend, a.CantSubscription, a.CantRedemption, a.CantSwitching,
                   a.DormantDate, a.StatusApuppt, a.Remarks, a.CreatedAt, a.CreatedBy
            FROM dbo.MI_FundClientAccounts a LEFT JOIN dbo.MI_Agents ag ON ag.Id = a.AgentId
            WHERE a.FundClientMasterId IN @Ids ORDER BY a.AccountCode ASC;

            SELECT b.Id, b.FundClientMasterId, b.BankBranchId, bb.Code AS BankBranchCode,
                   COALESCE(b.BankBranchName, bb.Name) AS BankBranchName, b.CurrencyId, c.Code AS CurrencyCode,
                   b.AccountNo, b.AccountName, b.AccountType, b.BitIsDefault, b.IsActive, b.CreatedAt, b.CreatedBy
            FROM dbo.MI_FundClientBanks b
            INNER JOIN dbo.MI_Currencies c ON c.Id = b.CurrencyId
            LEFT JOIN dbo.MI_BankBranches bb ON bb.Id = b.BankBranchId
            WHERE b.FundClientMasterId IN @Ids ORDER BY b.BitIsDefault DESC, b.AccountNo ASC;

            SELECT * FROM dbo.MI_FundClientParties WHERE FundClientMasterId IN @Ids ORDER BY PartyRole ASC, FullName ASC;

            SELECT ra.Id, ra.FundClientMasterId, ra.QuestionnaireId, q.QuestionIdText,
                   ra.AnswerId, a.PrefixAnswer, a.AnswerIdText, ra.ScoreSnapshot, ra.AnsweredAt
            FROM dbo.MI_FundClientRiskAnswers ra
            INNER JOIN dbo.MI_RiskQuestionnaires q ON q.Id = ra.QuestionnaireId
            INNER JOIN dbo.MI_RiskQuestionnaireAnswers a ON a.Id = ra.AnswerId
            WHERE ra.FundClientMasterId IN @Ids ORDER BY q.PriorityNo ASC;
            """;

        await using var multi = await conn.QueryMultipleAsync(new CommandDefinition(sql, new { Ids = ids }, tx, cancellationToken: ct));
        var accs = (await multi.ReadAsync<MiFundClientAccountDto>()).GroupBy(x => x.FundClientMasterId).ToDictionary(g => g.Key, g => (IReadOnlyList<MiFundClientAccountDto>)g.ToList());
        var banks = (await multi.ReadAsync<MiFundClientBankDto>()).GroupBy(x => x.FundClientMasterId).ToDictionary(g => g.Key, g => (IReadOnlyList<MiFundClientBankDto>)g.ToList());
        var parties = (await multi.ReadAsync<MiFundClientPartyDto>()).GroupBy(x => x.FundClientMasterId).ToDictionary(g => g.Key, g => (IReadOnlyList<MiFundClientPartyDto>)g.ToList());
        var ans = (await multi.ReadAsync<MiFundClientRiskAnswerDto>()).GroupBy(x => x.FundClientMasterId).ToDictionary(g => g.Key, g => (IReadOnlyList<MiFundClientRiskAnswerDto>)g.ToList());
        return (accs, banks, parties, ans);
    }

    private async Task<MiFundClientMasterDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<MasterRow>(new CommandDefinition(
            "SELECT * FROM dbo.MI_FundClientMasters WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Investor Master not found.");
        var (a, b, p, q) = await LoadChildrenMapsAsync(conn, tx, [id], ct);
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, a.GetValueOrDefault(id) ?? [], b.GetValueOrDefault(id) ?? [], p.GetValueOrDefault(id) ?? [], q.GetValueOrDefault(id) ?? [], canApp);
    }

    private static object BuildParams(Guid id, string docNo, string code, string displayName, UpsertMiFundClientMasterRequest r, string user) => new
    {
        Id = id, DocNo = docNo, ClientCode = code, OldClientCode = r.OldClientCode?.Trim(), Name = displayName,
        r.InvestorType, ClientCategoryCode = r.ClientCategoryCode?.Trim(), InternalCategoryCode = r.InternalCategoryCode?.Trim(),
        Sid = r.Sid?.Trim(), Npwp = r.Npwp?.Trim(), r.NpwpRegistrationDate,
        CountryCode = string.IsNullOrWhiteSpace(r.CountryCode) ? "ID" : r.CountryCode.Trim().ToUpperInvariant(),
        NationalityCode = string.IsNullOrWhiteSpace(r.NationalityCode) ? "ID" : r.NationalityCode.Trim().ToUpperInvariant(),
        ProvinceCode = r.ProvinceCode?.Trim(), CityCode = r.CityCode?.Trim(),
        Email = r.Email?.Trim(), MobilePhone = r.MobilePhone?.Trim(), HomePhone = r.HomePhone?.Trim(),
        OfficePhone = r.OfficePhone?.Trim(), Fax = r.Fax?.Trim(),
        FirstName = r.FirstName?.Trim(), MiddleName = r.MiddleName?.Trim(), LastName = r.LastName?.Trim(),
        BirthPlace = r.BirthPlace?.Trim(), r.BirthDate, GenderCode = r.GenderCode?.Trim(),
        MaritalStatusCode = r.MaritalStatusCode?.Trim(), ReligionCode = r.ReligionCode?.Trim(),
        EducationCode = r.EducationCode?.Trim(), OccupationCode = r.OccupationCode?.Trim(),
        OtherOccupation = r.OtherOccupation?.Trim(), IncomeRangeCode = r.IncomeRangeCode?.Trim(),
        SourceOfFundCode = r.SourceOfFundCode?.Trim(), InvestmentObjectiveCode = r.InvestmentObjectiveCode?.Trim(),
        IdentityTypeCode = r.IdentityTypeCode?.Trim(), IdentityNumber = r.IdentityNumber?.Trim(), r.IdentityExpiredDate,
        IdentityAddress = r.IdentityAddress?.Trim(), DomicileAddress = r.DomicileAddress?.Trim(),
        SpouseName = r.SpouseName?.Trim(), MotherMaidenName = r.MotherMaidenName?.Trim(),
        CompanyName = r.CompanyName?.Trim(), CompanyTypeCode = r.CompanyTypeCode?.Trim(),
        CharacteristicCode = r.CharacteristicCode?.Trim(), LineOfBusinessCode = r.LineOfBusinessCode?.Trim(),
        DomicileTypeCode = r.DomicileTypeCode?.Trim(), NibNumber = r.NibNumber?.Trim(),
        SiupNo = r.SiupNo?.Trim(), r.SiupExpiredDate, SkdNo = r.SkdNo?.Trim(), r.SkdExpiredDate,
        ArticlesOfAssocNo = r.ArticlesOfAssocNo?.Trim(), r.EstablishedDate, EstablishedPlace = r.EstablishedPlace?.Trim(),
        r.Asset1Year, r.Profit1Year, CompanyAddress = r.CompanyAddress?.Trim(),
        r.IsPep, PepRelationCode = r.PepRelationCode?.Trim(), PepName = r.PepName?.Trim(),
        r.IsFaceToFace, ReferralCode = r.ReferralCode?.Trim(),
        FatcaStatusCode = r.FatcaStatusCode?.Trim(), FatcaCrsCode = r.FatcaCrsCode?.Trim(),
        TinNumber = r.TinNumber?.Trim(), TinIssuanceCountry = r.TinIssuanceCountry?.Trim(), GiinNumber = r.GiinNumber?.Trim(),
        SubstantialUsOwnerName = r.SubstantialUsOwnerName?.Trim(),
        SubstantialUsOwnerAddress = r.SubstantialUsOwnerAddress?.Trim(),
        SubstantialUsOwnerTin = r.SubstantialUsOwnerTin?.Trim(),
        r.KycAmendmentDate, Remarks = r.Remarks?.Trim(), User = user
    };

    private static MiFundClientMasterDto MapRow(
        MasterRow r,
        IReadOnlyList<MiFundClientAccountDto> accounts,
        IReadOnlyList<MiFundClientBankDto> banks,
        IReadOnlyList<MiFundClientPartyDto> parties,
        IReadOnlyList<MiFundClientRiskAnswerDto> answers,
        bool canApprove) => new(
        r.Id, r.DocumentNumber, r.ClientCode, r.OldClientCode, r.Name, r.InvestorType, r.ClientCategoryCode, r.InternalCategoryCode,
        r.Sid, r.Npwp, r.NpwpRegistrationDate, r.CountryCode, r.NationalityCode, r.ProvinceCode, r.CityCode,
        r.Email, r.MobilePhone, r.HomePhone, r.OfficePhone, r.Fax,
        r.FirstName, r.MiddleName, r.LastName, r.BirthPlace, r.BirthDate, r.GenderCode, r.MaritalStatusCode, r.ReligionCode,
        r.EducationCode, r.OccupationCode, r.OtherOccupation, r.IncomeRangeCode, r.SourceOfFundCode, r.InvestmentObjectiveCode,
        r.IdentityTypeCode, r.IdentityNumber, r.IdentityExpiredDate, r.IdentityAddress, r.DomicileAddress, r.SpouseName, r.MotherMaidenName,
        r.CompanyName, r.CompanyTypeCode, r.CharacteristicCode, r.LineOfBusinessCode, r.DomicileTypeCode,
        r.NibNumber, r.SiupNo, r.SiupExpiredDate, r.SkdNo, r.SkdExpiredDate, r.ArticlesOfAssocNo, r.EstablishedDate, r.EstablishedPlace,
        r.Asset1Year, r.Profit1Year, r.CompanyAddress,
        r.IsPep, r.PepRelationCode, r.PepName, r.IsFaceToFace, r.ReferralCode,
        r.FatcaStatusCode, r.FatcaCrsCode, r.TinNumber, r.TinIssuanceCountry, r.GiinNumber,
        r.SubstantialUsOwnerName, r.SubstantialUsOwnerAddress, r.SubstantialUsOwnerTin,
        r.TotalQuestionnaireScore, r.InvestorRiskProfileCode, r.AmlRiskScore, r.KycRiskProfileCode, r.HasAmlAlert, r.KycAmendmentDate, r.Remarks,
        accounts, banks, parties, answers,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
        r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class MasterRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public string ClientCode { get; set; } = string.Empty;
        public string? OldClientCode { get; set; }
        public string Name { get; set; } = string.Empty;
        public int InvestorType { get; set; }
        public string? ClientCategoryCode { get; set; }
        public string? InternalCategoryCode { get; set; }
        public string? Sid { get; set; }
        public string? Npwp { get; set; }
        public DateOnly? NpwpRegistrationDate { get; set; }
        public string CountryCode { get; set; } = "ID";
        public string NationalityCode { get; set; } = "ID";
        public string? ProvinceCode { get; set; }
        public string? CityCode { get; set; }
        public string? Email { get; set; }
        public string? MobilePhone { get; set; }
        public string? HomePhone { get; set; }
        public string? OfficePhone { get; set; }
        public string? Fax { get; set; }
        public string? FirstName { get; set; }
        public string? MiddleName { get; set; }
        public string? LastName { get; set; }
        public string? BirthPlace { get; set; }
        public DateOnly? BirthDate { get; set; }
        public string? GenderCode { get; set; }
        public string? MaritalStatusCode { get; set; }
        public string? ReligionCode { get; set; }
        public string? EducationCode { get; set; }
        public string? OccupationCode { get; set; }
        public string? OtherOccupation { get; set; }
        public string? IncomeRangeCode { get; set; }
        public string? SourceOfFundCode { get; set; }
        public string? InvestmentObjectiveCode { get; set; }
        public string? IdentityTypeCode { get; set; }
        public string? IdentityNumber { get; set; }
        public DateOnly? IdentityExpiredDate { get; set; }
        public string? IdentityAddress { get; set; }
        public string? DomicileAddress { get; set; }
        public string? SpouseName { get; set; }
        public string? MotherMaidenName { get; set; }
        public string? CompanyName { get; set; }
        public string? CompanyTypeCode { get; set; }
        public string? CharacteristicCode { get; set; }
        public string? LineOfBusinessCode { get; set; }
        public string? DomicileTypeCode { get; set; }
        public string? NibNumber { get; set; }
        public string? SiupNo { get; set; }
        public DateOnly? SiupExpiredDate { get; set; }
        public string? SkdNo { get; set; }
        public DateOnly? SkdExpiredDate { get; set; }
        public string? ArticlesOfAssocNo { get; set; }
        public DateOnly? EstablishedDate { get; set; }
        public string? EstablishedPlace { get; set; }
        public decimal? Asset1Year { get; set; }
        public decimal? Profit1Year { get; set; }
        public string? CompanyAddress { get; set; }
        public bool IsPep { get; set; }
        public string? PepRelationCode { get; set; }
        public string? PepName { get; set; }
        public bool IsFaceToFace { get; set; }
        public string? ReferralCode { get; set; }
        public string? FatcaStatusCode { get; set; }
        public string? FatcaCrsCode { get; set; }
        public string? TinNumber { get; set; }
        public string? TinIssuanceCountry { get; set; }
        public string? GiinNumber { get; set; }
        public string? SubstantialUsOwnerName { get; set; }
        public string? SubstantialUsOwnerAddress { get; set; }
        public string? SubstantialUsOwnerTin { get; set; }
        public int TotalQuestionnaireScore { get; set; }
        public string? InvestorRiskProfileCode { get; set; }
        public decimal AmlRiskScore { get; set; }
        public string? KycRiskProfileCode { get; set; }
        public bool HasAmlAlert { get; set; }
        public DateOnly? KycAmendmentDate { get; set; }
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
// 5. APERD Investor KYC Repository (MI_FundClientAperds + Officers + Banks)
// =============================================================================
public sealed class MiFundClientAperdRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_FundClientAperds";
    public const string MenuCode = "MI_FUND_CLIENT_APERDS";

    public async Task<MiListResultDto<MiFundClientAperdDto>> GetListAsync(
        ApprovalStatus? status, Guid? agentId, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "a.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND a.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (agentId.HasValue) { where += " AND a.AgentId = @AgentId"; param.Add("AgentId", agentId.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (a.ClientCode LIKE @Search OR a.Name LIKE @Search OR a.Sid LIKE @Search OR a.IfuaCode LIKE @Search OR ag.Code LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_FundClientAperds a INNER JOIN dbo.MI_Agents ag ON ag.Id = a.AgentId WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<AperdRow>(new CommandDefinition($"""
            SELECT a.*, ag.Code AS AgentCode, ag.Name AS AgentName
            FROM dbo.MI_FundClientAperds a INNER JOIN dbo.MI_Agents ag ON ag.Id = a.AgentId
            WHERE {where} ORDER BY a.CreatedAt DESC, a.ClientCode ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, param, cancellationToken: ct))).ToList();

        var ids = rows.Select(r => r.Id).ToArray();
        var (offMap, bankMap) = await LoadChildrenAsync(conn, null, ids, ct);
        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiFundClientAperdDto>(
            new PagedResponse<MiFundClientAperdDto>
            {
                Items = rows.Select(r => MapRow(r, offMap.GetValueOrDefault(r.Id) ?? [], bankMap.GetValueOrDefault(r.Id) ?? [],
                    r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(),
                Page = p, PageSize = ps, TotalCount = total
            },
            counts, reqApp, stepCnt);
    }

    public async Task<MiFundClientAperdDto> CreateAsync(UpsertMiFundClientAperdRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.ClientCode)) throw new ValidationException("APERD Client Code is required.");
        if (string.IsNullOrWhiteSpace(req.Name)) throw new ValidationException("APERD Client Name is required.");
        var code = req.ClientCode.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM dbo.MI_FundClientAperds WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND ClientCode = @Code;",
            new { Code = code }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException($"APERD Client Code '{code}' already exists.");

        var saCode = await scope.Connection.QueryFirstOrDefaultAsync<string?>(new CommandDefinition(
            "SELECT Code FROM dbo.MI_Agents WHERE Id = @Id AND IsDeleted = 0;", new { Id = req.AgentId }, scope.Transaction, cancellationToken: ct))
            ?? throw new ValidationException("Selected Selling Agent not found.");

        var docNo = await sequenceService.NextAsync("MI_FAP", "FAP", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var user = currentUser.Username ?? "system";

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_FundClientAperds (
                Id, DocumentNumber, ClientCode, Name, InvestorType, AgentId, SaCode, Sid, IfuaCode, Npwp, IdentityNumber,
                Email, MobilePhone, NationalityCode, ProvinceCode, CityCode, Address, OccupationCode, CompanyName,
                InvestorRiskProfileCode, KycRiskProfileCode, IsPep, FatcaStatusCode, TinNumber,
                BitIsSuspend, CantSubscription, CantRedemption, CantSwitching, Remarks,
                ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted
            ) VALUES (
                @Id, @DocNo, @ClientCode, @Name, @InvestorType, @AgentId, @SaCode, @Sid, @IfuaCode, @Npwp, @IdentityNumber,
                @Email, @MobilePhone, @NationalityCode, @ProvinceCode, @CityCode, @Address, @OccupationCode, @CompanyName,
                @InvestorRiskProfileCode, @KycRiskProfileCode, @IsPep, @FatcaStatusCode, @TinNumber,
                @BitIsSuspend, @CantSubscription, @CantRedemption, @CantSwitching, @Remarks,
                0, 0, 0, SYSUTCDATETIME(), @User, 0
            );
            """, new
        {
            Id = id, DocNo = docNo, ClientCode = code, Name = req.Name.Trim(), req.InvestorType, req.AgentId, SaCode = saCode,
            Sid = req.Sid?.Trim(), IfuaCode = req.IfuaCode?.Trim(), Npwp = req.Npwp?.Trim(), IdentityNumber = req.IdentityNumber?.Trim(),
            Email = req.Email?.Trim(), MobilePhone = req.MobilePhone?.Trim(),
            NationalityCode = string.IsNullOrWhiteSpace(req.NationalityCode) ? "ID" : req.NationalityCode.Trim().ToUpperInvariant(),
            ProvinceCode = req.ProvinceCode?.Trim(), CityCode = req.CityCode?.Trim(), Address = req.Address?.Trim(),
            OccupationCode = req.OccupationCode?.Trim(), CompanyName = req.CompanyName?.Trim(),
            InvestorRiskProfileCode = req.InvestorRiskProfileCode?.Trim(), KycRiskProfileCode = req.KycRiskProfileCode?.Trim(),
            req.IsPep, FatcaStatusCode = req.FatcaStatusCode?.Trim(), TinNumber = req.TinNumber?.Trim(),
            req.BitIsSuspend, req.CantSubscription, req.CantRedemption, req.CantSwitching, Remarks = req.Remarks?.Trim(), User = user
        }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"APERD Client {code} — {req.Name.Trim()}", saCode), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiFundClientAperdDto> UpdateAsync(Guid id, UpsertMiFundClientAperdRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.ClientCode) || string.IsNullOrWhiteSpace(req.Name))
            throw new ValidationException("APERD Client Code and Name are required.");
        var code = req.ClientCode.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition(
            "SELECT ApprovalStatus FROM dbo.MI_FundClientAperds WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("APERD Investor not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' APERD Investors can be edited.");

        var saCode = await scope.Connection.QueryFirstOrDefaultAsync<string?>(new CommandDefinition(
            "SELECT Code FROM dbo.MI_Agents WHERE Id = @Id AND IsDeleted = 0;", new { Id = req.AgentId }, scope.Transaction, cancellationToken: ct))
            ?? throw new ValidationException("Selected Selling Agent not found.");

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_FundClientAperds SET
                ClientCode = @ClientCode, Name = @Name, InvestorType = @InvestorType, AgentId = @AgentId, SaCode = @SaCode,
                Sid = @Sid, IfuaCode = @IfuaCode, Npwp = @Npwp, IdentityNumber = @IdentityNumber, Email = @Email,
                MobilePhone = @MobilePhone, NationalityCode = @NationalityCode, ProvinceCode = @ProvinceCode,
                CityCode = @CityCode, Address = @Address, OccupationCode = @OccupationCode, CompanyName = @CompanyName,
                InvestorRiskProfileCode = @InvestorRiskProfileCode, KycRiskProfileCode = @KycRiskProfileCode,
                IsPep = @IsPep, FatcaStatusCode = @FatcaStatusCode, TinNumber = @TinNumber,
                BitIsSuspend = @BitIsSuspend, CantSubscription = @CantSubscription, CantRedemption = @CantRedemption,
                CantSwitching = @CantSwitching, Remarks = @Remarks, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
            WHERE Id = @Id;
            """, new
        {
            Id = id, ClientCode = code, Name = req.Name.Trim(), req.InvestorType, req.AgentId, SaCode = saCode,
            Sid = req.Sid?.Trim(), IfuaCode = req.IfuaCode?.Trim(), Npwp = req.Npwp?.Trim(), IdentityNumber = req.IdentityNumber?.Trim(),
            Email = req.Email?.Trim(), MobilePhone = req.MobilePhone?.Trim(),
            NationalityCode = string.IsNullOrWhiteSpace(req.NationalityCode) ? "ID" : req.NationalityCode.Trim().ToUpperInvariant(),
            ProvinceCode = req.ProvinceCode?.Trim(), CityCode = req.CityCode?.Trim(), Address = req.Address?.Trim(),
            OccupationCode = req.OccupationCode?.Trim(), CompanyName = req.CompanyName?.Trim(),
            InvestorRiskProfileCode = req.InvestorRiskProfileCode?.Trim(), KycRiskProfileCode = req.KycRiskProfileCode?.Trim(),
            req.IsPep, FatcaStatusCode = req.FatcaStatusCode?.Trim(), TinNumber = req.TinNumber?.Trim(),
            req.BitIsSuspend, req.CantSubscription, req.CantRedemption, req.CantSwitching, Remarks = req.Remarks?.Trim(),
            User = currentUser.Username ?? "system"
        }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiFundClientAperdOfficerDto> AddOfficerAsync(Guid aperdId, UpsertMiFundClientAperdOfficerRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.FullName)) throw new ValidationException("Officer Full Name is required.");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_FundClientAperdOfficers (Id, FundClientAperdId, FullName, JobPosition, IdentityNumber, Email, Phone, CreatedAt, CreatedBy)
            VALUES (@Id, @AperdId, @FullName, @JobPosition, @IdentityNumber, @Email, @Phone, SYSUTCDATETIME(), @User);
            """, new { Id = id, AperdId = aperdId, FullName = req.FullName.Trim(), JobPosition = req.JobPosition?.Trim(), IdentityNumber = req.IdentityNumber?.Trim(), Email = req.Email?.Trim(), Phone = req.Phone?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        var dto = await scope.Connection.QueryFirstAsync<MiFundClientAperdOfficerDto>(new CommandDefinition("SELECT * FROM dbo.MI_FundClientAperdOfficers WHERE Id = @Id;", new { Id = id }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteOfficerAsync(Guid aperdId, Guid officerId, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await scope.Connection.ExecuteAsync(new CommandDefinition("DELETE FROM dbo.MI_FundClientAperdOfficers WHERE Id = @Id AND FundClientAperdId = @AperdId;", new { Id = officerId, AperdId = aperdId }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiFundClientAperdBankDto> AddBankAsync(Guid aperdId, UpsertMiFundClientAperdBankRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.AccountNo) || string.IsNullOrWhiteSpace(req.AccountName))
            throw new ValidationException("Bank Account No and Name are required.");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_FundClientAperdBanks (Id, FundClientAperdId, BankBranchId, BankBranchName, CurrencyId, AccountNo, AccountName, BitIsDefault, CreatedAt, CreatedBy)
            VALUES (@Id, @AperdId, @BankBranchId, @BankBranchName, @CurrencyId, @AccountNo, @AccountName, @BitIsDefault, SYSUTCDATETIME(), @User);
            """, new { Id = id, AperdId = aperdId, req.BankBranchId, BankBranchName = req.BankBranchName?.Trim(), req.CurrencyId, AccountNo = req.AccountNo.Trim(), AccountName = req.AccountName.Trim(), req.BitIsDefault, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        var dto = await scope.Connection.QueryFirstAsync<MiFundClientAperdBankDto>(new CommandDefinition("""
            SELECT b.Id, b.FundClientAperdId, b.BankBranchId, COALESCE(b.BankBranchName, bb.Name) AS BankBranchName,
                   b.CurrencyId, c.Code AS CurrencyCode, b.AccountNo, b.AccountName, b.BitIsDefault, b.CreatedAt, b.CreatedBy
            FROM dbo.MI_FundClientAperdBanks b INNER JOIN dbo.MI_Currencies c ON c.Id = b.CurrencyId
            LEFT JOIN dbo.MI_BankBranches bb ON bb.Id = b.BankBranchId WHERE b.Id = @Id;
            """, new { Id = id }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteBankAsync(Guid aperdId, Guid bankId, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await scope.Connection.ExecuteAsync(new CommandDefinition("DELETE FROM dbo.MI_FundClientAperdBanks WHERE Id = @Id AND FundClientAperdId = @AperdId;", new { Id = bankId, AperdId = aperdId }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_FundClientAperds WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("APERD Investor not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' APERD Investors can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_FundClientAperds SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiFundClientAperdDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, string ClientCode, string Name)>(new CommandDefinition("SELECT DocumentNumber, ClientCode, Name FROM dbo.MI_FundClientAperds WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("APERD Investor not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"APERD Client {m.ClientCode} — {m.Name}", null), remarks, ct);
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
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string ClientCode, string Name)>(new CommandDefinition("SELECT DocumentNumber, ClientCode, Name FROM dbo.MI_FundClientAperds WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("APERD Investor not found.");
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"APERD Client {m.ClientCode} — {m.Name}", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    private static async Task<(Dictionary<Guid, IReadOnlyList<MiFundClientAperdOfficerDto>>, Dictionary<Guid, IReadOnlyList<MiFundClientAperdBankDto>>)>
        LoadChildrenAsync(IDbConnection conn, IDbTransaction? tx, Guid[] ids, CancellationToken ct)
    {
        if (ids.Length == 0) return ([], []);
        const string sql = """
            SELECT * FROM dbo.MI_FundClientAperdOfficers WHERE FundClientAperdId IN @Ids ORDER BY FullName ASC;
            SELECT b.Id, b.FundClientAperdId, b.BankBranchId, COALESCE(b.BankBranchName, bb.Name) AS BankBranchName,
                   b.CurrencyId, c.Code AS CurrencyCode, b.AccountNo, b.AccountName, b.BitIsDefault, b.CreatedAt, b.CreatedBy
            FROM dbo.MI_FundClientAperdBanks b INNER JOIN dbo.MI_Currencies c ON c.Id = b.CurrencyId
            LEFT JOIN dbo.MI_BankBranches bb ON bb.Id = b.BankBranchId WHERE b.FundClientAperdId IN @Ids ORDER BY b.BitIsDefault DESC;
            """;
        await using var multi = await conn.QueryMultipleAsync(new CommandDefinition(sql, new { Ids = ids }, tx, cancellationToken: ct));
        var offs = (await multi.ReadAsync<MiFundClientAperdOfficerDto>()).GroupBy(x => x.FundClientAperdId).ToDictionary(g => g.Key, g => (IReadOnlyList<MiFundClientAperdOfficerDto>)g.ToList());
        var banks = (await multi.ReadAsync<MiFundClientAperdBankDto>()).GroupBy(x => x.FundClientAperdId).ToDictionary(g => g.Key, g => (IReadOnlyList<MiFundClientAperdBankDto>)g.ToList());
        return (offs, banks);
    }

    private async Task<MiFundClientAperdDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<AperdRow>(new CommandDefinition("""
            SELECT a.*, ag.Code AS AgentCode, ag.Name AS AgentName
            FROM dbo.MI_FundClientAperds a INNER JOIN dbo.MI_Agents ag ON ag.Id = a.AgentId
            WHERE a.Id = @Id AND a.IsDeleted = 0;
            """, new { Id = id }, tx, cancellationToken: ct)) ?? throw new NotFoundException("APERD Investor not found.");
        var (o, b) = await LoadChildrenAsync(conn, tx, [id], ct);
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, o.GetValueOrDefault(id) ?? [], b.GetValueOrDefault(id) ?? [], canApp);
    }

    private static MiFundClientAperdDto MapRow(AperdRow r, IReadOnlyList<MiFundClientAperdOfficerDto> officers, IReadOnlyList<MiFundClientAperdBankDto> banks, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.ClientCode, r.Name, r.InvestorType, r.AgentId, r.AgentCode, r.AgentName, r.SaCode,
        r.Sid, r.IfuaCode, r.Npwp, r.IdentityNumber, r.Email, r.MobilePhone, r.NationalityCode, r.ProvinceCode,
        r.CityCode, r.Address, r.OccupationCode, r.CompanyName, r.InvestorRiskProfileCode, r.KycRiskProfileCode,
        r.IsPep, r.FatcaStatusCode, r.TinNumber, r.BitIsSuspend, r.CantSubscription, r.CantRedemption, r.CantSwitching,
        r.HasAmlAlert, r.Remarks, officers, banks,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
        r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class AperdRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public string ClientCode { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int InvestorType { get; set; }
        public Guid AgentId { get; set; }
        public string AgentCode { get; set; } = string.Empty;
        public string AgentName { get; set; } = string.Empty;
        public string? SaCode { get; set; }
        public string? Sid { get; set; }
        public string? IfuaCode { get; set; }
        public string? Npwp { get; set; }
        public string? IdentityNumber { get; set; }
        public string? Email { get; set; }
        public string? MobilePhone { get; set; }
        public string NationalityCode { get; set; } = "ID";
        public string? ProvinceCode { get; set; }
        public string? CityCode { get; set; }
        public string? Address { get; set; }
        public string? OccupationCode { get; set; }
        public string? CompanyName { get; set; }
        public string? InvestorRiskProfileCode { get; set; }
        public string? KycRiskProfileCode { get; set; }
        public bool IsPep { get; set; }
        public string? FatcaStatusCode { get; set; }
        public string? TinNumber { get; set; }
        public bool BitIsSuspend { get; set; }
        public bool CantSubscription { get; set; }
        public bool CantRedemption { get; set; }
        public bool CantSwitching { get; set; }
        public bool HasAmlAlert { get; set; }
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
// 6. Investor KYC Document Repository (MI_FundClientDocuments + File Storage)
// =============================================================================
public sealed class MiFundClientDocumentRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_FundClientDocuments";
    public const string MenuCode = "MI_FUND_CLIENT_DOCUMENTS";

    private static string StorageRoot => Path.Combine(AppContext.BaseDirectory, "App_Data", "KycDocuments");

    public async Task<MiListResultDto<MiFundClientDocumentDto>> GetListAsync(
        ApprovalStatus? status, Guid? fundClientMasterId, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "d.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND d.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (fundClientMasterId.HasValue) { where += " AND d.FundClientMasterId = @MasterId"; param.Add("MasterId", fundClientMasterId.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (d.DocumentTitle LIKE @Search OR d.DocumentTypeCode LIKE @Search OR c.ClientCode LIKE @Search OR c.Name LIKE @Search OR d.DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_FundClientDocuments d INNER JOIN dbo.MI_FundClientMasters c ON c.Id = d.FundClientMasterId WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<DocRow>(new CommandDefinition($"""
            SELECT d.*, c.ClientCode, c.Name AS ClientName
            FROM dbo.MI_FundClientDocuments d INNER JOIN dbo.MI_FundClientMasters c ON c.Id = d.FundClientMasterId
            WHERE {where} ORDER BY d.CreatedAt DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, param, cancellationToken: ct))).ToList();

        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiFundClientDocumentDto>(
            new PagedResponse<MiFundClientDocumentDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<MiFundClientDocumentDto> CreateAsync(UpsertMiFundClientDocumentRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.DocumentTypeCode)) throw new ValidationException("Document Type is required.");
        if (string.IsNullOrWhiteSpace(req.DocumentTitle)) throw new ValidationException("Document Title is required.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var docNo = await sequenceService.NextAsync("MI_FCD", "FCD", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_FundClientDocuments
                (Id, DocumentNumber, FundClientMasterId, DocumentTypeCode, DocumentTitle, ExpiredDate, Remarks,
                 ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocNo, @FundClientMasterId, @DocumentTypeCode, @DocumentTitle, @ExpiredDate, @Remarks,
                 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, DocNo = docNo, req.FundClientMasterId, DocumentTypeCode = req.DocumentTypeCode.Trim(), DocumentTitle = req.DocumentTitle.Trim(), req.ExpiredDate, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"KYC Doc {req.DocumentTitle.Trim()}", req.DocumentTypeCode.Trim()), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiFundClientDocumentDto> UpdateAsync(Guid id, UpsertMiFundClientDocumentRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.DocumentTitle)) throw new ValidationException("Document Title is required.");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_FundClientDocuments WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("KYC Document not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' KYC Documents can be edited.");

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_FundClientDocuments
            SET FundClientMasterId = @FundClientMasterId, DocumentTypeCode = @DocumentTypeCode,
                DocumentTitle = @DocumentTitle, ExpiredDate = @ExpiredDate, Remarks = @Remarks,
                UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
            WHERE Id = @Id;
            """, new { Id = id, req.FundClientMasterId, DocumentTypeCode = req.DocumentTypeCode.Trim(), DocumentTitle = req.DocumentTitle.Trim(), req.ExpiredDate, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiFundClientDocumentDto> AttachFileAsync(Guid id, string fileName, string contentType, Stream content, CancellationToken ct = default)
    {
        Directory.CreateDirectory(StorageRoot);
        var safeExt = Path.GetExtension(fileName);
        var storedName = $"{id:N}{safeExt}";
        var fullPath = Path.Combine(StorageRoot, storedName);

        long sizeBytes;
        await using (var fs = File.Create(fullPath))
        {
            await content.CopyToAsync(fs, ct);
            sizeBytes = fs.Length;
        }

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_FundClientDocuments
            SET FileName = @FileName, StoragePath = @StoragePath, ContentType = @ContentType, FileSizeBytes = @Size,
                UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
            WHERE Id = @Id AND IsDeleted = 0;
            """, new { Id = id, FileName = Path.GetFileName(fileName), StoragePath = storedName, ContentType = contentType, Size = sizeBytes, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<(byte[] Bytes, string FileName, string ContentType)> DownloadFileAsync(Guid id, CancellationToken ct = default)
    {
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var meta = await conn.QueryFirstOrDefaultAsync<(string? FileName, string? StoragePath, string? ContentType)>(new CommandDefinition(
            "SELECT FileName, StoragePath, ContentType FROM dbo.MI_FundClientDocuments WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = id }, cancellationToken: ct));
        if (string.IsNullOrWhiteSpace(meta.StoragePath))
            throw new NotFoundException("No file attachment uploaded for this document.");

        var fullPath = Path.Combine(StorageRoot, Path.GetFileName(meta.StoragePath));
        if (!File.Exists(fullPath))
            throw new NotFoundException("Stored attachment file not found on disk.");

        var bytes = await File.ReadAllBytesAsync(fullPath, ct);
        return (bytes, meta.FileName ?? meta.StoragePath, meta.ContentType ?? "application/octet-stream");
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_FundClientDocuments WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("KYC Document not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' KYC Documents can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_FundClientDocuments SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiFundClientDocumentDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, string Title)>(new CommandDefinition("SELECT DocumentNumber, DocumentTitle AS Title FROM dbo.MI_FundClientDocuments WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("KYC Document not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"KYC Doc {m.Title}", null), remarks, ct);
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
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Title)>(new CommandDefinition("SELECT DocumentNumber, DocumentTitle AS Title FROM dbo.MI_FundClientDocuments WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("KYC Document not found.");
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"KYC Doc {m.Title}", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    private async Task<MiFundClientDocumentDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<DocRow>(new CommandDefinition("""
            SELECT d.*, c.ClientCode, c.Name AS ClientName
            FROM dbo.MI_FundClientDocuments d INNER JOIN dbo.MI_FundClientMasters c ON c.Id = d.FundClientMasterId
            WHERE d.Id = @Id AND d.IsDeleted = 0;
            """, new { Id = id }, tx, cancellationToken: ct)) ?? throw new NotFoundException("KYC Document not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiFundClientDocumentDto MapRow(DocRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.FundClientMasterId, r.ClientCode, r.ClientName, r.DocumentTypeCode, r.DocumentTitle,
        r.FileName, r.ContentType, r.FileSizeBytes, !string.IsNullOrWhiteSpace(r.StoragePath), r.ExpiredDate, r.Remarks,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
        r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class DocRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public Guid FundClientMasterId { get; set; }
        public string ClientCode { get; set; } = string.Empty;
        public string ClientName { get; set; } = string.Empty;
        public string DocumentTypeCode { get; set; } = string.Empty;
        public string DocumentTitle { get; set; } = string.Empty;
        public string? FileName { get; set; }
        public string? StoragePath { get; set; }
        public string? ContentType { get; set; }
        public long FileSizeBytes { get; set; }
        public DateOnly? ExpiredDate { get; set; }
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
