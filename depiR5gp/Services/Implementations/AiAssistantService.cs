using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using depiR5gp.Data;
using depiR5gp.Models.AIAssistant;
using depiR5gp.Models.Chefs;
using depiR5gp.Models.Users;
using depiR5gp.Options;
using depiR5gp.Services.Interfaces;
using depiR5gp.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace depiR5gp.Services.Implementations;

public partial class AiAssistantService(
    ApplicationDbContext context,
    IHttpClientFactory httpClientFactory,
    IOptions<AiAssistantOptions> options,
    ILogger<AiAssistantService> logger) : IAiAssistantService
{
    private readonly AiAssistantOptions _options = options.Value;

    public async Task<AiAssistantPageVM> GetPageModelAsync(AppUser? user, CancellationToken cancellationToken = default)
    {
        var featured = await GetFeaturedDishesInternalAsync(null, user?.PrimaryArea, user?.Allergies, 4, cancellationToken);
        var dailyLimit = Math.Max(1, _options.DailyRequestLimit);
        var availableModels = GetAvailableModelOptions();

        if (user is null)
        {
            return new AiAssistantPageVM
            {
                IsAuthenticated = false,
                DailyLimit = dailyLimit,
                RemainingQuota = dailyLimit,
                FeaturedDishes = featured,
                AvailableModels = availableModels
            };
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var usage = await context.AssistantUsages
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.UserId == user.Id && u.UsageDate == today, cancellationToken);

        var latestConversation = await context.AssistantConversations
            .AsNoTracking()
            .Where(c => c.UserId == user.Id)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        var messages = latestConversation is null
            ? []
            : await context.AssistantMessages
                .AsNoTracking()
                .Where(m => m.AssistantConversationId == latestConversation.Id)
                .OrderByDescending(m => m.CreatedAt)
                .Take(20)
                .OrderBy(m => m.CreatedAt)
                .Select(m => new AiChatTurnVM
                {
                    Role = m.Role,
                    Content = m.Content,
                    CreatedAt = m.CreatedAt
                })
                .ToListAsync(cancellationToken);

        var recentConversations = await GetRecentConversationsAsync(user, cancellationToken);

        return new AiAssistantPageVM
        {
            ConversationId = latestConversation?.Id,
            IsAuthenticated = true,
            CustomerArea = user.PrimaryArea,
            DietaryPreferences = user.DietaryPreferences,
            Allergies = user.Allergies,
            DailyLimit = dailyLimit,
            RemainingQuota = Math.Max(0, dailyLimit - (usage?.RequestCount ?? 0)),
            Messages = messages,
            FeaturedDishes = featured,
            AvailableModels = availableModels,
            RecentConversations = recentConversations
        };
    }

    public async Task<int?> StartNewConversationAsync(AppUser user, CancellationToken cancellationToken = default)
    {
        var conversation = new AssistantConversation
        {
            UserId = user.Id,
            CreatedAt = DateTime.UtcNow
        };
        context.AssistantConversations.Add(conversation);
        await context.SaveChangesAsync(cancellationToken);
        return conversation.Id;
    }

    public async Task<List<AiConversationSummaryVM>> GetRecentConversationsAsync(AppUser user, CancellationToken cancellationToken = default)
    {
        var convs = await context.AssistantConversations
            .AsNoTracking()
            .Where(c => c.UserId == user.Id)
            .OrderByDescending(c => c.CreatedAt)
            .Take(12)
            .Select(c => new
            {
                c.Id,
                c.CreatedAt,
                MessageCount = c.Messages.Count,
                FirstUserMessage = c.Messages
                    .Where(m => m.Role == "user")
                    .OrderBy(m => m.CreatedAt)
                    .Select(m => m.Content)
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        return convs.Select(c =>
        {
            var title = string.IsNullOrWhiteSpace(c.FirstUserMessage)
                ? "New conversation"
                : c.FirstUserMessage.Trim();
            if (title.Length > 48) title = title[..48].TrimEnd() + "…";

            return new AiConversationSummaryVM
            {
                Id = c.Id,
                Title = title,
                CreatedAt = c.CreatedAt,
                MessageCount = c.MessageCount
            };
        }).ToList();
    }

    public async Task<List<AiChatTurnVM>?> GetConversationMessagesAsync(AppUser user, int conversationId, CancellationToken cancellationToken = default)
    {
        var owned = await context.AssistantConversations
            .AsNoTracking()
            .AnyAsync(c => c.Id == conversationId && c.UserId == user.Id, cancellationToken);

        if (!owned) return null;

        return await context.AssistantMessages
            .AsNoTracking()
            .Where(m => m.AssistantConversationId == conversationId)
            .OrderBy(m => m.CreatedAt)
            .Take(40)
            .Select(m => new AiChatTurnVM
            {
                Role = m.Role,
                Content = m.Content,
                CreatedAt = m.CreatedAt
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> DeleteConversationAsync(AppUser user, int conversationId, CancellationToken cancellationToken = default)
    {
        var conv = await context.AssistantConversations
            .Include(c => c.Messages)
            .FirstOrDefaultAsync(c => c.Id == conversationId && c.UserId == user.Id, cancellationToken);

        if (conv is null) return false;

        context.AssistantMessages.RemoveRange(conv.Messages);
        context.AssistantConversations.Remove(conv);
        await context.SaveChangesAsync(cancellationToken);
        return true;
    }

    public Task<AiAskResponseVM> AskAsync(AppUser? user, AiAskRequestVM request, CancellationToken cancellationToken = default) =>
        AskInternalAsync(user, request, onEvent: null, cancellationToken);

    public Task<AiAskResponseVM> AskStreamAsync(
        AppUser? user,
        AiAskRequestVM request,
        Func<AiStreamEvent, Task> onEvent,
        CancellationToken cancellationToken = default) =>
        AskInternalAsync(user, request, onEvent, cancellationToken);

    private async Task<AiAskResponseVM> AskInternalAsync(
        AppUser? user,
        AiAskRequestVM request,
        Func<AiStreamEvent, Task>? onEvent,
        CancellationToken cancellationToken)
    {
        var prompt = request.Prompt?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(prompt))
        {
            return new AiAskResponseVM { Success = false, ErrorMessage = "Please enter a message first." };
        }

        if (prompt.Length > 1000)
        {
            prompt = prompt[..1000];
        }

        int dailyLimit = Math.Max(1, _options.DailyRequestLimit);
        int remainingQuota = dailyLimit;
        AssistantConversation? conversation = null;
        AssistantUsage? usage = null;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        List<AiChatTurnVM> history = [];

        if (user is not null)
        {
            usage = await context.AssistantUsages
                .FirstOrDefaultAsync(u => u.UserId == user.Id && u.UsageDate == today, cancellationToken);

            if (usage is not null && usage.RequestCount >= dailyLimit)
            {
                return new AiAskResponseVM
                {
                    Success = false,
                    ErrorMessage = $"You have reached your daily AI Assistant limit ({dailyLimit} requests/day). Please try again tomorrow.",
                    RemainingQuota = 0
                };
            }

            if (request.ConversationId.HasValue)
            {
                conversation = await context.AssistantConversations
                    .FirstOrDefaultAsync(c => c.Id == request.ConversationId.Value && c.UserId == user.Id, cancellationToken);
            }

            if (conversation is null && !request.ForceNewConversation)
            {
                conversation = await context.AssistantConversations
                    .Where(c => c.UserId == user.Id)
                    .OrderByDescending(c => c.CreatedAt)
                    .FirstOrDefaultAsync(cancellationToken);
            }

            if (conversation is null)
            {
                conversation = new AssistantConversation { UserId = user.Id, CreatedAt = DateTime.UtcNow };
                context.AssistantConversations.Add(conversation);
                await context.SaveChangesAsync(cancellationToken);
            }

            history = await context.AssistantMessages
                .AsNoTracking()
                .Where(m => m.AssistantConversationId == conversation.Id)
                .OrderByDescending(m => m.CreatedAt)
                .Take(8)
                .OrderBy(m => m.CreatedAt)
                .Select(m => new AiChatTurnVM { Role = m.Role, Content = m.Content, CreatedAt = m.CreatedAt })
                .ToListAsync(cancellationToken);

            remainingQuota = Math.Max(0, dailyLimit - (usage?.RequestCount ?? 0));
        }

        var thinkingSteps = new List<string>();
        var discoveredDishes = new Dictionary<int, AiRecommendedDishVM>();
        string replyText;
        bool usedFallback = false;
        string? modelUsed = null;

        if (!string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            var geminiResult = await CallGeminiWithToolsAsync(
                user, history, prompt, request.Model, thinkingSteps, discoveredDishes, onEvent, cancellationToken);

            if (geminiResult.Success && !string.IsNullOrWhiteSpace(geminiResult.Text))
            {
                replyText = geminiResult.Text;
                modelUsed = ResolveModelLabel(geminiResult.ModelUsed);

                // Only charge daily AI quota when Gemini actually answered (not on local fallback)
                if (user is not null)
                {
                    if (usage is null)
                    {
                        usage = new AssistantUsage { UserId = user.Id, UsageDate = today, RequestCount = 1 };
                        context.AssistantUsages.Add(usage);
                    }
                    else
                    {
                        usage.RequestCount += 1;
                    }
                    remainingQuota = Math.Max(0, dailyLimit - usage.RequestCount);
                }
            }
            else
            {
                usedFallback = true;
                modelUsed = "Local Menu Fallback";
                (replyText, var fallbackDishes) = await BuildLocalFallbackAsync(user, prompt, thinkingSteps, cancellationToken);
                foreach (var d in fallbackDishes) discoveredDishes[d.Id] = d;
                if (onEvent is not null)
                {
                    await onEvent(new AiStreamEvent("token", replyText));
                }
            }
        }
        else
        {
            usedFallback = true;
            modelUsed = "Local Menu Fallback";
            (replyText, var fallbackDishes) = await BuildLocalFallbackAsync(user, prompt, thinkingSteps, cancellationToken);
            foreach (var d in fallbackDishes) discoveredDishes[d.Id] = d;
            if (onEvent is not null)
            {
                await onEvent(new AiStreamEvent("token", replyText));
            }
        }

        // Show ONLY the exact dishes Gemini recommended in its reply (if any were linked).
        // Only fall back to discovered tool dishes if Gemini didn't include explicit links.
        var mentionedIds = DishLinkRegex().Matches(replyText)
            .Select(m => int.TryParse(m.Groups[1].Value, out int id) ? id : 0)
            .Where(id => id > 0)
            .Distinct()
            .ToList();

        var recommended = new List<AiRecommendedDishVM>();
        if (mentionedIds.Count > 0)
        {
            foreach (int id in mentionedIds)
            {
                if (discoveredDishes.TryGetValue(id, out var d))
                {
                    recommended.Add(d);
                }
            }
        }
        else if (discoveredDishes.Count > 0)
        {
            recommended.AddRange(discoveredDishes.Values.Take(6));
        }

        if (user is not null && conversation is not null)
        {
            var now = DateTime.UtcNow;
            context.AssistantMessages.Add(new AssistantMessage
            {
                AssistantConversationId = conversation.Id,
                Role = "user",
                Content = prompt,
                CreatedAt = now
            });
            context.AssistantMessages.Add(new AssistantMessage
            {
                AssistantConversationId = conversation.Id,
                Role = "assistant",
                Content = replyText,
                CreatedAt = now.AddMilliseconds(50)
            });
            await context.SaveChangesAsync(cancellationToken);
        }

        var recentConversations = user is not null
            ? await GetRecentConversationsAsync(user, cancellationToken)
            : [];

        var finalResponse = new AiAskResponseVM
        {
            Success = true,
            ConversationId = conversation?.Id,
            Reply = replyText,
            ThinkingSteps = request.ThinkEnabled ? thinkingSteps : [],
            RecommendedDishes = recommended,
            RemainingQuota = remainingQuota,
            UsedFallback = usedFallback,
            ModelUsed = modelUsed,
            RecentConversations = recentConversations
        };

        if (onEvent is not null)
        {
            await onEvent(new AiStreamEvent("done", DonePayload: finalResponse));
        }

        return finalResponse;
    }

    private List<AiModelOptionVM> GetAvailableModelOptions()
    {
        var list = new List<AiModelOptionVM>
        {
            new()
            {
                Id = string.Empty,
                Label = "Auto",
                Description = "Smart default with automatic fallback"
            }
        };

        foreach (var m in _options.AvailableModels)
        {
            if (string.IsNullOrWhiteSpace(m.Id)) continue;
            list.Add(new AiModelOptionVM
            {
                Id = m.Id.Trim(),
                Label = string.IsNullOrWhiteSpace(m.Label) ? m.Id.Trim() : m.Label.Trim(),
                Description = m.Description ?? string.Empty
            });
        }

        return list;
    }

    private string ResolveModelLabel(string? modelId)
    {
        if (string.IsNullOrWhiteSpace(modelId)) return "Gemini";
        var match = _options.AvailableModels.FirstOrDefault(m =>
            string.Equals(m.Id, modelId, StringComparison.OrdinalIgnoreCase));
        return !string.IsNullOrWhiteSpace(match?.Label) ? match.Label : modelId;
    }

    private async Task<(bool Success, string Text, string? ModelUsed)> CallGeminiWithToolsAsync(
        AppUser? user,
        List<AiChatTurnVM> history,
        string userPrompt,
        string? requestedModel,
        List<string> thinkingSteps,
        Dictionary<int, AiRecommendedDishVM> discoveredDishes,
        Func<AiStreamEvent, Task>? onEvent,
        CancellationToken cancellationToken)
    {
        var models = new List<string>();
        var allowedIds = _options.AvailableModels
            .Select(m => m.Id?.Trim())
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(requestedModel))
        {
            var cleaned = requestedModel.Trim();
            if (allowedIds.Contains(cleaned))
            {
                models.Add(cleaned);
            }
        }

        if (!string.IsNullOrWhiteSpace(_options.PrimaryModel) &&
            !models.Contains(_options.PrimaryModel.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            models.Add(_options.PrimaryModel.Trim());
        }

        if (!string.IsNullOrWhiteSpace(_options.FallbackModel) &&
            !models.Contains(_options.FallbackModel.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            models.Add(_options.FallbackModel.Trim());
        }

        foreach (var model in models)
        {
            bool streamedAnyToken = false;
            try
            {
                var label = ResolveModelLabel(model);
                var stepMsg = $"Analyzing your request with {label}…";
                thinkingSteps.Add(stepMsg);
                if (onEvent is not null)
                {
                    await onEvent(new AiStreamEvent("step", stepMsg));
                }

                Func<AiStreamEvent, Task>? wrappedEvent = onEvent is null
                    ? null
                    : async ev =>
                    {
                        if (ev.Type == "token" && !string.IsNullOrEmpty(ev.Text))
                        {
                            streamedAnyToken = true;
                        }
                        await onEvent(ev);
                    };

                var text = await RunGeminiAgentLoopAsync(
                    model, user, history, userPrompt, thinkingSteps, discoveredDishes, wrappedEvent, cancellationToken);

                if (!string.IsNullOrWhiteSpace(text))
                {
                    return (true, text, model);
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Gemini model {Model} failed during AI Assistant request.", model);
                if (streamedAnyToken)
                {
                    // Avoid double-streaming a second model mid-response
                    break;
                }
            }
        }

        return (false, string.Empty, null);
    }

    private async Task<string> RunGeminiAgentLoopAsync(
        string model,
        AppUser? user,
        List<AiChatTurnVM> history,
        string userPrompt,
        List<string> thinkingSteps,
        Dictionary<int, AiRecommendedDishVM> discoveredDishes,
        Func<AiStreamEvent, Task>? onEvent,
        CancellationToken cancellationToken)
    {
        var systemPrompt = BuildSystemPrompt(user);

        var contents = new JsonArray();
        foreach (var turn in history)
        {
            contents.Add(new JsonObject
            {
                ["role"] = string.Equals(turn.Role, "assistant", StringComparison.OrdinalIgnoreCase) ? "model" : "user",
                ["parts"] = new JsonArray { new JsonObject { ["text"] = turn.Content } }
            });
        }

        contents.Add(new JsonObject
        {
            ["role"] = "user",
            ["parts"] = new JsonArray { new JsonObject { ["text"] = userPrompt } }
        });

        var tools = BuildGeminiToolsSchema();
        var client = httpClientFactory.CreateClient("GeminiAi");
        bool isStreaming = onEvent is not null;
        string endpoint = isStreaming
            ? $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:streamGenerateContent?alt=sse"
            : $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:generateContent";

        const int maxIterations = 5;
        for (int iteration = 0; iteration < maxIterations; iteration++)
        {
            var payload = new JsonObject
            {
                ["systemInstruction"] = new JsonObject
                {
                    ["parts"] = new JsonArray { new JsonObject { ["text"] = systemPrompt } }
                },
                ["contents"] = JsonNode.Parse(contents.ToJsonString()),
                ["tools"] = JsonNode.Parse(tools.ToJsonString()),
                ["generationConfig"] = new JsonObject
                {
                    ["temperature"] = 0.6,
                    ["maxOutputTokens"] = 900
                }
            };

            using var req = new HttpRequestMessage(HttpMethod.Post, endpoint);
            req.Headers.Add("x-goog-api-key", _options.ApiKey);
            req.Content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json");

            var functionCalls = new List<(string Name, JsonElement Args)>();
            var textBuilder = new StringBuilder();
            var collectedModelParts = new JsonArray();

            if (isStreaming)
            {
                using var res = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                if (!res.IsSuccessStatusCode)
                {
                    string errBody = await res.Content.ReadAsStringAsync(cancellationToken);
                    throw new InvalidOperationException($"Gemini API returned {(int)res.StatusCode}: {errBody}");
                }

                await using var stream = await res.Content.ReadAsStreamAsync(cancellationToken);
                using var reader = new StreamReader(stream);

                string? line;
                while ((line = await reader.ReadLineAsync(cancellationToken)) is not null)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (string.IsNullOrWhiteSpace(line) || !line.StartsWith("data:", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var jsonChunk = line["data:".Length..].Trim();
                    if (string.IsNullOrEmpty(jsonChunk) || jsonChunk == "[DONE]") continue;

                    using var doc = JsonDocument.Parse(jsonChunk);
                    if (!doc.RootElement.TryGetProperty("candidates", out var candidates) || candidates.GetArrayLength() == 0)
                    {
                        continue;
                    }

                    var contentEl = candidates[0].GetProperty("content");
                    if (!contentEl.TryGetProperty("parts", out var partsEl))
                    {
                        continue;
                    }

                    foreach (var part in partsEl.EnumerateArray())
                    {
                        if (part.TryGetProperty("thought", out var isThought) && isThought.ValueKind == JsonValueKind.True)
                        {
                            continue;
                        }

                        if (part.TryGetProperty("functionCall", out var fnCall))
                        {
                            string fnName = fnCall.GetProperty("name").GetString() ?? string.Empty;
                            JsonElement fnArgs = fnCall.TryGetProperty("args", out var a) ? a.Clone() : default;
                            functionCalls.Add((fnName, fnArgs));
                            var rawPart = JsonNode.Parse(part.GetRawText());
                            if (rawPart is not null) collectedModelParts.Add(rawPart);
                        }
                        else if (part.TryGetProperty("text", out var txt))
                        {
                            var chunkText = txt.GetString();
                            if (!string.IsNullOrEmpty(chunkText))
                            {
                                textBuilder.Append(chunkText);
                                await onEvent!(new AiStreamEvent("token", chunkText));
                            }
                        }
                    }
                }
            }
            else
            {
                using var res = await client.SendAsync(req, cancellationToken);
                string body = await res.Content.ReadAsStringAsync(cancellationToken);
                if (!res.IsSuccessStatusCode)
                {
                    throw new InvalidOperationException($"Gemini API returned {(int)res.StatusCode}: {body}");
                }

                using var doc = JsonDocument.Parse(body);
                if (!doc.RootElement.TryGetProperty("candidates", out var candidates) || candidates.GetArrayLength() == 0)
                {
                    break;
                }

                var contentEl = candidates[0].GetProperty("content");
                if (!contentEl.TryGetProperty("parts", out var partsEl))
                {
                    break;
                }

                foreach (var part in partsEl.EnumerateArray())
                {
                    if (part.TryGetProperty("thought", out var isThought) && isThought.ValueKind == JsonValueKind.True)
                    {
                        continue;
                    }

                    if (part.TryGetProperty("functionCall", out var fnCall))
                    {
                        string fnName = fnCall.GetProperty("name").GetString() ?? string.Empty;
                        JsonElement fnArgs = fnCall.TryGetProperty("args", out var a) ? a.Clone() : default;
                        functionCalls.Add((fnName, fnArgs));
                        var rawPart = JsonNode.Parse(part.GetRawText());
                        if (rawPart is not null) collectedModelParts.Add(rawPart);
                    }
                    else if (part.TryGetProperty("text", out var txt))
                    {
                        textBuilder.Append(txt.GetString());
                    }
                }
            }

            if (functionCalls.Count == 0)
            {
                thinkingSteps.Add("Formatting your personalized home-kitchen recommendations…");
                return textBuilder.ToString().Trim();
            }

            // Append the model's functionCall turn
            contents.Add(new JsonObject
            {
                ["role"] = "model",
                ["parts"] = collectedModelParts
            });

            // Execute each tool call against our live SQL Server catalog
            var toolResponseParts = new JsonArray();
            foreach (var (fnName, fnArgs) in functionCalls)
            {
                JsonNode? resultNode;
                string stepText;
                if (string.Equals(fnName, "ListActiveKitchens", StringComparison.OrdinalIgnoreCase))
                {
                    string? area = TryGetString(fnArgs, "area");
                    stepText = string.IsNullOrWhiteSpace(area)
                        ? "Checking all active verified home kitchens and neighborhoods…"
                        : $"Checking active verified home kitchens in {area}…";
                    thinkingSteps.Add(stepText);
                    if (onEvent is not null) await onEvent(new AiStreamEvent("step", stepText));

                    var kitchens = await ListActiveKitchensInternalAsync(area, cancellationToken);
                    resultNode = JsonSerializer.SerializeToNode(new
                    {
                        count = kitchens.Count,
                        kitchens
                    });
                }
                else if (string.Equals(fnName, "GetCategoriesAndCuisines", StringComparison.OrdinalIgnoreCase))
                {
                    stepText = "Checking available menu categories and cuisines…";
                    thinkingSteps.Add(stepText);
                    if (onEvent is not null) await onEvent(new AiStreamEvent("step", stepText));
                    var taxonomy = await GetCategoriesAndCuisinesInternalAsync(cancellationToken);
                    resultNode = JsonSerializer.SerializeToNode(taxonomy);
                }
                else if (string.Equals(fnName, "GetDishDetails", StringComparison.OrdinalIgnoreCase))
                {
                    int dishId = TryGetInt(fnArgs, "dishId") ?? 0;
                    stepText = $"Reading full details and verified reviews for dish #{dishId}…";
                    thinkingSteps.Add(stepText);
                    if (onEvent is not null) await onEvent(new AiStreamEvent("step", stepText));
                    var (detailsObj, dishCard) = await GetDishDetailsInternalAsync(dishId, cancellationToken);
                    if (dishCard is not null)
                    {
                        discoveredDishes[dishCard.Id] = dishCard;
                    }
                    resultNode = JsonSerializer.SerializeToNode(detailsObj);
                }
                else if (string.Equals(fnName, "GetMyRecentOrders", StringComparison.OrdinalIgnoreCase))
                {
                    stepText = "Checking your recent SofraDayma orders…";
                    thinkingSteps.Add(stepText);
                    if (onEvent is not null) await onEvent(new AiStreamEvent("step", stepText));
                    var ordersObj = await GetMyRecentOrdersInternalAsync(user, cancellationToken);
                    resultNode = JsonSerializer.SerializeToNode(ordersObj);
                }
                else if (string.Equals(fnName, "SearchPlatformFaqs", StringComparison.OrdinalIgnoreCase))
                {
                    string? faqQuery = TryGetString(fnArgs, "query");
                    stepText = "Checking SofraDayma FAQ & platform policies…";
                    thinkingSteps.Add(stepText);
                    if (onEvent is not null) await onEvent(new AiStreamEvent("step", stepText));
                    var faqsObj = await SearchPlatformFaqsInternalAsync(faqQuery, cancellationToken);
                    resultNode = JsonSerializer.SerializeToNode(faqsObj);
                }
                else
                {
                    List<AiRecommendedDishVM> toolDishes;
                    if (string.Equals(fnName, "SearchDishes", StringComparison.OrdinalIgnoreCase))
                    {
                        string? searchTerm = TryGetString(fnArgs, "searchTerm");
                        string? category = TryGetString(fnArgs, "category");
                        string? cuisine = TryGetString(fnArgs, "cuisine");
                        string? area = TryGetString(fnArgs, "area");
                        decimal? maxPrice = TryGetDecimal(fnArgs, "maxPrice");

                        stepText = BuildSearchStepDescription(searchTerm, category, cuisine, area, maxPrice);
                        thinkingSteps.Add(stepText);
                        if (onEvent is not null) await onEvent(new AiStreamEvent("step", stepText));
                        toolDishes = await SearchDishesInternalAsync(
                            searchTerm, category, cuisine, area, maxPrice, user?.Allergies, 8, cancellationToken);
                    }
                    else
                    {
                        string? area = TryGetString(fnArgs, "area");
                        decimal? maxPrice = TryGetDecimal(fnArgs, "maxPrice");
                        stepText = "Checking top-rated dishes across all open verified kitchens…";
                        thinkingSteps.Add(stepText);
                        if (onEvent is not null) await onEvent(new AiStreamEvent("step", stepText));
                        toolDishes = await GetFeaturedDishesInternalAsync(maxPrice, area, user?.Allergies, 8, cancellationToken);
                    }

                    foreach (var d in toolDishes)
                    {
                        discoveredDishes[d.Id] = d;
                    }

                    resultNode = JsonSerializer.SerializeToNode(new
                    {
                        count = toolDishes.Count,
                        dishes = toolDishes.Select(d => new
                        {
                            d.Id,
                            d.Name,
                            PriceEgp = d.Price,
                            d.KitchenName,
                            d.Area,
                            d.CategoryName,
                            d.CuisineName,
                            d.Rating,
                            DetailsUrl = $"/Dishes/Details/{d.Id}"
                        })
                    });
                }

                toolResponseParts.Add(new JsonObject
                {
                    ["functionResponse"] = new JsonObject
                    {
                        ["name"] = fnName,
                        ["response"] = resultNode
                    }
                });
            }

            contents.Add(new JsonObject
            {
                ["role"] = "user",
                ["parts"] = toolResponseParts
            });
        }

        return string.Empty;
    }

    private static string BuildSystemPrompt(AppUser? user)
    {
        var sb = new StringBuilder();
        sb.AppendLine("You are the SofraDayma AI Culinary Concierge for an Egyptian homemade food marketplace.");
        sb.AppendLine("Your job is to help customers discover real, available homemade dishes from verified home kitchens.");
        sb.AppendLine();
        sb.AppendLine("STRICT RULES:");
        sb.AppendLine("1. ALWAYS use your tools (SearchDishes, GetFeaturedDishes, ListActiveKitchens, GetCategoriesAndCuisines, GetDishDetails, GetMyRecentOrders, SearchPlatformFaqs) before answering about dishes, chefs, neighborhoods, reviews, orders, or platform FAQs/policies. NEVER invent dish names, prices, kitchens, or order statuses.");
        sb.AppendLine("2. Format all prices in Egyptian Pounds (EGP).");
        sb.AppendLine("3. Whenever you mention a dish from tool results, format it as a clickable markdown link: [Dish Name](/Dishes/Details/{Id}). Link kitchens as [Kitchen Name](/Chefs/Details/{Id}) and orders as [Order #{Reference}](/Orders/Track/{Id}).");
        sb.AppendLine("4. Reply in the same language the customer uses (English or Arabic). IMPORTANT: Since dish names, categories, cuisines, and areas are stored in English in the database, ALWAYS translate Arabic food/area keywords into English when passing arguments to SearchDishes, GetFeaturedDishes, or ListActiveKitchens, while still replying in natural Arabic.");
        sb.AppendLine("5. Keep responses warm, concise, and easy to scan with bullet points.");
        sb.AppendLine("6. If no exact match is found, explain clearly and suggest the closest available dishes from GetFeaturedDishes.");

        if (user is not null)
        {
            sb.AppendLine();
            sb.AppendLine("CUSTOMER PROFILE CONTEXT:");
            if (!string.IsNullOrWhiteSpace(user.PrimaryArea))
                sb.AppendLine($"- Preferred pickup area: {user.PrimaryArea}");
            if (!string.IsNullOrWhiteSpace(user.DietaryPreferences))
                sb.AppendLine($"- Dietary preferences: {user.DietaryPreferences}");
            if (!string.IsNullOrWhiteSpace(user.Allergies))
                sb.AppendLine($"- ALLERGIES (strictly avoid): {user.Allergies}");
        }

        return sb.ToString();
    }

    private static JsonArray BuildGeminiToolsSchema() =>
    [
        new JsonObject
        {
            ["functionDeclarations"] = new JsonArray
            {
                new JsonObject
                {
                    ["name"] = "SearchDishes",
                    ["description"] = "Search available homemade dishes in the SofraDayma database by keyword, category, cuisine, pickup area, or max price in EGP.",
                    ["parameters"] = new JsonObject
                    {
                        ["type"] = "OBJECT",
                        ["properties"] = new JsonObject
                        {
                            ["searchTerm"] = new JsonObject { ["type"] = "STRING", ["description"] = "Keyword to match dish name or description (e.g., 'molokhia', 'duck', 'tagine', 'dessert', 'feteer', 'spicy')." },
                            ["category"] = new JsonObject { ["type"] = "STRING", ["description"] = "Optional category name (e.g., 'Main Courses', 'Desserts', 'Appetizers')." },
                            ["cuisine"] = new JsonObject { ["type"] = "STRING", ["description"] = "Optional cuisine name (e.g., 'Egyptian', 'Levantine')." },
                            ["area"] = new JsonObject { ["type"] = "STRING", ["description"] = "Optional Cairo/Giza pickup neighborhood (e.g., 'Maadi', 'Zamalek', 'New Cairo')." },
                            ["maxPrice"] = new JsonObject { ["type"] = "NUMBER", ["description"] = "Optional maximum dish price in EGP." }
                        }
                    }
                },
                new JsonObject
                {
                    ["name"] = "GetFeaturedDishes",
                    ["description"] = "Get a diverse mix of top-rated available dishes across all open home kitchens. Use for open-ended requests like meal planning or popular specials.",
                    ["parameters"] = new JsonObject
                    {
                        ["type"] = "OBJECT",
                        ["properties"] = new JsonObject
                        {
                            ["area"] = new JsonObject { ["type"] = "STRING", ["description"] = "Optional preferred pickup neighborhood." },
                            ["maxPrice"] = new JsonObject { ["type"] = "NUMBER", ["description"] = "Optional maximum price in EGP." }
                        }
                    }
                },
                new JsonObject
                {
                    ["name"] = "ListActiveKitchens",
                    ["description"] = "List all approved, currently open home kitchens, their neighborhoods, ratings, and available dish counts. Use when the customer asks about available chefs, kitchens, or areas.",
                    ["parameters"] = new JsonObject
                    {
                        ["type"] = "OBJECT",
                        ["properties"] = new JsonObject
                        {
                            ["area"] = new JsonObject { ["type"] = "STRING", ["description"] = "Optional neighborhood filter (leave empty to list ALL active kitchens across Cairo and Giza)." }
                        }
                    }
                },
                new JsonObject
                {
                    ["name"] = "GetCategoriesAndCuisines",
                    ["description"] = "Get the exact list of menu categories and cuisines currently available across open kitchens, along with dish counts. Use before filtering by category or cuisine, or when the customer asks what kinds of food are on the menu.",
                    ["parameters"] = new JsonObject
                    {
                        ["type"] = "OBJECT",
                        ["properties"] = new JsonObject()
                    }
                },
                new JsonObject
                {
                    ["name"] = "GetDishDetails",
                    ["description"] = "Get full details for a specific dish by its numeric dishId, including full description, price, kitchen info, and recent approved customer reviews.",
                    ["parameters"] = new JsonObject
                    {
                        ["type"] = "OBJECT",
                        ["properties"] = new JsonObject
                        {
                            ["dishId"] = new JsonObject { ["type"] = "INTEGER", ["description"] = "Numeric ID of the dish." }
                        },
                        ["required"] = new JsonArray { "dishId" }
                    }
                },
                new JsonObject
                {
                    ["name"] = "GetMyRecentOrders",
                    ["description"] = "Get the signed-in customer's 5 most recent SofraDayma orders (order reference, status, payment status, kitchen, total, and items). Use when the customer asks about their order status, past orders, or recommendations based on what they ordered before.",
                    ["parameters"] = new JsonObject
                    {
                        ["type"] = "OBJECT",
                        ["properties"] = new JsonObject()
                    }
                },
                new JsonObject
                {
                    ["name"] = "SearchPlatformFaqs",
                    ["description"] = "Search the SofraDayma FAQ knowledge base managed by platform admins (pickup rules, refunds, cancellations, loyalty points, becoming a chef, payment methods). Use when the customer asks how SofraDayma works or about policies.",
                    ["parameters"] = new JsonObject
                    {
                        ["type"] = "OBJECT",
                        ["properties"] = new JsonObject
                        {
                            ["query"] = new JsonObject { ["type"] = "STRING", ["description"] = "Optional English keyword to filter FAQs (leave empty to retrieve all FAQs)." }
                        }
                    }
                }
            }
        }
    ];

    private async Task<List<AiRecommendedDishVM>> SearchDishesInternalAsync(
        string? searchTerm,
        string? category,
        string? cuisine,
        string? area,
        decimal? maxPrice,
        string? allergies,
        int take,
        CancellationToken cancellationToken)
    {
        var query = BaseAvailableDishesQuery();

        if (maxPrice.HasValue && maxPrice.Value > 0)
        {
            query = query.Where(d => d.Price <= maxPrice.Value);
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            var cat = category.Trim();
            query = query.Where(d => d.Category.Name.Contains(cat));
        }

        if (!string.IsNullOrWhiteSpace(cuisine))
        {
            var cui = cuisine.Trim();
            query = query.Where(d => d.Cuisine.Name.Contains(cui));
        }

        if (!string.IsNullOrWhiteSpace(area))
        {
            var a = area.Trim();
            query = query.Where(d =>
                (d.ChefProfile.Area != null && d.ChefProfile.Area.Contains(a)) ||
                (d.ChefProfile.Address != null && d.ChefProfile.Address.Contains(a)));
        }

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = searchTerm.Trim();
            query = query.Where(d =>
                d.Name.Contains(term) ||
                (d.Description != null && d.Description.Contains(term)) ||
                d.Category.Name.Contains(term) ||
                d.Cuisine.Name.Contains(term) ||
                d.ChefProfile.KitchenName.Contains(term));
        }

        var list = await ProjectDishesAsync(query, allergies, take, cancellationToken);
        if (list.Count == 0 && !string.IsNullOrWhiteSpace(searchTerm))
        {
            // Broaden search by splitting words if exact phrase returned nothing
            var tokens = searchTerm.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(t => t.Length >= 3)
                .Take(3)
                .ToList();

            foreach (var token in tokens)
            {
                var q2 = BaseAvailableDishesQuery().Where(d =>
                    d.Name.Contains(token) ||
                    (d.Description != null && d.Description.Contains(token)) ||
                    d.Category.Name.Contains(token));
                if (maxPrice.HasValue && maxPrice.Value > 0) q2 = q2.Where(d => d.Price <= maxPrice.Value);

                list = await ProjectDishesAsync(q2, allergies, take, cancellationToken);
                if (list.Count > 0) break;
            }
        }

        return list;
    }

    private async Task<List<AiRecommendedDishVM>> GetFeaturedDishesInternalAsync(
        decimal? maxPrice,
        string? area,
        string? allergies,
        int take,
        CancellationToken cancellationToken)
    {
        var query = BaseAvailableDishesQuery();
        if (maxPrice.HasValue && maxPrice.Value > 0)
        {
            query = query.Where(d => d.Price <= maxPrice.Value);
        }

        if (!string.IsNullOrWhiteSpace(area))
        {
            var a = area.Trim();
            var areaMatches = await ProjectDishesAsync(
                query.Where(d =>
                    (d.ChefProfile.Area != null && d.ChefProfile.Area.Contains(a)) ||
                    (d.ChefProfile.Address != null && d.ChefProfile.Address.Contains(a))),
                allergies, take, cancellationToken);
            if (areaMatches.Count > 0) return areaMatches;
        }

        return await ProjectDishesAsync(query, allergies, take, cancellationToken);
    }

    private IQueryable<Models.Menu.Dish> BaseAvailableDishesQuery() =>
        context.Dishes
            .AsNoTracking()
            .Where(d => !d.IsArchived
                        && d.IsAvailable
                        && d.ChefProfile.Status == "Approved"
                        && d.ChefProfile.User.Status == UserStatus.Active
                        && d.ChefProfile.IsAcceptingOrders);

    private async Task<List<object>> ListActiveKitchensInternalAsync(string? area, CancellationToken cancellationToken)
    {
        var query = context.ChefProfiles
            .AsNoTracking()
            .Where(c => c.Status == "Approved"
                        && c.User.Status == UserStatus.Active
                        && c.IsAcceptingOrders);

        if (!string.IsNullOrWhiteSpace(area))
        {
            var a = area.Trim();
            query = query.Where(c =>
                (c.Area != null && c.Area.Contains(a)) ||
                (c.Address != null && c.Address.Contains(a)));
        }

        var chefs = await query
            .Select(c => new
            {
                c.Id,
                c.KitchenName,
                c.Area,
                c.Address,
                c.Bio,
                AvailableDishCount = c.Dishes.Count(d => !d.IsArchived && d.IsAvailable),
                Rating = c.Reviews
                    .Where(r => r.ModerationStatus == "Approved")
                    .Select(r => (double?)r.Rating)
                    .Average() ?? 0.0
            })
            .OrderByDescending(c => c.Rating)
            .ThenByDescending(c => c.AvailableDishCount)
            .Take(20)
            .ToListAsync(cancellationToken);

        return chefs.Select(c => (object)new
        {
            c.Id,
            c.KitchenName,
            Area = !string.IsNullOrWhiteSpace(c.Area) ? PickupAreas.NameOf(c.Area) : (c.Address ?? "Cairo"),
            c.AvailableDishCount,
            Rating = Math.Round(c.Rating, 1),
            ProfileUrl = $"/Chefs/Details/{c.Id}"
        }).ToList();
    }

    private async Task<object> GetCategoriesAndCuisinesInternalAsync(CancellationToken cancellationToken)
    {
        var available = BaseAvailableDishesQuery();

        var categories = await available
            .GroupBy(d => d.Category.Name)
            .Select(g => new { Name = g.Key, DishCount = g.Count() })
            .OrderByDescending(x => x.DishCount)
            .ToListAsync(cancellationToken);

        var cuisines = await available
            .GroupBy(d => d.Cuisine.Name)
            .Select(g => new { Name = g.Key, DishCount = g.Count() })
            .OrderByDescending(x => x.DishCount)
            .ToListAsync(cancellationToken);

        return new { categories, cuisines };
    }

    private async Task<(object Details, AiRecommendedDishVM? Card)> GetDishDetailsInternalAsync(int dishId, CancellationToken cancellationToken)
    {
        if (dishId <= 0)
        {
            return (new { found = false, message = "Invalid dish ID." }, null);
        }

        var dish = await BaseAvailableDishesQuery()
            .Where(d => d.Id == dishId)
            .Select(d => new
            {
                d.Id,
                d.Name,
                d.Description,
                d.Price,
                d.OriginalPrice,
                d.ImageUrl,
                d.ChefProfileId,
                KitchenName = d.ChefProfile.KitchenName,
                Area = d.ChefProfile.Area,
                Address = d.ChefProfile.Address,
                CategoryName = d.Category.Name,
                CuisineName = d.Cuisine.Name,
                Rating = d.ChefProfile.Reviews
                    .Where(r => r.ModerationStatus == "Approved")
                    .Select(r => (double?)r.Rating)
                    .Average() ?? 0.0
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (dish is null)
        {
            return (new { found = false, message = "Dish not found or currently unavailable." }, null);
        }

        var reviews = await context.Reviews
            .AsNoTracking()
            .Where(r => r.ChefProfileId == dish.ChefProfileId && r.ModerationStatus == "Approved")
            .OrderByDescending(r => r.CreatedAt)
            .Take(4)
            .Select(r => new
            {
                r.Rating,
                Comment = r.Comment ?? string.Empty,
                CustomerName = (r.User.FirstName + " " + r.User.LastName).Trim(),
                Date = r.CreatedAt.ToString("yyyy-MM-dd")
            })
            .ToListAsync(cancellationToken);

        var resolvedArea = !string.IsNullOrWhiteSpace(dish.Area) ? PickupAreas.NameOf(dish.Area) : (dish.Address ?? "Cairo");
        var roundedRating = Math.Round(dish.Rating, 1);

        var card = new AiRecommendedDishVM
        {
            Id = dish.Id,
            Name = dish.Name,
            Price = dish.Price,
            OriginalPrice = dish.OriginalPrice,
            ImageUrl = dish.ImageUrl,
            KitchenName = dish.KitchenName,
            Area = resolvedArea,
            CategoryName = dish.CategoryName,
            CuisineName = dish.CuisineName,
            Rating = roundedRating
        };

        var details = new
        {
            found = true,
            dish.Id,
            dish.Name,
            Description = dish.Description ?? string.Empty,
            PriceEgp = dish.Price,
            OriginalPriceEgp = dish.OriginalPrice,
            dish.CategoryName,
            dish.CuisineName,
            dish.KitchenName,
            Area = resolvedArea,
            KitchenRating = roundedRating,
            DetailsUrl = $"/Dishes/Details/{dish.Id}",
            ChefUrl = $"/Chefs/Details/{dish.ChefProfileId}",
            RecentKitchenReviews = reviews
        };

        return (details, card);
    }

    private async Task<object> GetMyRecentOrdersInternalAsync(AppUser? user, CancellationToken cancellationToken)
    {
        if (user is null)
        {
            return new
            {
                authenticated = false,
                message = "The customer is not signed in. Invite them to sign in at /Account/Login to check their orders."
            };
        }

        var orders = await context.Orders
            .AsNoTracking()
            .Where(o => o.UserId == user.Id)
            .OrderByDescending(o => o.CreatedAt)
            .Take(5)
            .Select(o => new
            {
                o.Id,
                o.Reference,
                o.Status,
                o.PaymentStatus,
                o.PaymentMethod,
                TotalEgp = o.Total,
                o.PickupSlot,
                KitchenName = o.ChefProfile.KitchenName,
                CreatedAt = o.CreatedAt.ToString("yyyy-MM-dd HH:mm"),
                DetailsUrl = $"/Orders/Track/{o.Id}",
                Items = o.Items.Select(i => new
                {
                    i.DishId,
                    i.DishName,
                    i.Quantity,
                    UnitPriceEgp = i.UnitPrice
                }).ToList()
            })
            .ToListAsync(cancellationToken);

        return new
        {
            authenticated = true,
            count = orders.Count,
            orders
        };
    }

    private async Task<object> SearchPlatformFaqsInternalAsync(string? query, CancellationToken cancellationToken)
    {
        var q = context.Faqs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            var filtered = await q
                .Where(f => f.Question.Contains(term) || f.Answer.Contains(term))
                .OrderByDescending(f => f.UpdatedAt)
                .Take(8)
                .Select(f => new { f.Question, f.Answer })
                .ToListAsync(cancellationToken);

            if (filtered.Count > 0)
            {
                return new { count = filtered.Count, faqs = filtered };
            }
        }

        var all = await q
            .OrderByDescending(f => f.UpdatedAt)
            .Take(10)
            .Select(f => new { f.Question, f.Answer })
            .ToListAsync(cancellationToken);

        return new { count = all.Count, faqs = all };
    }

    private async Task<List<AiRecommendedDishVM>> ProjectDishesAsync(
        IQueryable<Models.Menu.Dish> query,
        string? allergies,
        int take,
        CancellationToken cancellationToken)
    {
        var raw = await query
            .Select(d => new
            {
                d.Id,
                d.ChefProfileId,
                d.Name,
                d.Description,
                d.Price,
                d.OriginalPrice,
                d.ImageUrl,
                KitchenName = d.ChefProfile.KitchenName,
                Area = d.ChefProfile.Area,
                Address = d.ChefProfile.Address,
                CategoryName = d.Category.Name,
                CuisineName = d.Cuisine.Name,
                Rating = d.ChefProfile.Reviews
                    .Where(r => r.ModerationStatus == "Approved")
                    .Select(r => (double?)r.Rating)
                    .Average() ?? 0.0
            })
            .OrderByDescending(d => d.Rating)
            .ThenByDescending(d => d.Price)
            .Take(40)
            .ToListAsync(cancellationToken);

        var allergyTokens = string.IsNullOrWhiteSpace(allergies)
            ? []
            : allergies.Split([',', ';', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(t => t.Length >= 3)
                .ToList();

        var safe = raw
            .Where(d => allergyTokens.Count == 0 || !allergyTokens.Any(a =>
                d.Name.Contains(a, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(d.Description) && d.Description.Contains(a, StringComparison.OrdinalIgnoreCase))))
            .ToList();

        // Diversify across kitchens (round-robin: 1st dish from each kitchen, then 2nd, etc.)
        // so one chef never monopolizes all recommendations.
        var grouped = safe
            .GroupBy(d => d.ChefProfileId)
            .Select(g => g.ToList())
            .ToList();

        var diverse = new List<AiRecommendedDishVM>(take);
        int round = 0;
        while (diverse.Count < take)
        {
            bool addedAny = false;
            foreach (var group in grouped)
            {
                if (round < group.Count)
                {
                    var d = group[round];
                    diverse.Add(new AiRecommendedDishVM
                    {
                        Id = d.Id,
                        Name = d.Name,
                        Price = d.Price,
                        OriginalPrice = d.OriginalPrice,
                        ImageUrl = d.ImageUrl,
                        KitchenName = d.KitchenName,
                        Area = !string.IsNullOrWhiteSpace(d.Area) ? PickupAreas.NameOf(d.Area) : (d.Address ?? "Cairo"),
                        CategoryName = d.CategoryName,
                        CuisineName = d.CuisineName,
                        Rating = Math.Round(d.Rating, 1)
                    });
                    addedAny = true;
                    if (diverse.Count >= take) break;
                }
            }
            if (!addedAny) break;
            round++;
        }

        return diverse;
    }

    private async Task<(string Reply, List<AiRecommendedDishVM> Dishes)> BuildLocalFallbackAsync(
        AppUser? user,
        string prompt,
        List<string> thinkingSteps,
        CancellationToken cancellationToken)
    {
        thinkingSteps.Add("Searching verified home kitchens directly in our live menu…");

        decimal? maxPrice = null;
        var priceMatch = PriceRegex().Match(prompt);
        if (priceMatch.Success && decimal.TryParse(priceMatch.Groups[1].Value, out var parsedPrice))
        {
            maxPrice = parsedPrice;
        }

        var dishes = await SearchDishesInternalAsync(prompt, null, null, null, maxPrice, user?.Allergies, 4, cancellationToken);
        if (dishes.Count == 0)
        {
            dishes = await GetFeaturedDishesInternalAsync(maxPrice, user?.PrimaryArea, user?.Allergies, 4, cancellationToken);
        }

        if (dishes.Count == 0)
        {
            return ("I couldn't find any currently available dishes matching that right now. Try browsing our full menu or adjusting your budget!", []);
        }

        var sb = new StringBuilder();
        sb.AppendLine("Here are real, currently available dishes from our verified home kitchens:");
        sb.AppendLine();
        foreach (var d in dishes)
        {
            sb.AppendLine($"• [{d.Name}](/Dishes/Details/{d.Id}) — **{d.Price:0.##} EGP** · {d.KitchenName} ({d.Area})");
        }
        sb.AppendLine();
        sb.Append("Click any dish above or use the cards on the right to view full details or add directly to your cart.");
        return (sb.ToString(), dishes);
    }

    private static string BuildSearchStepDescription(
        string? searchTerm, string? category, string? cuisine, string? area, decimal? maxPrice)
    {
        var filters = new List<string>();
        if (!string.IsNullOrWhiteSpace(searchTerm)) filters.Add($"\"{searchTerm}\"");
        if (!string.IsNullOrWhiteSpace(category)) filters.Add(category);
        if (!string.IsNullOrWhiteSpace(cuisine)) filters.Add(cuisine);
        if (!string.IsNullOrWhiteSpace(area)) filters.Add($"in {area}");
        if (maxPrice.HasValue) filters.Add($"under {maxPrice.Value:0} EGP");

        return filters.Count > 0
            ? $"Searching live home kitchens for {string.Join(", ", filters)}…"
            : "Scanning available dishes across verified home kitchens…";
    }

    private static string? TryGetString(JsonElement el, string prop) =>
        el.ValueKind == JsonValueKind.Object && el.TryGetProperty(prop, out var val) && val.ValueKind == JsonValueKind.String
            ? val.GetString()
            : null;

    private static decimal? TryGetDecimal(JsonElement el, string prop)
    {
        if (el.ValueKind != JsonValueKind.Object || !el.TryGetProperty(prop, out var val)) return null;
        if (val.ValueKind == JsonValueKind.Number && val.TryGetDecimal(out var dec)) return dec;
        if (val.ValueKind == JsonValueKind.String && decimal.TryParse(val.GetString(), out var parsed)) return parsed;
        return null;
    }

    private static int? TryGetInt(JsonElement el, string prop)
    {
        if (el.ValueKind != JsonValueKind.Object || !el.TryGetProperty(prop, out var val)) return null;
        if (val.ValueKind == JsonValueKind.Number && val.TryGetInt32(out var i)) return i;
        if (val.ValueKind == JsonValueKind.String && int.TryParse(val.GetString(), out var parsed)) return parsed;
        return null;
    }

    [GeneratedRegex(@"/Dishes/Details/(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex DishLinkRegex();

    [GeneratedRegex(@"(?:under|below|max|less than|<|أقل من)\s*(\d+(?:\.\d+)?)", RegexOptions.IgnoreCase)]
    private static partial Regex PriceRegex();
}
