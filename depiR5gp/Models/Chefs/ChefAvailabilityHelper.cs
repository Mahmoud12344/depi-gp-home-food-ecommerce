using System.Globalization;

namespace depiR5gp.Models.Chefs;

public sealed record PickupSlotDescriptor(string Value, string Label, string DayGroup);

public sealed record PickupDayDescriptor(
    string DateKey,
    string WeekdayShort,
    string WeekdayFull,
    string DayNumber,
    string MonthShort,
    string RelativeLabel,
    string BusinessHoursLabel,
    bool IsOpenDay,
    List<PickupSlotDescriptor> Slots);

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

        var calendarDays = BuildPickupCalendarDays(chef, localNow, maxDaysAhead);
        foreach (var day in calendarDays)
        {
            options.AddRange(day.Slots);
        }

        return options;
    }

    public static List<PickupDayDescriptor> BuildPickupCalendarDays(
        ChefProfile chef,
        DateTime? localNow = null,
        int maxDaysAhead = DefaultMaxPreOrderDays)
    {
        var daysList = new List<PickupDayDescriptor>();
        if (chef.Status != "Approved" || chef.ManualAvailabilityOverride == false)
        {
            return daysList;
        }

        var effectiveHours = ResolveEffectiveWorkingHours(chef);
        if (effectiveHours.Count == 0)
        {
            return daysList;
        }

        var now = localNow ?? GetCairoNow();
        var inv = CultureInfo.InvariantCulture;
        var hoursByDay = effectiveHours
            .GroupBy(w => w.DayOfWeek)
            .ToDictionary(g => g.Key, g => g.First());

        int days = Math.Clamp(maxDaysAhead, 1, 30);
        for (int dayOffset = 0; dayOffset < days; dayOffset++)
        {
            var date = now.Date.AddDays(dayOffset);
            byte dow = (byte)date.DayOfWeek;
            var daySlots = new List<PickupSlotDescriptor>();
            string businessHoursLabel = "Closed";

            string dayGroup = dayOffset switch
            {
                0 => $"Today · {date.ToString("ddd, MMM d", inv)}",
                1 => $"Tomorrow · {date.ToString("ddd, MMM d", inv)}",
                _ => date.ToString("ddd, MMM d", inv)
            };

            string relativeLabel = dayOffset switch
            {
                0 => "Today",
                1 => "Tomorrow",
                _ => date.ToString("dddd", inv)
            };

            if (hoursByDay.TryGetValue(dow, out var schedule))
            {
                var slotStart = date.Add(schedule.OpenTime.ToTimeSpan());
                var closeAt = date.Add(schedule.CloseTime.ToTimeSpan());
                if (schedule.CloseTime < schedule.OpenTime)
                {
                    closeAt = closeAt.AddDays(1);
                }

                businessHoursLabel = $"{slotStart.ToString("h:mm tt", inv)} – {closeAt.ToString("h:mm tt", inv)}";

                while (slotStart.AddMinutes(30) <= closeAt)
                {
                    if (slotStart > now.AddMinutes(45))
                    {
                        var slotEnd = slotStart.AddMinutes(30);
                        string val = $"{slotStart:yyyy-MM-dd HH:mm} - {slotEnd:HH:mm}";
                        string label = $"{slotStart.ToString("h:mm tt", inv)} – {slotEnd.ToString("h:mm tt", inv)} ({date.ToString("ddd, MMM d", inv)})";
                        daySlots.Add(new PickupSlotDescriptor(val, label, dayGroup));
                    }

                    slotStart = slotStart.AddMinutes(30);
                }
            }

            daysList.Add(new PickupDayDescriptor(
                DateKey: date.ToString("yyyy-MM-dd", inv),
                WeekdayShort: date.ToString("ddd", inv),
                WeekdayFull: date.ToString("dddd", inv),
                DayNumber: date.Day.ToString(inv),
                MonthShort: date.ToString("MMM", inv),
                RelativeLabel: relativeLabel,
                BusinessHoursLabel: businessHoursLabel,
                IsOpenDay: daySlots.Count > 0,
                Slots: daySlots));
        }

        return daysList;
    }

    private static ICollection<ChefWorkingHours> ResolveEffectiveWorkingHours(ChefProfile chef)
    {
        if (chef.WorkingHours is { Count: > 0 })
        {
            return chef.WorkingHours;
        }

        // Only synthesize fallback business hours when the kitchen is manually opened without saved hours
        if (chef.ManualAvailabilityOverride == true)
        {
            var fallback = new List<ChefWorkingHours>(7);
            for (byte dow = 0; dow <= 6; dow++)
            {
                fallback.Add(new ChefWorkingHours
                {
                    ChefProfileId = chef.Id,
                    DayOfWeek = dow,
                    OpenTime = new TimeOnly(10, 0),
                    CloseTime = new TimeOnly(22, 0)
                });
            }
            return fallback;
        }

        return [];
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
