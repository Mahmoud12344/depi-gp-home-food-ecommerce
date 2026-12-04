using System.Globalization;

namespace depiR5gp.Models.Chefs;

public sealed record PickupSlotDescriptor(string Value, string Label, string DayGroup);

public static class ChefAvailabilityHelper
{
    public const int DefaultMaxPreOrderDays = 14;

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

    public static bool CanSchedulePreOrder(
        ChefProfile chef,
        DateTime? localNow = null,
        int maxDaysAhead = DefaultMaxPreOrderDays)
    {
        if (chef.Status != "Approved" || chef.ManualAvailabilityOverride == false)
        {
            return false;
        }

        return BuildScheduledSlots(chef, localNow, maxDaysAhead, includeAsap: false).Count > 0;
    }

    public static bool CanAcceptAnyOrder(
        ChefProfile chef,
        DateTime? localNow = null,
        int maxDaysAhead = DefaultMaxPreOrderDays)
    {
        if (chef.Status != "Approved" || chef.ManualAvailabilityOverride == false)
        {
            return false;
        }

        return IsOpenForAsap(chef, localNow) || CanSchedulePreOrder(chef, localNow, maxDaysAhead);
    }

    public static List<PickupSlotDescriptor> BuildScheduledSlots(
        ChefProfile chef,
        DateTime? localNow = null,
        int maxDaysAhead = DefaultMaxPreOrderDays,
        bool includeAsap = true)
    {
        var options = new List<PickupSlotDescriptor>();
        if (chef.Status != "Approved" || chef.ManualAvailabilityOverride == false)
        {
            return options;
        }

        if (includeAsap && IsOpenForAsap(chef, localNow))
        {
            options.Add(new PickupSlotDescriptor(
                "ASAP",
                "ASAP (Freshly prepared, ~45 mins)",
                "Immediate"));
        }

        var workingHours = chef.WorkingHours;
        if (workingHours is null || workingHours.Count == 0)
        {
            return options;
        }

        var now = localNow ?? GetCairoNow();
        var hoursByDay = workingHours
            .GroupBy(w => w.DayOfWeek)
            .ToDictionary(g => g.Key, g => g.First());

        int days = Math.Clamp(maxDaysAhead, 1, 30);
        for (int dayOffset = 0; dayOffset < days; dayOffset++)
        {
            var date = now.Date.AddDays(dayOffset);
            byte dow = (byte)date.DayOfWeek;
            if (!hoursByDay.TryGetValue(dow, out var schedule)) continue;

            var slotStart = date.Add(schedule.OpenTime.ToTimeSpan());
            var closeAt = date.Add(schedule.CloseTime.ToTimeSpan());
            if (schedule.CloseTime < schedule.OpenTime)
            {
                closeAt = closeAt.AddDays(1);
            }

            string dayGroup = dayOffset switch
            {
                0 => $"Today · {date.ToString("ddd, MMM d", CultureInfo.InvariantCulture)}",
                1 => $"Tomorrow · {date.ToString("ddd, MMM d", CultureInfo.InvariantCulture)}",
                _ => date.ToString("ddd, MMM d", CultureInfo.InvariantCulture)
            };

            while (slotStart.AddMinutes(30) <= closeAt)
            {
                if (slotStart > now.AddMinutes(45))
                {
                    var slotEnd = slotStart.AddMinutes(30);
                    string val = $"{slotStart:yyyy-MM-dd HH:mm} - {slotEnd:HH:mm}";
                    string label = $"{slotStart.ToString("h:mm tt", CultureInfo.InvariantCulture)} – {slotEnd.ToString("h:mm tt", CultureInfo.InvariantCulture)} ({date.ToString("ddd, MMM d", CultureInfo.InvariantCulture)})";
                    options.Add(new PickupSlotDescriptor(val, label, dayGroup));
                }

                slotStart = slotStart.AddMinutes(30);
            }
        }

        return options;
    }

    public static string? GetNextAvailableSlotLabel(
        ChefProfile chef,
        DateTime? localNow = null,
        int maxDaysAhead = DefaultMaxPreOrderDays)
    {
        var firstScheduled = BuildScheduledSlots(chef, localNow, maxDaysAhead, includeAsap: false).FirstOrDefault();
        if (firstScheduled is null) return null;

        int dashIdx = firstScheduled.Label.IndexOf(" – ", StringComparison.Ordinal);
        string startTime = dashIdx > 0 ? firstScheduled.Label[..dashIdx] : firstScheduled.Label;
        return $"{firstScheduled.DayGroup} at {startTime}";
    }
}
