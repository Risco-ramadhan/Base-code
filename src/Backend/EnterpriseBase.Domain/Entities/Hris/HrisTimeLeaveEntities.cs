using EnterpriseBase.Domain.Common;

namespace EnterpriseBase.Domain.Entities.Hris;

// =========================================================================
// 5. ATTENDANCE & TIME MANAGEMENT — MASTER
// =========================================================================
public class HrisShift : AuditableEntity<Guid>
{
    public Guid CompanyId { get; set; }
    public HrisCompany Company { get; set; } = null!;

    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public int BreakMinutes { get; set; } = 60;
    public int GraceLateMinutes { get; set; } = 15;
    public bool IsOvernight { get; set; }
    public bool IsActive { get; set; } = true;
}

public class HrisWorkPattern : AuditableEntity<Guid>
{
    public Guid CompanyId { get; set; }
    public HrisCompany Company { get; set; } = null!;

    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public Guid? DefaultShiftId { get; set; }
    public HrisShift? DefaultShift { get; set; }
    public bool MondayWork { get; set; } = true;
    public bool TuesdayWork { get; set; } = true;
    public bool WednesdayWork { get; set; } = true;
    public bool ThursdayWork { get; set; } = true;
    public bool FridayWork { get; set; } = true;
    public bool SaturdayWork { get; set; }
    public bool SundayWork { get; set; }
    public bool IsActive { get; set; } = true;
}

public class HrisHolidayCalendar : AuditableEntity<Guid>
{
    public Guid? CompanyId { get; set; }
    public HrisCompany? Company { get; set; }

    public int Year { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsDefault { get; set; } = true;

    public ICollection<HrisHoliday> Holidays { get; set; } = [];
}

public class HrisHoliday : AuditableEntity<Guid>
{
    public Guid HolidayCalendarId { get; set; }
    public HrisHolidayCalendar HolidayCalendar { get; set; } = null!;

    public DateTime HolidayDate { get; set; }
    public string Name { get; set; } = string.Empty;
    public string HolidayType { get; set; } = "National"; // National | CollectiveLeave | CompanyHoliday
    public bool IsPaid { get; set; } = true;
}

public class HrisAttendanceDevice : AuditableEntity<Guid>
{
    public Guid CompanyId { get; set; }
    public HrisCompany Company { get; set; } = null!;

    public Guid? WorkLocationId { get; set; }
    public HrisWorkLocation? WorkLocation { get; set; }

    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string DeviceType { get; set; } = "WebESS"; // WebESS | MobileGPS | Fingerprint | FaceRecognition
    public bool IsActive { get; set; } = true;
}

// =========================================================================
// 5B. ATTENDANCE & TIME MANAGEMENT — TRANSACTIONS (TRX)
// =========================================================================
public class HrisEmployeeSchedule : AuditableEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public HrisEmployee Employee { get; set; } = null!;

    public DateTime WorkDate { get; set; }
    public Guid? ShiftId { get; set; }
    public HrisShift? Shift { get; set; }
    public Guid? WorkLocationId { get; set; }
    public HrisWorkLocation? WorkLocation { get; set; }
    public bool IsDayOff { get; set; }
}

public class HrisAttendanceLog : BaseEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public HrisEmployee Employee { get; set; } = null!;

    public Guid CompanyId { get; set; }
    public DateTime LogTime { get; set; }
    public string LogType { get; set; } = "ClockIn"; // ClockIn | ClockOut
    public string Source { get; set; } = "WebESS";   // WebESS | MobileGPS | Biometric
    public Guid? DeviceId { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public double? DistanceMeters { get; set; }
    public bool IsWithinGeofence { get; set; } = true;
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class HrisDailyAttendance : AuditableEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public HrisEmployee Employee { get; set; } = null!;

    public Guid CompanyId { get; set; }
    public HrisCompany Company { get; set; } = null!;

    public DateTime WorkDate { get; set; }
    public Guid? ShiftId { get; set; }
    public HrisShift? Shift { get; set; }

    public DateTime? ScheduledIn { get; set; }
    public DateTime? ScheduledOut { get; set; }
    public DateTime? ActualIn { get; set; }
    public DateTime? ActualOut { get; set; }

    public int LateMinutes { get; set; }
    public int EarlyOutMinutes { get; set; }
    public int WorkMinutes { get; set; }
    public int OvertimeMinutes { get; set; }

    public string AttendanceStatus { get; set; } = "Present"; // Present | Late | Absent | Leave | Holiday | DayOff | WFH
    public bool IsWithinGeofence { get; set; } = true;
    public bool IsLockedForPayroll { get; set; }
    public string? Notes { get; set; }
}

/// <summary>Approvable Overtime Request (MenuCode: HR_OVERTIME).</summary>
public class HrisOvertimeRequest : ApprovableEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public HrisEmployee Employee { get; set; } = null!;

    public Guid CompanyId { get; set; }
    public HrisCompany Company { get; set; } = null!;

    public DateTime WorkDate { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public decimal DurationHours { get; set; }
    public string OvertimeType { get; set; } = "Workday"; // Workday | Weekend | Holiday
    public string Reason { get; set; } = string.Empty;
    public bool IsAppliedToAttendance { get; set; }
}

/// <summary>Approvable Attendance Correction Request (MenuCode: HR_ATTENDANCE_CORRECTION).</summary>
public class HrisAttendanceCorrection : ApprovableEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public HrisEmployee Employee { get; set; } = null!;

    public Guid CompanyId { get; set; }
    public HrisCompany Company { get; set; } = null!;

    public DateTime WorkDate { get; set; }
    public DateTime? RequestedIn { get; set; }
    public DateTime? RequestedOut { get; set; }
    public string Reason { get; set; } = string.Empty;
    public bool IsAppliedToAttendance { get; set; }
}

// =========================================================================
// 6. LEAVE MANAGEMENT — MASTER, BALANCES, LEDGER & APPROVABLE REQUESTS
// =========================================================================
public class HrisLeaveType : AuditableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = "Annual"; // Annual | Medical | Special | Unpaid
    public bool IsPaid { get; set; } = true;
    public bool DeductsBalance { get; set; } = true;
    public bool RequiresAttachment { get; set; }
    public decimal DefaultQuotaDays { get; set; } = 12m;
    public bool IsActive { get; set; } = true;
}

public class HrisLeavePolicy : AuditableEntity<Guid>
{
    public Guid CompanyId { get; set; }
    public HrisCompany Company { get; set; } = null!;

    public Guid LeaveTypeId { get; set; }
    public HrisLeaveType LeaveType { get; set; } = null!;

    public decimal QuotaDays { get; set; } = 12m;
    public bool CarryForwardAllowed { get; set; } = true;
    public decimal MaxCarryForwardDays { get; set; } = 5m;
    public int ExpiryMonth { get; set; } = 3; // March of next year
    public bool IsActive { get; set; } = true;
}

public class HrisLeaveBalance : AuditableEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public HrisEmployee Employee { get; set; } = null!;

    public Guid LeaveTypeId { get; set; }
    public HrisLeaveType LeaveType { get; set; } = null!;

    public int PeriodYear { get; set; }
    public decimal Entitlement { get; set; }
    public decimal CarryForward { get; set; }
    public decimal Taken { get; set; }
    public decimal PendingReserved { get; set; }

    public decimal AvailableBalance => Entitlement + CarryForward - Taken - PendingReserved;
}

public class HrisLeaveLedger : BaseEntity<Guid>
{
    public Guid LeaveBalanceId { get; set; }
    public HrisLeaveBalance LeaveBalance { get; set; } = null!;

    public Guid? LeaveRequestId { get; set; }
    public string EntryType { get; set; } = string.Empty; // ACCRUAL | RESERVE_ON_SUBMIT | COMMIT_ON_APPROVE | RELEASE_ON_REJECT | REFUND_ON_VOID | ADJUSTMENT
    public decimal DaysDelta { get; set; }
    public decimal BalanceAfter { get; set; }
    public string? Notes { get; set; }
    public string ActorName { get; set; } = "SYSTEM";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Approvable Leave Request (MenuCode: HR_LEAVE_REQUESTS).</summary>
public class HrisLeaveRequest : ApprovableEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public HrisEmployee Employee { get; set; } = null!;

    public Guid CompanyId { get; set; }
    public HrisCompany Company { get; set; } = null!;

    public Guid LeaveTypeId { get; set; }
    public HrisLeaveType LeaveType { get; set; } = null!;

    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string DayPortion { get; set; } = "FullDay"; // FullDay | FirstHalf | SecondHalf
    public decimal TotalDays { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? AttachmentUrl { get; set; }
    public bool IsBalanceReserved { get; set; }
    public bool IsBalanceCommitted { get; set; }
}
