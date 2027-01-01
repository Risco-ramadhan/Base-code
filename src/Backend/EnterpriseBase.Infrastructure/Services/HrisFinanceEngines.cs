using System.Globalization;
using System.Security.Cryptography;
using EnterpriseBase.Application.Common.Settings;
using EnterpriseBase.Application.Features.HrisFinance;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;
using Microsoft.Extensions.Options;

namespace EnterpriseBase.Infrastructure.Services;

// =============================================================================
// 1. Secure Auth-Gated File Storage Abstraction (LocalDisk default, S3-ready)
// =============================================================================
public interface IFileStorageService
{
    Task<(string StorageKey, string Sha256Hash, string SafeContentType)> SaveAsync(
        string clientCode, string originalFileName, string contentType, byte[] content, CancellationToken ct = default);
    Task<byte[]> ReadAsync(string storageKey, CancellationToken ct = default);
}

public sealed class LocalFileStorageService : IFileStorageService
{
    public const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".jpg", ".jpeg", ".png", ".webp"
    };

    private static readonly Dictionary<string, string> ExtensionMimeMap = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".webp"] = "image/webp"
    };

    private readonly string _rootDir;

    public LocalFileStorageService(IOptions<ClientConfigurationOptions> clientOptions)
    {
        _rootDir = Path.Combine(AppContext.BaseDirectory, "App_Data", "Uploads");
        Directory.CreateDirectory(_rootDir);
        _ = clientOptions.Value;
    }

    public async Task<(string StorageKey, string Sha256Hash, string SafeContentType)> SaveAsync(
        string clientCode, string originalFileName, string contentType, byte[] content, CancellationToken ct = default)
    {
        if (content is null || content.Length == 0)
            throw new ValidationException("Uploaded file is empty.");
        if (content.Length > MaxFileSizeBytes)
            throw new ValidationException("File exceeds maximum allowed size of 10 MB.");

        var ext = Path.GetExtension(originalFileName ?? string.Empty).ToLowerInvariant();
        if (!AllowedExtensions.Contains(ext))
            throw new ValidationException($"Unsupported file type '{ext}'. Allowed: {string.Join(", ", AllowedExtensions)}.");

        var safeClient = SanitizeSegment(clientCode);
        var now = DateTime.UtcNow;
        var relativeKey = $"{safeClient}/{now:yyyy}/{now:MM}/{Guid.NewGuid():N}{ext}";
        var fullPath = ResolveSafePath(relativeKey);

        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        await File.WriteAllBytesAsync(fullPath, content, ct);

        var hash = Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();
        var safeMime = ExtensionMimeMap.GetValueOrDefault(ext, "application/octet-stream");
        return (relativeKey, hash, safeMime);
    }

    public async Task<byte[]> ReadAsync(string storageKey, CancellationToken ct = default)
    {
        var fullPath = ResolveSafePath(storageKey);
        if (!File.Exists(fullPath))
            throw new NotFoundException("Stored file not found on disk.");
        return await File.ReadAllBytesAsync(fullPath, ct);
    }

    private string ResolveSafePath(string relativeKey)
    {
        var normalized = relativeKey.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
        var full = Path.GetFullPath(Path.Combine(_rootDir, normalized));
        var rootFull = Path.GetFullPath(_rootDir);
        if (!full.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase))
            throw new ForbiddenException("Invalid file storage path.");
        return full;
    }

    private static string SanitizeSegment(string s)
    {
        var chars = (s ?? "DEFAULT").Where(c => char.IsLetterOrDigit(c) || c is '-' or '_').ToArray();
        return chars.Length > 0 ? new string(chars) : "DEFAULT";
    }
}

// =============================================================================
// 2. Reimbursement Policy & Period Window Helper
// =============================================================================
public static class ReimbursementPolicyHelper
{
    public static (DateOnly WindowStart, DateOnly WindowEnd) GetQuotaWindow(string limitPeriod, DateOnly referenceDate)
    {
        return limitPeriod switch
        {
            "Monthly" => (
                new DateOnly(referenceDate.Year, referenceDate.Month, 1),
                new DateOnly(referenceDate.Year, referenceDate.Month, 1).AddMonths(1).AddDays(-1)),
            "Quarterly" => GetQuarterWindow(referenceDate),
            "Annual" => (new DateOnly(referenceDate.Year, 1, 1), new DateOnly(referenceDate.Year, 12, 31)),
            _ => (new DateOnly(2000, 1, 1), new DateOnly(2099, 12, 31))
        };
    }

    private static (DateOnly Start, DateOnly End) GetQuarterWindow(DateOnly d)
    {
        var qStartMonth = ((d.Month - 1) / 3) * 3 + 1;
        var start = new DateOnly(d.Year, qStartMonth, 1);
        return (start, start.AddMonths(3).AddDays(-1));
    }

    public static (decimal Limit, int MinTenureMonths) ResolveEffectiveLimit(
        HrisReimbursementType type,
        IEnumerable<HrisReimbursementPolicy> policies,
        Guid? jobGradeId,
        string? employmentType)
    {
        if (type.LimitPeriod.Equals("Unlimited", StringComparison.OrdinalIgnoreCase))
            return (0m, 0);

        var active = policies.Where(p => p.IsActive && p.ReimbursementTypeId == type.Id).ToList();

        // Precedence: Grade+EmpType > Grade > EmpType > Type Default
        var match = active.FirstOrDefault(p => p.JobGradeId.HasValue && p.JobGradeId == jobGradeId &&
                                               !string.IsNullOrWhiteSpace(p.EmploymentType) &&
                                               p.EmploymentType.Equals(employmentType, StringComparison.OrdinalIgnoreCase))
                 ?? active.FirstOrDefault(p => p.JobGradeId.HasValue && p.JobGradeId == jobGradeId &&
                                               string.IsNullOrWhiteSpace(p.EmploymentType))
                 ?? active.FirstOrDefault(p => !p.JobGradeId.HasValue &&
                                               !string.IsNullOrWhiteSpace(p.EmploymentType) &&
                                               p.EmploymentType.Equals(employmentType, StringComparison.OrdinalIgnoreCase));

        return match is not null ? (match.LimitAmount, match.MinTenureMonths) : (type.DefaultLimitAmount, 0);
    }
}

// =============================================================================
// 3. Loan Amortization & DSR Compliance Engine (PP 36/2021)
// =============================================================================
public sealed class LoanCalculationService
{
    public static string AddYearMonth(string ym, int monthsToAdd)
    {
        var dt = DateTime.ParseExact(ym + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture);
        return dt.AddMonths(monthsToAdd).ToString("yyyy-MM", CultureInfo.InvariantCulture);
    }

    public LoanSimulationDto Simulate(
        HrisLoanPolicy policy,
        decimal principal,
        int tenorMonths,
        string startYearMonth,
        decimal fixedWage,
        decimal existingMonthlyInstallments,
        int employeeTenureMonths,
        string employmentType)
    {
        if (principal <= 0m)
            throw new ValidationException("Loan principal must be greater than zero.");
        if (tenorMonths <= 0)
            throw new ValidationException("Tenor must be at least 1 month.");

        var schedule = BuildSchedule(policy.InterestType, policy.AnnualInterestRatePercent, principal, tenorMonths, startYearMonth);
        var totalInterest = schedule.Sum(s => s.InterestComponent);
        var totalRepayable = schedule.Sum(s => s.TotalAmount);
        var monthlyInstallment = schedule.First().TotalAmount;

        var dsr = fixedWage > 0m
            ? Math.Round(((existingMonthlyInstallments + monthlyInstallment) / fixedWage) * 100m, 2)
            : 100m;

        var reasons = new List<string>();
        var allowedTypes = (policy.AllowedEmploymentTypes ?? "PKWTT,PKWT")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (!allowedTypes.Any(t => t.Equals(employmentType, StringComparison.OrdinalIgnoreCase)))
            reasons.Add($"Employment type '{employmentType}' is not eligible for policy '{policy.Name}'.");
        if (employeeTenureMonths < policy.MinTenureMonths)
            reasons.Add($"Minimum tenure required: {policy.MinTenureMonths} month(s) (current: {employeeTenureMonths}m).");
        if (tenorMonths > policy.MaxTenorMonths)
            reasons.Add($"Maximum tenor is {policy.MaxTenorMonths} month(s).");
        if (principal > policy.MaxLoanAmount)
            reasons.Add($"Principal exceeds policy cap of IDR {policy.MaxLoanAmount:N0}.");
        if (fixedWage > 0m && policy.MaxLoanMultiplierOfBasic > 0m && principal > fixedWage * policy.MaxLoanMultiplierOfBasic)
            reasons.Add($"Principal exceeds {policy.MaxLoanMultiplierOfBasic:0.##}x fixed wage (IDR {fixedWage * policy.MaxLoanMultiplierOfBasic:N0}).");
        if (dsr > policy.MaxDsrPercent)
            reasons.Add($"DSR ({dsr:0.##}%) exceeds maximum limit ({policy.MaxDsrPercent:0.##}% of fixed wage).");

        return new LoanSimulationDto(
            principal,
            policy.InterestType,
            policy.AnnualInterestRatePercent,
            tenorMonths,
            totalInterest,
            totalRepayable,
            monthlyInstallment,
            fixedWage,
            existingMonthlyInstallments,
            dsr,
            policy.MaxDsrPercent,
            reasons.Count == 0,
            reasons.Count > 0 ? string.Join(" ", reasons) : null,
            schedule);
    }

    public List<LoanInstallmentDto> BuildSchedule(
        string interestType,
        decimal annualRatePercent,
        decimal principal,
        int tenorMonths,
        string startYearMonth)
    {
        var result = new List<LoanInstallmentDto>(tenorMonths);
        var remaining = principal;

        if (interestType.Equals("ZeroInterest", StringComparison.OrdinalIgnoreCase) || annualRatePercent <= 0m)
        {
            var basePrincipal = Math.Floor(principal / tenorMonths);
            for (int i = 1; i <= tenorMonths; i++)
            {
                var p = i == tenorMonths ? remaining : basePrincipal;
                remaining = Math.Max(0m, remaining - p);
                result.Add(new LoanInstallmentDto(Guid.NewGuid(), i, AddYearMonth(startYearMonth, i - 1), p, 0m, p, remaining, "Scheduled", null, null, null));
            }
        }
        else if (interestType.Equals("FlatAnnual", StringComparison.OrdinalIgnoreCase))
        {
            var totalInterest = Math.Round(principal * (annualRatePercent / 100m) * (tenorMonths / 12m), 0, MidpointRounding.AwayFromZero);
            var basePrincipal = Math.Floor(principal / tenorMonths);
            var baseInterest = Math.Floor(totalInterest / tenorMonths);
            var remInterest = totalInterest;

            for (int i = 1; i <= tenorMonths; i++)
            {
                var p = i == tenorMonths ? remaining : basePrincipal;
                var intr = i == tenorMonths ? remInterest : baseInterest;
                remaining = Math.Max(0m, remaining - p);
                remInterest = Math.Max(0m, remInterest - intr);
                result.Add(new LoanInstallmentDto(Guid.NewGuid(), i, AddYearMonth(startYearMonth, i - 1), p, intr, p + intr, remaining, "Scheduled", null, null, null));
            }
        }
        else // EffectiveDeclining (Annuity)
        {
            var monthlyRate = (double)(annualRatePercent / 100m / 12m);
            var factor = Math.Pow(1d + monthlyRate, tenorMonths);
            var annuity = Math.Round((decimal)((double)principal * (monthlyRate * factor) / (factor - 1d)), 0, MidpointRounding.AwayFromZero);

            for (int i = 1; i <= tenorMonths; i++)
            {
                var intr = Math.Round(remaining * (decimal)monthlyRate, 0, MidpointRounding.AwayFromZero);
                var p = i == tenorMonths ? remaining : Math.Min(remaining, annuity - intr);
                remaining = Math.Max(0m, remaining - p);
                result.Add(new LoanInstallmentDto(Guid.NewGuid(), i, AddYearMonth(startYearMonth, i - 1), p, intr, p + intr, remaining, "Scheduled", null, null, null));
            }
        }

        return result;
    }
}
