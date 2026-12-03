using depiR5gp.Data;
using depiR5gp.Models.Messaging;
using depiR5gp.Models.Orders;
using depiR5gp.Models.Support;
using depiR5gp.Models.Users;
using depiR5gp.Services.Interfaces;
using depiR5gp.ViewModels.Support;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace depiR5gp.Services.Implementations;

public class SupportService(ApplicationDbContext db, UserManager<AppUser> userManager) : ISupportService
{
    private const int MaxActiveCasesPerUser = 5;
    private static readonly TimeSpan ReopenWindow = TimeSpan.FromDays(7);

    // ===================== Customer / Chef =====================

    public async Task<NewSupportCaseVM> BuildNewCaseFormAsync(int userId, string role, CreateSupportCaseVM? input = null)
    {
        IQueryable<Order> orders = db.Orders.AsNoTracking();
        if (role == AppRoles.Chef)
        {
            var chefId = await db.ChefProfiles.AsNoTracking()
                .Where(c => c.UserId == userId).Select(c => (int?)c.Id).FirstOrDefaultAsync();
            orders = orders.Where(o => o.ChefProfileId == chefId);
        }
        else
        {
            orders = orders.Where(o => o.UserId == userId);
        }

        var list = await orders.OrderByDescending(o => o.CreatedAt).Take(30)
            .Select(o => new { o.Id, o.Reference, o.Total }).ToListAsync();

        return new NewSupportCaseVM
        {
            Input = input ?? new CreateSupportCaseVM(),
            Categories = SupportCategories.For(role).ToList(),
            Orders = list.Select(o => new SupportOrderOptionVM
            {
                Id = o.Id,
                Label = $"#{o.Reference} - {o.Total:0.00} EGP"
            }).ToList()
        };
    }

    public async Task<(bool Ok, string Message, int? CaseId)> CreateAsync(int userId, string role, CreateSupportCaseVM vm)
    {
        if (!SupportCategories.IsValid(role, vm.Category))
            return (false, "Please choose a valid category.", null);

        var active = SupportCaseStatus.Active;
        var activeCount = await db.SupportCases.CountAsync(c => c.UserId == userId && active.Contains(c.Status));
        if (activeCount >= MaxActiveCasesPerUser)
            return (false, $"You already have {MaxActiveCasesPerUser} open tickets. Please wait for them to be handled.", null);

        if (vm.OrderId.HasValue && !await OwnsOrderAsync(userId, role, vm.OrderId.Value))
            return (false, "The selected order was not found on your account.", null);

        var now = DateTime.UtcNow;
        var supportCase = new SupportCase
        {
            UserId = userId,
            OrderId = vm.OrderId,
            Subject = vm.Subject.Trim(),
            Description = vm.Message.Trim(),
            Category = vm.Category,
            RequesterRole = role,
            Status = SupportCaseStatus.Open,
            AwaitingSupport = true,
            CreatedAt = now,
            LastActivityAt = now
        };
        db.SupportCases.Add(supportCase);
        db.SupportCaseStatusHistories.Add(new SupportCaseStatusHistory
        {
            SupportCase = supportCase,
            Status = SupportCaseStatus.Open,
            ChangedByUserId = userId,
            Note = "Ticket created",
            ChangedAt = now
        });
        await db.SaveChangesAsync();

        await NotifyAdminsAsync(supportCase, $"New {role.ToLowerInvariant()} ticket CASE-{supportCase.Id}: {supportCase.Subject}");
        await db.SaveChangesAsync();

        return (true, "Your ticket has been submitted. We'll get back to you soon.", supportCase.Id);
    }

    public async Task<List<SupportCaseListItemVM>> GetMyCasesAsync(int userId, string? status)
    {
        var q = db.SupportCases.AsNoTracking().Where(c => c.UserId == userId);
        if (!string.IsNullOrWhiteSpace(status) && SupportCaseStatus.All.Contains(status))
            q = q.Where(c => c.Status == status);

        return await ProjectList(q.OrderByDescending(c => c.LastActivityAt ?? c.CreatedAt)).ToListAsync();
    }

    public Task<SupportCaseDetailsVM?> GetMyCaseAsync(int userId, int caseId)
        => BuildDetailsAsync(db.SupportCases.Where(c => c.Id == caseId && c.UserId == userId), userId, isAdmin: false);

    public async Task<(bool Ok, string Message)> ReplyAsRequesterAsync(int userId, int caseId, string text)
    {
        text = (text ?? string.Empty).Trim();
        if (text.Length < 2) return (false, "Reply cannot be empty.");
        if (text.Length > 4000) return (false, "Reply is too long (max 4000 characters).");

        var c = await db.SupportCases.FirstOrDefaultAsync(x => x.Id == caseId && x.UserId == userId);
        if (c is null) return (false, "Ticket not found.");
        if (!SupportCaseStatus.Active.Contains(c.Status))
            return (false, "This ticket is no longer open. Reopen it to add a reply.");

        db.CaseMessages.Add(new CaseMessage
        {
            SupportCaseId = c.Id,
            AuthorUserId = userId,
            AuthorRole = c.RequesterRole,
            Text = text
        });
        c.AwaitingSupport = true;
        c.LastActivityAt = DateTime.UtcNow;
        if (c.Status == SupportCaseStatus.WaitingForUser)
            SetStatus(c, SupportCaseStatus.InReview, userId, "Requester replied");

        await NotifyAdminsAsync(c, $"New reply on ticket CASE-{c.Id}");
        await db.SaveChangesAsync();
        return (true, "Reply sent.");
    }

    public async Task<(bool Ok, string Message)> ReopenAsync(int userId, int caseId)
    {
        var c = await db.SupportCases.FirstOrDefaultAsync(x => x.Id == caseId && x.UserId == userId);
        if (c is null) return (false, "Ticket not found.");

        var decided = c.Status is SupportCaseStatus.Resolved or SupportCaseStatus.Rejected;
        if (!decided || !c.DecidedAt.HasValue || DateTime.UtcNow - c.DecidedAt.Value > ReopenWindow)
            return (false, "This ticket can no longer be reopened. Please open a new ticket.");

        c.Decision = null;
        c.DecisionNote = null;
        c.DecidedAt = null;
        c.DecidedByUserId = null;
        c.AwaitingSupport = true;
        SetStatus(c, SupportCaseStatus.Open, userId, "Reopened by requester");

        await NotifyAdminsAsync(c, $"Ticket CASE-{c.Id} was reopened");
        await db.SaveChangesAsync();
        return (true, "Ticket reopened.");
    }

    // ===================== Admin =====================

    public async Task<AdminSupportQueueVM> GetQueueAsync(string? status, string? role, string? search)
    {
        status = string.IsNullOrWhiteSpace(status) ? "active" : status;
        var active = SupportCaseStatus.Active;

        var q = db.SupportCases.AsNoTracking().AsQueryable();
        if (status == "active") q = q.Where(c => active.Contains(c.Status));
        else if (SupportCaseStatus.All.Contains(status)) q = q.Where(c => c.Status == status);

        if (role is AppRoles.Customer or AppRoles.Chef)
            q = q.Where(c => c.RequesterRole == role);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            var idPart = s.StartsWith("CASE-", StringComparison.OrdinalIgnoreCase) ? s[5..] : s;
            q = q.Where(c => c.Subject.Contains(s) || c.Id.ToString() == idPart);
        }

        // Active queue: oldest activity first (SLA). Other tabs: newest first.
        IOrderedQueryable<SupportCase> ordered = status == "active"
            ? q.OrderBy(c => c.LastActivityAt ?? c.CreatedAt)
            : q.OrderByDescending(c => c.LastActivityAt ?? c.CreatedAt);

        var counts = await db.SupportCases.AsNoTracking()
            .GroupBy(c => c.Status)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);

        return new AdminSupportQueueVM
        {
            Items = await ProjectList(ordered).Take(200).ToListAsync(),
            Counts = counts,
            Status = status,
            Role = role,
            Search = search
        };
    }

    public Task<SupportCaseDetailsVM?> GetAdminCaseAsync(int caseId, int adminId)
        => BuildDetailsAsync(db.SupportCases.Where(c => c.Id == caseId), adminId, isAdmin: true);

    public async Task<(bool Ok, string Message)> TakeAsync(int adminId, int caseId)
    {
        var c = await db.SupportCases.FirstOrDefaultAsync(x => x.Id == caseId);
        if (c is null) return (false, "Ticket not found.");
        if (c.Status is not (SupportCaseStatus.Open or SupportCaseStatus.InReview))
            return (false, "Only open tickets can be taken.");

        c.AssignedAdminId = adminId;
        if (c.Status == SupportCaseStatus.Open)
        {
            SetStatus(c, SupportCaseStatus.InReview, adminId, "Ticket taken for review");
            AddNotification(c.UserId, $"Your ticket CASE-{c.Id} is now being reviewed.", $"/Support/CaseDetails/{c.Id}");
        }
        await db.SaveChangesAsync();
        return (true, "Ticket assigned to you.");
    }

    public async Task<(bool Ok, string Message)> AdminReplyAsync(int adminId, int caseId, string text, bool internalNote, bool requestInfo)
    {
        text = (text ?? string.Empty).Trim();
        if (text.Length < 2) return (false, "Message cannot be empty.");
        if (text.Length > 4000) return (false, "Message is too long (max 4000 characters).");

        var c = await db.SupportCases.FirstOrDefaultAsync(x => x.Id == caseId);
        if (c is null) return (false, "Ticket not found.");
        if (c.Status == SupportCaseStatus.Closed) return (false, "This ticket is closed.");

        db.CaseMessages.Add(new CaseMessage
        {
            SupportCaseId = c.Id,
            AuthorUserId = adminId,
            AuthorRole = AppRoles.Admin,
            Text = text,
            IsInternalNote = internalNote
        });

        if (internalNote)
        {
            await db.SaveChangesAsync();
            return (true, "Internal note saved.");
        }

        c.AssignedAdminId ??= adminId;
        c.AwaitingSupport = false;
        c.LastActivityAt = DateTime.UtcNow;

        var isActive = SupportCaseStatus.Active.Contains(c.Status);
        if (isActive && requestInfo)
            SetStatus(c, SupportCaseStatus.WaitingForUser, adminId, "Additional information requested");
        else if (c.Status == SupportCaseStatus.Open)
            SetStatus(c, SupportCaseStatus.InReview, adminId, "Support replied");

        AddNotification(c.UserId,
            requestInfo ? $"Support needs more information on ticket CASE-{c.Id}." : $"Support replied to your ticket CASE-{c.Id}.",
            $"/Support/CaseDetails/{c.Id}");

        await db.SaveChangesAsync();
        return (true, "Reply sent.");
    }

    public async Task<(bool Ok, string Message)> DecideAsync(int adminId, int caseId, string decision, string? note)
    {
        if (decision is not (SupportCaseStatus.Resolved or SupportCaseStatus.Rejected))
            return (false, "Invalid decision.");
        note = note?.Trim();
        if (string.IsNullOrWhiteSpace(note) || note.Length < 5)
            return (false, "A decision note is required so the requester understands the outcome.");
        if (note.Length > 2000) return (false, "Decision note is too long (max 2000 characters).");

        var c = await db.SupportCases.FirstOrDefaultAsync(x => x.Id == caseId);
        if (c is null) return (false, "Ticket not found.");
        if (!SupportCaseStatus.Active.Contains(c.Status))
            return (false, "This ticket already has a final decision.");

        var now = DateTime.UtcNow;
        c.Decision = decision;
        c.DecisionNote = note;
        c.DecidedByUserId = adminId;
        c.DecidedAt = now;
        c.AssignedAdminId ??= adminId;
        c.AwaitingSupport = false;
        SetStatus(c, decision, adminId, note);

        AddNotification(c.UserId,
            decision == SupportCaseStatus.Resolved
                ? $"Your ticket CASE-{c.Id} was resolved."
                : $"Your ticket CASE-{c.Id} was reviewed and rejected.",
            $"/Support/CaseDetails/{c.Id}");

        await db.SaveChangesAsync();
        return (true, $"Ticket marked as {decision}.");
    }

    public async Task<(bool Ok, string Message)> CloseAsync(int adminId, int caseId)
    {
        var c = await db.SupportCases.FirstOrDefaultAsync(x => x.Id == caseId);
        if (c is null) return (false, "Ticket not found.");
        if (c.Status is not (SupportCaseStatus.Resolved or SupportCaseStatus.Rejected))
            return (false, "Only resolved or rejected tickets can be closed.");

        c.ClosedAt = DateTime.UtcNow;
        SetStatus(c, SupportCaseStatus.Closed, adminId, "Ticket closed");
        AddNotification(c.UserId, $"Your support ticket CASE-{c.Id} has been closed.", $"/Support/CaseDetails/{c.Id}");
        await db.SaveChangesAsync();
        return (true, "Ticket closed.");
    }

    // ===================== Helpers =====================

    private async Task<bool> OwnsOrderAsync(int userId, string role, int orderId)
    {
        if (role == AppRoles.Chef)
        {
            var chefId = await db.ChefProfiles.Where(c => c.UserId == userId).Select(c => (int?)c.Id).FirstOrDefaultAsync();
            return chefId.HasValue && await db.Orders.AnyAsync(o => o.Id == orderId && o.ChefProfileId == chefId);
        }
        return await db.Orders.AnyAsync(o => o.Id == orderId && o.UserId == userId);
    }

    private void SetStatus(SupportCase c, string status, int? byUserId, string? note)
    {
        var now = DateTime.UtcNow;
        c.Status = status;
        c.LastActivityAt = now;
        db.SupportCaseStatusHistories.Add(new SupportCaseStatusHistory
        {
            SupportCase = c,
            Status = status,
            ChangedByUserId = byUserId,
            Note = note,
            ChangedAt = now
        });
    }

    private void AddNotification(int userId, string message, string link)
        => db.Notifications.Add(new Notification { UserId = userId, Type = "SupportCase", Message = message, Link = link });

    private async Task NotifyAdminsAsync(SupportCase c, string message)
    {
        List<int> ids;
        if (c.AssignedAdminId.HasValue) ids = [c.AssignedAdminId.Value];
        else ids = (await userManager.GetUsersInRoleAsync(AppRoles.Admin)).Select(u => u.Id).ToList();

        foreach (var id in ids)
            AddNotification(id, message, $"/Admin/Support/Details/{c.Id}");
    }

    private static IQueryable<SupportCaseListItemVM> ProjectList(IQueryable<SupportCase> q) => q.Select(c => new SupportCaseListItemVM
    {
        Id = c.Id,
        Subject = c.Subject,
        Category = c.Category,
        Status = c.Status,
        RequesterRole = c.RequesterRole,
        RequesterName = c.User.FirstName + " " + c.User.LastName,
        OrderReference = c.Order != null ? c.Order.Reference : null,
        AwaitingSupport = c.AwaitingSupport,
        CreatedAt = c.CreatedAt,
        LastActivityAt = c.LastActivityAt ?? c.CreatedAt
    });

    private static string DisplayName(AppUser? u)
    {
        if (u is null) return "System";
        var name = $"{u.FirstName} {u.LastName}".Trim();
        return string.IsNullOrEmpty(name) ? (u.Email ?? "User") : name;
    }

    private static bool IsStaff(string role) => role is AppRoles.Admin or AppRoles.Support;

    private async Task<SupportCaseDetailsVM?> BuildDetailsAsync(IQueryable<SupportCase> scoped, int viewerId, bool isAdmin)
    {
        var c = await scoped.AsNoTracking().AsSplitQuery()
            .Include(x => x.User)
            .Include(x => x.Order)
            .Include(x => x.AssignedAdmin)
            .Include(x => x.Messages).ThenInclude(m => m.AuthorUser)
            .Include(x => x.StatusHistory).ThenInclude(h => h.ChangedByUser)
            .FirstOrDefaultAsync();
        if (c is null) return null;

        var isActive = SupportCaseStatus.Active.Contains(c.Status);
        var decided = c.Status is SupportCaseStatus.Resolved or SupportCaseStatus.Rejected;

        return new SupportCaseDetailsVM
        {
            Id = c.Id,
            Subject = c.Subject,
            Description = c.Description,
            Category = c.Category,
            Status = c.Status,
            RequesterRole = c.RequesterRole,
            RequesterName = DisplayName(c.User),
            OrderId = c.OrderId,
            OrderReference = c.Order?.Reference,
            AssignedAdminName = c.AssignedAdmin is null ? null : DisplayName(c.AssignedAdmin),
            Decision = c.Decision,
            DecisionNote = c.DecisionNote,
            DecidedAt = c.DecidedAt,
            CreatedAt = c.CreatedAt,

            Messages = c.Messages
                .Where(m => isAdmin || !m.IsInternalNote)   // internal notes never reach the requester
                .OrderBy(m => m.CreatedAt)
                .Select(m => new SupportMessageVM
                {
                    AuthorName = !isAdmin && IsStaff(m.AuthorRole) ? "SofraDayma Support" : DisplayName(m.AuthorUser),
                    AuthorRole = m.AuthorRole,
                    Text = m.Text,
                    CreatedAt = m.CreatedAt,
                    IsInternalNote = m.IsInternalNote,
                    IsMine = isAdmin ? IsStaff(m.AuthorRole) : m.AuthorUserId == viewerId
                }).ToList(),

            History = c.StatusHistory
                .OrderBy(h => h.ChangedAt)
                .Select(h => new SupportHistoryVM
                {
                    Status = h.Status,
                    // internal reasoning stays in the decision note / thread; history note is shown as-is
                    Note = h.Note,
                    ChangedByName = h.ChangedByUser is null ? "System"
                        : (!isAdmin && IsStaff(h.ChangedByUser.Id == c.AssignedAdminId ? AppRoles.Admin : string.Empty)
                            ? "SofraDayma Support" : DisplayName(h.ChangedByUser)),
                    ChangedAt = h.ChangedAt
                }).ToList(),

            CanReply = isAdmin ? c.Status != SupportCaseStatus.Closed : isActive,
            CanReopen = !isAdmin && decided && c.DecidedAt.HasValue && DateTime.UtcNow - c.DecidedAt.Value <= ReopenWindow,
            CanTake = isAdmin && c.Status is SupportCaseStatus.Open or SupportCaseStatus.InReview && c.AssignedAdminId != viewerId,
            CanDecide = isAdmin && isActive,
            CanClose = isAdmin && decided
        };
    }
}