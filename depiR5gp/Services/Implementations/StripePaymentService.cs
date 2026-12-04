using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using depiR5gp.Models.Orders;
using depiR5gp.Options;
using depiR5gp.Services.Interfaces;
using Microsoft.Extensions.Options;
using Stripe;
using Stripe.Checkout;

namespace depiR5gp.Services.Implementations;

public class StripePaymentService : IStripePaymentService
{
    private readonly StripeOptions _stripeOptions;
    private readonly AppUrlOptions _appUrlOptions;
    private readonly IStripeClient _stripeClient;
    private static readonly HttpClient V2HttpClient = new();

    public StripePaymentService(
        IOptions<StripeOptions> stripeOptions,
        IOptions<AppUrlOptions> appUrlOptions)
    {
        _stripeOptions = stripeOptions.Value;
        _appUrlOptions = appUrlOptions.Value;

        if (string.IsNullOrWhiteSpace(_stripeOptions.SecretKey))
        {
            throw new InvalidOperationException(
                "Missing Stripe:SecretKey configuration. Configure it via 'dotnet user-secrets set \"Stripe:SecretKey\" \"sk_test_...\"' locally or 'Stripe__SecretKey' in Azure App Service.");
        }

        if (string.IsNullOrWhiteSpace(_stripeOptions.WebhookSecret))
        {
            throw new InvalidOperationException(
                "Missing Stripe:WebhookSecret configuration. Configure it via 'dotnet user-secrets set \"Stripe:WebhookSecret\" \"whsec_...\"' locally or 'Stripe__WebhookSecret' in Azure App Service.");
        }

        if (string.IsNullOrWhiteSpace(_appUrlOptions.BaseUrl))
        {
            throw new InvalidOperationException(
                "Missing App:BaseUrl configuration. Configure it via 'dotnet user-secrets set \"App:BaseUrl\" \"https://...\"' locally or 'App__BaseUrl' in Azure App Service.");
        }

        _stripeClient = new StripeClient(_stripeOptions.SecretKey);
    }

    public string GetNormalizedBaseUrl() => _appUrlOptions.GetNormalizedBaseUrl();

    public async Task<(string SessionId, string SessionUrl)> CreateCheckoutSessionAsync(
        Order order,
        string? customerEmail,
        CancellationToken cancellationToken = default)
    {
        string baseUrl = GetNormalizedBaseUrl();
        long amountInPiasters = (long)Math.Round(order.Total * 100m, MidpointRounding.AwayFromZero);

        var options = new SessionCreateOptions
        {
            Mode = "payment",
            SuccessUrl = $"{baseUrl}/Orders/Confirmation/{order.Id}?session_id={{CHECKOUT_SESSION_ID}}",
            CancelUrl = $"{baseUrl}/Checkout?cancelledOrderId={order.Id}",
            CustomerEmail = string.IsNullOrWhiteSpace(customerEmail) ? null : customerEmail.Trim(),
            ClientReferenceId = order.Id.ToString(),
            ExpiresAt = DateTime.UtcNow.AddMinutes(30),
            PaymentIntentData = new SessionPaymentIntentDataOptions
            {
                CaptureMethod = "manual",
                Metadata = new Dictionary<string, string>
                {
                    ["order_id"] = order.Id.ToString(),
                    ["order_reference"] = order.Reference
                }
            },
            Metadata = new Dictionary<string, string>
            {
                ["order_id"] = order.Id.ToString(),
                ["order_reference"] = order.Reference
            },
            LineItems =
            [
                new SessionLineItemOptions
                {
                    Quantity = 1,
                    PriceData = new SessionLineItemPriceDataOptions
                    {
                        Currency = "egp",
                        UnitAmount = amountInPiasters,
                        ProductData = new SessionLineItemPriceDataProductDataOptions
                        {
                            Name = $"SofraDayma Order #{order.Reference}",
                            Description = $"{order.Items.Count} {(order.Items.Count == 1 ? "dish" : "dishes")} for direct kitchen pickup"
                        }
                    }
                }
            ]
        };

        var sessionService = new SessionService(_stripeClient);
        Session session = await sessionService.CreateAsync(options, cancellationToken: cancellationToken);
        return (session.Id, session.Url);
    }

    public async Task<(bool IsPaid, string? PaymentIntentId, string? SessionId)> VerifyCheckoutSessionPaidAsync(
        string sessionId,
        int expectedOrderId,
        CancellationToken cancellationToken = default)
    {
        var (isAuthorizedOrPaid, isCaptured, paymentIntentId, verifiedSessionId) =
            await VerifyCheckoutSessionStatusAsync(sessionId, expectedOrderId, cancellationToken);
        return (isAuthorizedOrPaid && isCaptured, paymentIntentId, verifiedSessionId);
    }

    public async Task<(bool IsAuthorizedOrPaid, bool IsCaptured, string? PaymentIntentId, string? SessionId)> VerifyCheckoutSessionStatusAsync(
        string sessionId,
        int expectedOrderId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return (false, false, null, null);
        }

        try
        {
            var sessionService = new SessionService(_stripeClient);
            Session session = await sessionService.GetAsync(sessionId.Trim(), cancellationToken: cancellationToken);

            int sessionOrderId = 0;
            if (session.Metadata != null && session.Metadata.TryGetValue("order_id", out string? metaOrderId))
            {
                int.TryParse(metaOrderId, out sessionOrderId);
            }
            if (sessionOrderId <= 0 && !string.IsNullOrWhiteSpace(session.ClientReferenceId))
            {
                int.TryParse(session.ClientReferenceId, out sessionOrderId);
            }

            if (sessionOrderId != expectedOrderId)
            {
                return (false, false, null, null);
            }

            if (!string.IsNullOrWhiteSpace(session.PaymentIntentId))
            {
                var piService = new PaymentIntentService(_stripeClient);
                var paymentIntent = await piService.GetAsync(session.PaymentIntentId, cancellationToken: cancellationToken);

                if (string.Equals(paymentIntent.Status, "requires_capture", StringComparison.OrdinalIgnoreCase))
                {
                    return (true, false, paymentIntent.Id, session.Id);
                }

                if (string.Equals(paymentIntent.Status, "succeeded", StringComparison.OrdinalIgnoreCase))
                {
                    return (true, true, paymentIntent.Id, session.Id);
                }
            }

            if (string.Equals(session.PaymentStatus, "paid", StringComparison.OrdinalIgnoreCase))
            {
                return (true, true, session.PaymentIntentId, session.Id);
            }

            return (false, false, null, null);
        }
        catch (StripeException)
        {
            return (false, false, null, null);
        }
    }

    private async Task<(bool Success, string? PaymentIntentId, string? ErrorMessage)> ResolvePaymentIntentIdAsync(
        string stripePaymentReference,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(stripePaymentReference))
        {
            return (false, null, "Missing Stripe payment reference on order.");
        }

        string paymentIntentId = stripePaymentReference.Trim();
        if (paymentIntentId.StartsWith("cs_", StringComparison.OrdinalIgnoreCase))
        {
            var sessionService = new SessionService(_stripeClient);
            var session = await sessionService.GetAsync(paymentIntentId, cancellationToken: cancellationToken);
            if (string.IsNullOrWhiteSpace(session.PaymentIntentId))
            {
                return (false, null, $"Checkout session {paymentIntentId} has no PaymentIntentId.");
            }
            paymentIntentId = session.PaymentIntentId;
        }

        return (true, paymentIntentId, null);
    }

    public async Task<(bool Success, string? PaymentIntentId, string? ErrorMessage)> CapturePaymentIntentAsync(
        string stripePaymentReference,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var resolved = await ResolvePaymentIntentIdAsync(stripePaymentReference, cancellationToken);
            if (!resolved.Success || string.IsNullOrWhiteSpace(resolved.PaymentIntentId))
            {
                return (false, null, resolved.ErrorMessage);
            }

            var piService = new PaymentIntentService(_stripeClient);
            var pi = await piService.GetAsync(resolved.PaymentIntentId, cancellationToken: cancellationToken);

            if (string.Equals(pi.Status, "succeeded", StringComparison.OrdinalIgnoreCase))
            {
                return (true, pi.Id, null);
            }

            if (!string.Equals(pi.Status, "requires_capture", StringComparison.OrdinalIgnoreCase))
            {
                return (false, pi.Id, $"Held authorization is no longer capturable (status: {pi.Status}).");
            }

            var captured = await piService.CaptureAsync(pi.Id, cancellationToken: cancellationToken);
            return (true, captured.Id, null);
        }
        catch (StripeException ex)
        {
            return (false, null, ex.StripeError?.Message ?? ex.Message);
        }
    }

    public async Task<(bool Success, string? PaymentIntentId, string? ErrorMessage)> CancelPaymentIntentAsync(
        string stripePaymentReference,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var resolved = await ResolvePaymentIntentIdAsync(stripePaymentReference, cancellationToken);
            if (!resolved.Success || string.IsNullOrWhiteSpace(resolved.PaymentIntentId))
            {
                return (false, null, resolved.ErrorMessage);
            }

            var piService = new PaymentIntentService(_stripeClient);
            var pi = await piService.GetAsync(resolved.PaymentIntentId, cancellationToken: cancellationToken);

            if (string.Equals(pi.Status, "canceled", StringComparison.OrdinalIgnoreCase))
            {
                return (true, pi.Id, null);
            }

            if (string.Equals(pi.Status, "succeeded", StringComparison.OrdinalIgnoreCase))
            {
                return (false, pi.Id, "Payment has already been captured and must be refunded.");
            }

            var canceled = await piService.CancelAsync(pi.Id, new PaymentIntentCancelOptions
            {
                CancellationReason = "requested_by_customer"
            }, cancellationToken: cancellationToken);

            return (true, canceled.Id, null);
        }
        catch (StripeException ex)
        {
            return (false, null, ex.StripeError?.Message ?? ex.Message);
        }
    }

    public async Task<(bool Success, string? RefundId, string? ErrorMessage)> CreateRefundAsync(
        string stripePaymentReference,
        decimal amount,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var resolved = await ResolvePaymentIntentIdAsync(stripePaymentReference, cancellationToken);
            if (!resolved.Success || string.IsNullOrWhiteSpace(resolved.PaymentIntentId))
            {
                return (false, null, resolved.ErrorMessage);
            }

            long amountInPiasters = (long)Math.Round(amount * 100m, MidpointRounding.AwayFromZero);
            var refundService = new RefundService(_stripeClient);
            var refund = await refundService.CreateAsync(new RefundCreateOptions
            {
                PaymentIntent = resolved.PaymentIntentId,
                Amount = amountInPiasters > 0 ? amountInPiasters : null
            }, cancellationToken: cancellationToken);

            return (true, refund.Id, null);
        }
        catch (StripeException ex)
        {
            return (false, null, ex.StripeError?.Message ?? ex.Message);
        }
    }

    public async Task<(string AccountId, string OnboardingUrl)> CreateExpressOnboardingLinkAsync(
        string? existingAccountId,
        string kitchenName,
        string? email,
        string returnUrl,
        string refreshUrl,
        CancellationToken cancellationToken = default)
    {
        string accountId = existingAccountId?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(accountId))
        {
            var createPayload = new
            {
                contact_email = string.IsNullOrWhiteSpace(email) ? null : email.Trim(),
                display_name = string.IsNullOrWhiteSpace(kitchenName) ? "SofraDayma Kitchen" : kitchenName.Trim(),
                defaults = new
                {
                    responsibilities = new
                    {
                        fees_collector = "stripe",
                        losses_collector = "stripe"
                    }
                },
                dashboard = "express",
                identity = new
                {
                    country = "us"
                },
                configuration = new
                {
                    merchant = new
                    {
                        capabilities = new
                        {
                            card_payments = new
                            {
                                requested = true
                            }
                        }
                    },
                    recipient = new
                    {
                        capabilities = new
                        {
                            stripe_balance = new
                            {
                                stripe_transfers = new
                                {
                                    requested = true
                                }
                            }
                        }
                    }
                },
                include = new[]
                {
                    "configuration.merchant",
                    "configuration.recipient",
                    "identity",
                    "requirements"
                }
            };

            using var accountJson = await SendStripeV2Async(HttpMethod.Post, "https://api.stripe.com/v2/core/accounts", createPayload, cancellationToken);
            accountId = accountJson.RootElement.GetProperty("id").GetString()
                ?? throw new InvalidOperationException("Stripe v2 account creation did not return an account id.");
        }

        var linkPayload = new
        {
            account = accountId,
            use_case = new
            {
                type = "account_onboarding",
                account_onboarding = new
                {
                    collection_options = new
                    {
                        fields = "eventually_due"
                    },
                    return_url = returnUrl,
                    refresh_url = refreshUrl
                }
            }
        };

        using var linkJson = await SendStripeV2Async(HttpMethod.Post, "https://api.stripe.com/v2/core/account_links", linkPayload, cancellationToken);
        string onboardingUrl = linkJson.RootElement.GetProperty("url").GetString()
            ?? throw new InvalidOperationException("Stripe v2 account link creation did not return a URL.");

        return (accountId, onboardingUrl);
    }

    public async Task<bool> IsAccountOnboardedAsync(string stripeAccountId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(stripeAccountId))
        {
            return false;
        }

        try
        {
            string url = $"https://api.stripe.com/v2/core/accounts/{Uri.EscapeDataString(stripeAccountId.Trim())}?include[]=configuration.recipient&include[]=requirements";
            using var doc = await SendStripeV2Async(HttpMethod.Get, url, null, cancellationToken);
            if (doc.RootElement.TryGetProperty("configuration", out var cfg)
                && cfg.TryGetProperty("recipient", out var rec)
                && rec.TryGetProperty("capabilities", out var caps)
                && caps.TryGetProperty("stripe_balance", out var sb)
                && sb.TryGetProperty("stripe_transfers", out var st)
                && st.TryGetProperty("status", out var statusEl))
            {
                string? status = statusEl.GetString();
                if (string.Equals(status, "active", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }
        catch
        {
            // Fall back to v1 check below if needed
        }

        try
        {
            var accountService = new AccountService(_stripeClient);
            var account = await accountService.GetAsync(stripeAccountId.Trim(), cancellationToken: cancellationToken);
            return account.DetailsSubmitted || account.PayoutsEnabled;
        }
        catch (StripeException)
        {
            return false;
        }
    }

    private async Task<JsonDocument> SendStripeV2Async(
        HttpMethod method,
        string url,
        object? payload,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _stripeOptions.SecretKey);
        request.Headers.Add("Stripe-Version", "2026-11-18.preview");

        if (payload is not null)
        {
            string json = JsonSerializer.Serialize(payload, new JsonSerializerOptions
            {
                DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
            });
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        }

        using var response = await V2HttpClient.SendAsync(request, cancellationToken);
        string body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Stripe Connect v2 API error ({(int)response.StatusCode}): {body}");
        }

        return JsonDocument.Parse(body);
    }

    public async Task<(bool Success, string? TransferId, string? ErrorMessage)> CreateConnectTransferAsync(
        string destinationAccountId,
        decimal amount,
        string reference,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(destinationAccountId))
        {
            return (false, null, "Chef has not completed Stripe Connect onboarding.");
        }

        long amountInPiasters = (long)Math.Round(amount * 100m, MidpointRounding.AwayFromZero);
        if (amountInPiasters <= 0)
        {
            return (false, null, "Transfer amount must be greater than zero.");
        }

        try
        {
            var balanceService = new BalanceService(_stripeClient);
            var balance = await balanceService.GetAsync(cancellationToken: cancellationToken);
            bool hasEnoughEgp = balance.Available.Any(b =>
                string.Equals(b.Currency, "egp", StringComparison.OrdinalIgnoreCase) && b.Amount >= amountInPiasters);

            string transferCurrency = "egp";
            long transferAmount = amountInPiasters;

            if (!hasEnoughEgp)
            {
                var usdAvailable = balance.Available.FirstOrDefault(b =>
                    string.Equals(b.Currency, "usd", StringComparison.OrdinalIgnoreCase) && b.Amount > 0);
                if (usdAvailable is not null)
                {
                    // US Stripe Sandbox settles EGP charges into USD; transfer equivalent USD cents.
                    transferCurrency = "usd";
                    transferAmount = Math.Max(50L, (long)Math.Round((amount / 50m) * 100m, MidpointRounding.AwayFromZero));
                }
            }

            var transferService = new TransferService(_stripeClient);
            var transfer = await transferService.CreateAsync(new TransferCreateOptions
            {
                Amount = transferAmount,
                Currency = transferCurrency,
                Destination = destinationAccountId.Trim(),
                TransferGroup = reference,
                Description = $"SofraDayma payout {reference} ({amount:0.00} EGP)",
                Metadata = new Dictionary<string, string>
                {
                    ["original_egp_amount"] = amount.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
                    ["payout_reference"] = reference
                }
            }, cancellationToken: cancellationToken);

            return (true, transfer.Id, null);
        }
        catch (StripeException ex)
        {
            return (false, null, ex.StripeError?.Message ?? ex.Message);
        }
    }
}
