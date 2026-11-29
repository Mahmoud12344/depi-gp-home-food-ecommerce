namespace depiR5gp.Models.Chefs;

public static class ChefAvailabilityHelper
{
    public static DateTime GetCairoNow()
    {
        try
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");
            return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
        }
        catch
        {
            return DateTime.Now;
        }
    }

    public static bool IsWithinWorkingHoursNow(IEnumerable<ChefWorkingHours>? workingHours, DateTime? localNow = null)
    {
        if (workingHours is null) return false;
        var hoursList = workingHours.ToList();
        if (hoursList.Count == 0) return false;

        var now = localNow ?? GetCairoNow();
        var currentTime = TimeOnly.FromDateTime(now);
        byte todayDow = (byte)now.DayOfWeek;

        var today = hoursList.FirstOrDefault(w => w.DayOfWeek == todayDow);
        if (today is not null)
        {
            if (today.CloseTime >= today.OpenTime)
            {
                if (currentTime >= today.OpenTime && currentTime <= today.CloseTime)
                {
                    return true;
                }
            }
            else
            {
                if (currentTime >= today.OpenTime || currentTime <= today.CloseTime)
                {
                    return true;
                }
            }
        }

        byte yesterdayDow = (byte)(((int)todayDow + 6) % 7);
        var yesterday = hoursList.FirstOrDefault(w => w.DayOfWeek == yesterdayDow);
        if (yesterday is not null && yesterday.CloseTime < yesterday.OpenTime && currentTime <= yesterday.CloseTime)
        {
            return true;
        }

        return false;
    }

    public static bool IsOpenForAsap(ChefProfile chef, DateTime? localNow = null)
    {
        if (chef.ManualAvailabilityOverride.HasValue)
        {
            return chef.ManualAvailabilityOverride.Value;
        }

        return chef.IsAcceptingOrders && IsWithinWorkingHoursNow(chef.WorkingHours, localNow);
    }
}
