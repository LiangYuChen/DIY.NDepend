namespace DIY.NDepend.Core.TechnicalDebt;

public enum Severity
{
    Low = 0,
    Medium = 1,
    High = 2,
    Critical = 3,
    Blocker = 4
}

public enum DebtRating
{
    A = 0,
    B = 1,
    C = 2,
    D = 3,
    E = 4
}

public readonly record struct Debt(TimeSpan Value) : IComparable<Debt>
{
    public static readonly Debt Zero = new(TimeSpan.Zero);

    public double TotalMinutes => Value.TotalMinutes;
    public double TotalHours => Value.TotalHours;
    public double TotalDays(double hoursPerDay = 8.0) => Value.TotalHours / hoursPerDay;

    public int CompareTo(Debt other) => Value.CompareTo(other.Value);

    public static Debt operator +(Debt a, Debt b) => new(a.Value + b.Value);
    public static Debt operator -(Debt a, Debt b) => new(a.Value - b.Value);
    public static bool operator >(Debt a, Debt b) => a.Value > b.Value;
    public static bool operator <(Debt a, Debt b) => a.Value < b.Value;
    public static bool operator >=(Debt a, Debt b) => a.Value >= b.Value;
    public static bool operator <=(Debt a, Debt b) => a.Value <= b.Value;

    public static Debt FromMinutes(double minutes) => new(TimeSpan.FromMinutes(Math.Max(0, minutes)));
    public static Debt FromHours(double hours) => new(TimeSpan.FromHours(Math.Max(0, hours)));
    public static Debt FromDays(double days, double hoursPerDay = 8.0) => new(TimeSpan.FromHours(Math.Max(0, days) * hoursPerDay));

    public override string ToString() => $"{TotalMinutes:F0} min";
}

public readonly record struct AnnualInterest(TimeSpan Value) : IComparable<AnnualInterest>
{
    public static readonly AnnualInterest Zero = new(TimeSpan.Zero);

    public double TotalMinutes => Value.TotalMinutes;
    public double TotalHours => Value.TotalHours;
    public double TotalDays(double hoursPerDay = 8.0) => Value.TotalHours / hoursPerDay;

    public int CompareTo(AnnualInterest other) => Value.CompareTo(other.Value);

    public static AnnualInterest operator +(AnnualInterest a, AnnualInterest b) => new(a.Value + b.Value);
    public static AnnualInterest operator -(AnnualInterest a, AnnualInterest b) => new(a.Value - b.Value);

    public static AnnualInterest FromMinutes(double minutes) => new(TimeSpan.FromMinutes(Math.Max(0, minutes)));
    public static AnnualInterest FromHours(double hours) => new(TimeSpan.FromHours(Math.Max(0, hours)));
    public static AnnualInterest FromDays(double days, double hoursPerDay = 8.0) => new(TimeSpan.FromHours(Math.Max(0, days) * hoursPerDay));

    public override string ToString() => $"{TotalMinutes:F0} min/yr";
}

public static class DebtExtensions
{
    public static Debt ToDebt(this TimeSpan ts) => new(ts < TimeSpan.Zero ? TimeSpan.Zero : ts);
    public static Debt ToDebt(this int minutes) => Debt.FromMinutes(minutes);
    public static Debt ToDebt(this double minutes) => Debt.FromMinutes(minutes);

    public static AnnualInterest ToAnnualInterest(this TimeSpan ts) => new(ts < TimeSpan.Zero ? TimeSpan.Zero : ts);
    public static AnnualInterest ToAnnualInterest(this int minutes) => AnnualInterest.FromMinutes(minutes);
    public static AnnualInterest ToAnnualInterest(this double minutes) => AnnualInterest.FromMinutes(minutes);

    public static TimeSpan ToMinutes(this int val) => TimeSpan.FromMinutes(Math.Max(0, val));
    public static TimeSpan ToMinutes(this double val) => TimeSpan.FromMinutes(Math.Max(0, val));
    public static TimeSpan ToHours(this int val) => TimeSpan.FromHours(Math.Max(0, val));
    public static TimeSpan ToHours(this double val) => TimeSpan.FromHours(Math.Max(0, val));
    public static TimeSpan ToDays(this int val) => TimeSpan.FromHours(Math.Max(0, val) * 8.0);
    public static TimeSpan ToDays(this double val) => TimeSpan.FromHours(Math.Max(0, val) * 8.0);
}

public sealed class DebtSettings
{
    public double EstimatedManDaysPer1000Loc { get; set; } = 18.0;
    public double NumberOfWorkHourPerDay { get; set; } = 8.0;
    public int NumberOfWorkDayPerYear { get; set; } = 250;
    public decimal MoneyPerManHour { get; set; } = 65.0m;
    public string Currency { get; set; } = "USD";

    // SQALE rating thresholds as % of estimated effort to rewrite application from scratch
    public double A2B_RatingThreshold { get; set; } = 5.0;
    public double B2C_RatingThreshold { get; set; } = 10.0;
    public double C2D_RatingThreshold { get; set; } = 20.0;
    public double D2E_RatingThreshold { get; set; } = 50.0;

    public double EstimatedEffortHours(int totalLoc)
    {
        if (totalLoc <= 0) return 0.0;
        var days = (totalLoc / 1000.0) * EstimatedManDaysPer1000Loc;
        return days * NumberOfWorkHourPerDay;
    }

    public double ComputeDebtRatioPercent(Debt totalDebt, int totalLoc)
    {
        var effortHours = EstimatedEffortHours(totalLoc);
        if (effortHours <= 0) return totalDebt.TotalHours > 0 ? 100.0 : 0.0;
        return Math.Round((totalDebt.TotalHours / effortHours) * 100.0, 2);
    }

    public DebtRating ComputeRating(Debt totalDebt, int totalLoc)
    {
        var ratio = ComputeDebtRatioPercent(totalDebt, totalLoc);
        if (ratio < A2B_RatingThreshold) return DebtRating.A;
        if (ratio < B2C_RatingThreshold) return DebtRating.B;
        if (ratio < C2D_RatingThreshold) return DebtRating.C;
        if (ratio < D2E_RatingThreshold) return DebtRating.D;
        return DebtRating.E;
    }

    public string FormatManDays(Debt debt) => FormatDuration(debt.Value);
    public string FormatManDays(AnnualInterest interest) => FormatDuration(interest.Value);

    public string FormatDuration(TimeSpan duration)
    {
        var totalHours = duration.TotalHours;
        if (totalHours < 1.0)
        {
            return $"{Math.Round(duration.TotalMinutes)} min";
        }
        var days = totalHours / NumberOfWorkHourPerDay;
        if (days >= 1.0)
        {
            return $"{days:F1} days";
        }
        return $"{totalHours:F1} h";
    }

    public decimal ComputeCost(Debt debt) => Math.Round((decimal)debt.TotalHours * MoneyPerManHour, 2);
}
