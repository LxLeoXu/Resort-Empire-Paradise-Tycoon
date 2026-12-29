using System;

/// <summary>Local calendar days; the high-water mark never moves backwards.</summary>
[Serializable]
public sealed class DailyRewardCalendar
{
    public int latestSeenDay = -1;
    public int lastClaimDay = -1;
    /// <summary>Odmena po návrate je priznaná, ale ešte nevyzdvihnutá.</summary>
    public bool comebackPending;

    public static int Day(DateTime date) => (int)(date.Date.Ticks / TimeSpan.TicksPerDay);

    public bool Observe(DateTime date, int comebackAfterDays = 0)
    {
        int day = Day(date);
        if (day <= latestSeenDay) return false;
        // latestSeenDay -1 = úplne nová hra, tam odmenu nedávame
        if (comebackAfterDays > 0 && latestSeenDay >= 0 && day - latestSeenDay >= comebackAfterDays)
            comebackPending = true;
        latestSeenDay = day;
        return true;
    }

    public bool CanClaim(DateTime date)
    {
        int day = Day(date);
        return day >= latestSeenDay && day > lastClaimDay;
    }

    public bool IsValid() =>
        latestSeenDay >= -1 &&
        latestSeenDay <= Day(DateTime.MaxValue) &&
        lastClaimDay >= -1 &&
        lastClaimDay <= latestSeenDay;
}