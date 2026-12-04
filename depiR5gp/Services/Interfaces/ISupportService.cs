using depiR5gp.ViewModels.Support;

namespace depiR5gp.Services.Interfaces;

public interface ISupportService
{
    // Customer / Chef
    Task<NewSupportCaseVM> BuildNewCaseFormAsync(int userId, string role, CreateSupportCaseVM? input = null);
    Task<(bool Ok, string Message, int? CaseId)> CreateAsync(int userId, string role, CreateSupportCaseVM vm);
    Task<List<SupportCaseListItemVM>> GetMyCasesAsync(int userId, string? status);
    Task<SupportCaseDetailsVM?> GetMyCaseAsync(int userId, int caseId);
    Task<(bool Ok, string Message)> ReplyAsRequesterAsync(int userId, int caseId, string text);
    Task<(bool Ok, string Message)> ReopenAsync(int userId, int caseId);

    // Admin
    Task<AdminSupportQueueVM> GetQueueAsync(string? status, string? role, string? search);
    Task<SupportCaseDetailsVM?> GetAdminCaseAsync(int caseId, int adminId);
    Task<(bool Ok, string Message)> TakeAsync(int adminId, int caseId);
    Task<(bool Ok, string Message)> AdminReplyAsync(int adminId, int caseId, string text, bool internalNote, bool requestInfo);
    Task<(bool Ok, string Message)> DecideAsync(int adminId, int caseId, string decision, string? note);
    Task<(bool Ok, string Message)> CloseAsync(int adminId, int caseId);
}