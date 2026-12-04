using depiR5gp.Models.Orders;

namespace depiR5gp.Services.Interfaces;

public interface IStripePaymentService
{
    string GetNormalizedBaseUrl();
    Task<(string SessionId, string SessionUrl)> CreateCheckoutSessionAsync(Order order, string? customerEmail, CancellationToken cancellationToken = default);
    Task<(bool IsPaid, string? PaymentIntentId, string? SessionId)> VerifyCheckoutSessionPaidAsync(string sessionId, int expectedOrderId, CancellationToken cancellationToken = default);
    Task<(bool IsAuthorizedOrPaid, bool IsCaptured, string? PaymentIntentId, string? SessionId)> VerifyCheckoutSessionStatusAsync(string sessionId, int expectedOrderId, CancellationToken cancellationToken = default);
    Task<(bool Success, string? PaymentIntentId, string? ErrorMessage)> CapturePaymentIntentAsync(string stripePaymentReference, CancellationToken cancellationToken = default);
    Task<(bool Success, string? PaymentIntentId, string? ErrorMessage)> CancelPaymentIntentAsync(string stripePaymentReference, CancellationToken cancellationToken = default);
    Task<(bool Success, string? RefundId, string? ErrorMessage)> CreateRefundAsync(string stripePaymentReference, decimal amount, CancellationToken cancellationToken = default);
    Task<(string AccountId, string OnboardingUrl)> CreateExpressOnboardingLinkAsync(string? existingAccountId, string kitchenName, string? email, string returnUrl, string refreshUrl, CancellationToken cancellationToken = default);
    Task<bool> IsAccountOnboardedAsync(string stripeAccountId, CancellationToken cancellationToken = default);
    Task<(bool Success, string? TransferId, string? ErrorMessage)> CreateConnectTransferAsync(string destinationAccountId, decimal amount, string reference, CancellationToken cancellationToken = default);
}
