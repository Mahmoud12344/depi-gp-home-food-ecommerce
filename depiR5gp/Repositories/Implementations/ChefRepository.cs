using System.Globalization;
using depiR5gp.Data;
using depiR5gp.Models.Chefs;
using depiR5gp.Models.Menu;
using depiR5gp.Models.Users;
using depiR5gp.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace depiR5gp.Repositories.Implementations;

public class ChefRepository(ApplicationDbContext context) : GenericRepository<ChefProfile>(context), IChefRepository
{
    private static readonly string[] ShortDayNames = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];

    public static string? FormatWorkingHoursSummary(IEnumerable<ChefWorkingHours>? hours)
    {
        if (hours is null) return null;
        var ordered = hours.OrderBy(w => w.DayOfWeek).ToList();
        if (ordered.Count == 0) return null;

        var first = ordered[0];
        string openStr = DateTime.Today.Add(first.OpenTime.ToTimeSpan()).ToString("h:mm tt", CultureInfo.InvariantCulture);
        string closeStr = DateTime.Today.Add(first.CloseTime.ToTimeSpan()).ToString("h:mm tt", CultureInfo.InvariantCulture);

        string daysLabel = ordered.Count == 7
            ? "Daily"
            : string.Join(", ", ordered.Select(w => w.DayOfWeek < ShortDayNames.Length ? ShortDayNames[w.DayOfWeek] : $"Day {w.DayOfWeek}"));

        return $"{openStr} - {closeStr} ({daysLabel})";
    }
    public async Task<bool> HasPendingOrApprovedApplicationAsync(int userId)
    {
        return await _context.ChefProfiles
            .AnyAsync(c => c.UserId == userId && (c.Status == "Pending" || c.Status == "Approved"));
    }

    public async Task<ChefProfile?> GetByUserIdAsync(int userId)
    {
        return await _context.ChefProfiles
            .Include(c => c.User)
            .Include(c => c.Documents)
            .Include(c => c.WorkingHours)
            .FirstOrDefaultAsync(c => c.UserId == userId);
    }

    public async Task<ChefProfile?> GetByIdWithDetailsAsync(int id)
    {
        return await _context.ChefProfiles
            .AsSplitQuery()
            .Include(c => c.User)
            .Include(c => c.Documents)
            .Include(c => c.WorkingHours)
            .Include(c => c.Dishes)
                .ThenInclude(d => d.Category)
            .Include(c => c.Dishes)
                .ThenInclude(d => d.Cuisine)
            .Include(c => c.Reviews)
                .ThenInclude(r => r.User)
            .FirstOrDefaultAsync(c => c.Id == id);
    }

    public async Task<List<ChefProfile>> GetApplicationsAsync(string? status = null)
    {
        var query = _context.ChefProfiles
            .AsNoTracking()
            .Include(c => c.User)
            .Include(c => c.Documents)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            if (status.Equals("Suspended", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(c =>
                    c.User.Status == UserStatus.Suspended ||
                    c.User.Status == UserStatus.SuspensionPending);
            }
            else
            {
                query = query.Where(c => c.Status == status);
            }
        }

        return await query
            .OrderByDescending(c => c.Status == "Pending")
            .ThenByDescending(c => c.Id)
            .ToListAsync();
    }

    public async Task<List<ChefCardViewModel>> SearchAsync(ChefFilterViewModel f)
    {
        var q = _context.ChefProfiles.AsNoTracking()
            .Where(c => c.Status == "Approved" && c.User.Status == UserStatus.Active);

        if (f.Search is { } s)
            q = q.Where(c => c.KitchenName.Contains(s)
                          || (c.Bio != null && c.Bio.Contains(s))
                          || (c.User.FirstName + " " + c.User.LastName).Contains(s));
        if (f.Area != null) q = q.Where(c => c.Area == f.Area);

        var rows = await q.OrderBy(c => c.KitchenName).Select(c => new
        {
            c.Id,
            c.KitchenName,
            ChefName = c.User.FirstName + " " + c.User.LastName,
            c.PhotoUrl,
            c.Bio,
            c.Area,
            c.IsAcceptingOrders,
            Rating = c.Reviews.Where(r => r.ModerationStatus == "Approved").Average(r => (double?)r.Rating) ?? 0,
            ReviewCount = c.Reviews.Count(r => r.ModerationStatus == "Approved"),
            WorkingHours = c.WorkingHours.OrderBy(w => w.DayOfWeek).ToList()
        }).ToListAsync();

        return rows.Select(c => new ChefCardViewModel
        {
            Id = c.Id,
            KitchenName = c.KitchenName,
            ChefName = c.ChefName,
            PhotoUrl = c.PhotoUrl,
            Bio = c.Bio,
            Area = c.Area,
            IsAcceptingOrders = c.IsAcceptingOrders,
            Rating = c.Rating,
            ReviewCount = c.ReviewCount,
            WorkingHoursSummary = FormatWorkingHoursSummary(c.WorkingHours)
        }).ToList();
    }

    public async Task<List<FilterOption>> GetAreaOptionsAsync() =>
        await _context.ChefProfiles.AsNoTracking()
            .Where(c => c.Status == "Approved" && c.User.Status == UserStatus.Active && c.Area != null)
            .GroupBy(c => c.Area!)
            .Select(g => new FilterOption { Value = g.Key, Name = g.Key, Count = g.Count() })
            .ToListAsync();
}

