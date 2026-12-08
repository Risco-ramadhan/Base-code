using System.Data;
using Dapper;
using EnterpriseBase.Application.Features.ProductMiV2;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Infrastructure.Persistence.Dapper;

namespace EnterpriseBase.Infrastructure.Repositories.ProductMiV2;

internal static class MiRepositoryHelpers
{
    public static async Task<(MiStatusCountsDto Counts, bool RequiresApproval, int StepCount)> GetStatusCountsAndMenuMetaAsync(
        IDbConnection conn,
        string tableName,
        string menuCode,
        CancellationToken ct)
    {
        var countSql = $"""
            SELECT ApprovalStatus, COUNT(1) AS Cnt
            FROM dbo.{tableName}
            WHERE IsDeleted = 0
            GROUP BY ApprovalStatus;
            """;

        var rows = (await conn.QueryAsync<(int ApprovalStatus, int Cnt)>(
            new CommandDefinition(countSql, cancellationToken: ct))).ToDictionary(x => x.ApprovalStatus, x => x.Cnt);

        var counts = new MiStatusCountsDto(
            rows.GetValueOrDefault((int)ApprovalStatus.Draft),
            rows.GetValueOrDefault((int)ApprovalStatus.Pending),
            rows.GetValueOrDefault((int)ApprovalStatus.Approved),
            rows.GetValueOrDefault((int)ApprovalStatus.Rejected),
            rows.GetValueOrDefault((int)ApprovalStatus.Void));

        const string menuMetaSql = """
            SELECT TOP 1
                m.RequiresApproval,
                (SELECT COUNT(1) FROM dbo.MenuApprovalSteps ms WHERE ms.MenuId = m.Id) AS StepCount
            FROM dbo.AppMenus m
            WHERE m.Code = @MenuCode AND m.IsDeleted = 0;
            """;

        var meta = await conn.QueryFirstOrDefaultAsync<(bool RequiresApproval, int StepCount)>(
            new CommandDefinition(menuMetaSql, new { MenuCode = menuCode }, cancellationToken: ct));

        return (counts, meta.RequiresApproval, meta.StepCount);
    }

    public static MiBulkActionResultDto MapBulkResult(BulkWorkflowResult r) => new(
        r.TotalRequested,
        r.SucceededCount,
        r.FailedCount,
        r.Results.Select(x => new MiBulkActionItemResultDto(x.Id, x.DocumentNumber, x.Success, x.Message, x.NewStatus)).ToList());

    public static (int Page, int PageSize, int Offset) NormalizePaging(int page, int pageSize)
    {
        var p = page < 1 ? 1 : page;
        var ps = Math.Clamp(pageSize, 1, 200);
        return (p, ps, (p - 1) * ps);
    }
}
