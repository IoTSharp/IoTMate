using System.Collections.Generic;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using IoTMate.OnlineApi.Data;

namespace IoTMate.OnlineApi.Services;

public static class GenerationEndpoints
{
    private static readonly object ImageTool = new
    {
        type = "function",
        function = new
        {
            name = "generate_image",
            description = "Generate an image from the user's request and save it to the current IoTMate conversation.",
            parameters = new
            {
                type = "object",
                properties = new
                {
                    prompt = new { type = "string", description = "The complete image prompt." },
                    size = new { type = "string", @enum = new[] { "1024x1024", "1536x1024", "1024x1536" } },
                },
                required = new[] { "prompt" },
                additionalProperties = false,
            },
        },
    };

    /// <summary>
    /// Streams ordinary chat completions as server-sent events. Image requests
    /// and JSON callers continue through GenerateAsync so their existing
    /// persistence and retry behavior is preserved.
    /// </summary>
    public static async Task StreamChatAsync(
        HttpContext context,
        Guid id,
        GenerateRequest request,
        IoTMateDbContext db,
        Sub2ApiSessionService sessions,
        Sub2ApiClient client,
        string userId,
        CancellationToken ct,
        PlatformContext? plan = null)
    {
        var prompt = request.Prompt?.Trim();
        if (string.IsNullOrWhiteSpace(prompt))
        {
            await WriteEventAsync(context.Response, new { type = "error", message = "请输入内容。" }, ct);
            return;
        }
        if (request.Mode != "chat")
        {
            await WriteEventAsync(context.Response, new { type = "error", message = "流式输出仅支持文字对话。" }, ct);
            return;
        }

        var conversation = await db.Conversations.Include(item => item.Messages)
            .SingleOrDefaultAsync(item => item.Id == id && item.UserId == userId, ct);
        if (conversation is null)
        {
            await WriteEventAsync(context.Response, new { type = "error", message = "会话不存在。" }, ct);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status200OK;
        context.Response.ContentType = "text/event-stream; charset=utf-8";
        context.Response.Headers.CacheControl = "no-cache, no-transform";
        context.Response.Headers.Append("X-Accel-Buffering", "no");
        await context.Response.StartAsync(ct);
        await WriteEventAsync(context.Response, new { type = "start" }, ct);

        try
        {
            var userMessage = new ConversationMessage
            {
                ConversationId = id,
                UserId = userId,
                Role = "user",
                Mode = "chat",
                Content = prompt,
                Model = request.Model,
            };
            conversation.Messages.Add(userMessage);
            db.ConversationMessages.Add(userMessage);
            conversation.UpdatedAt = DateTimeOffset.UtcNow;
            if (conversation.Messages.Count == 1) conversation.Title = prompt.Length > 28 ? prompt[..28] + "…" : prompt;
            await db.SaveChangesAsync(ct);

            var user = await db.Users.SingleAsync(item => item.Id == userId, ct);
            var accessToken = await sessions.GetGatewayKeyAsync(user, ct);
            var history = conversation.Messages.OrderBy(item => item.CreatedAt).TakeLast(12)
                .Select(item => new { role = item.Role, content = item.Content }).ToList<object>();
            if (plan != null) plan.AddTo(history);
            else history.Insert(0, new { role = "system", content = "You are IoTMate. Answer the user clearly and directly." });

            var chatRequest = CreateChatCompletionRequest(request.Model, history, request.Reasoning, 0.7);
            chatRequest["stream"] = true;
            using var response = await client.SendAsync(
                "/v1/chat/completions",
                HttpMethod.Post,
                accessToken,
                JsonSerializer.SerializeToUtf8Bytes(chatRequest),
                "application/json",
                ct);
            if (!response.IsSuccessStatusCode)
            {
                var errorText = await response.Content.ReadAsStringAsync(ct);
                var message = TryReadErrorMessage(errorText) ?? "所选模型未能完成请求，请检查模型可用性。";
                await WriteEventAsync(context.Response, new { type = "error", message }, ct);
                return;
            }

            var content = new StringBuilder();
            await using var upstream = await response.Content.ReadAsStreamAsync(ct);
            using var reader = new StreamReader(upstream, Encoding.UTF8);
            var dataLines = new List<string>(4);
            var lineCount = 0;
            while (lineCount++ < 100000 && !ct.IsCancellationRequested)
            {
                var line = await reader.ReadLineAsync(ct);
                if (line is null) break;
                if (line.Length == 0)
                {
                    if (dataLines.Count > 0)
                    {
                        await ProcessSseDataAsync(dataLines, content, context.Response, ct);
                        dataLines.Clear();
                    }
                    continue;
                }
                if (line.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                    dataLines.Add(line[5..].TrimStart());
            }
            if (dataLines.Count > 0) await ProcessSseDataAsync(dataLines, content, context.Response, ct);

            if (content.Length == 0)
            {
                await WriteEventAsync(context.Response, new { type = "error", message = "服务返回了空消息，请稍后再试。" }, ct);
                return;
            }

            var assistant = await SaveAssistantAsync(db, conversation, userId, "chat", content.ToString(), request.Model, ct);
            await WriteEventAsync(context.Response, new
            {
                type = "complete",
                message = MessageDto.From(assistant),
                conversation = Summary(conversation),
            }, ct);
        }
        catch (Exception error) when (!ct.IsCancellationRequested)
        {
            await WriteEventAsync(context.Response, new { type = "error", message = error.Message }, CancellationToken.None);
        }
    }

    private static async Task ProcessSseDataAsync(List<string> dataLines, StringBuilder content, HttpResponse response, CancellationToken ct)
    {
        var data = string.Join("\n", dataLines);
        if (string.Equals(data, "[DONE]", StringComparison.Ordinal)) return;
        try
        {
            using var document = JsonDocument.Parse(data);
            var root = document.RootElement;
            if (!root.TryGetProperty("choices", out var choices) || choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() == 0) return;
            var choice = choices[0];
            if (!choice.TryGetProperty("delta", out var delta) || delta.ValueKind != JsonValueKind.Object) return;
            if (!delta.TryGetProperty("content", out var value) || value.ValueKind != JsonValueKind.String) return;
            var token = value.GetString();
            if (string.IsNullOrEmpty(token)) return;
            content.Append(token);
            await WriteEventAsync(response, new { type = "delta", content = token }, ct);
        }
        catch (JsonException)
        {
            // Ignore malformed keep-alive data from an upstream proxy.
        }
    }

    private static async Task WriteEventAsync(HttpResponse response, object payload, CancellationToken ct)
    {
        await response.WriteAsync($"data: {JsonSerializer.Serialize(payload)}", ct);
        await response.WriteAsync("\n\n", ct);
        await response.Body.FlushAsync(ct);
    }

    private static string? TryReadErrorMessage(string text)
    {
        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "null" : text);
            var root = document.RootElement;
            if (root.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object && error.TryGetProperty("message", out var detail)) return detail.GetString();
            return root.TryGetProperty("message", out var message) ? message.GetString() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static async Task<IResult> GenerateAsync(
        Guid id,
        GenerateRequest request,
        IoTMateDbContext db,
        Sub2ApiSessionService sessions,
        Sub2ApiClient client,
        IOptions<IoTMateGenerationOptions> generationOptions,
        string userId,
        CancellationToken ct,
        PlatformContext? plan = null)
    {
        var prompt = request.Prompt?.Trim();
        if (string.IsNullOrWhiteSpace(prompt)) return Results.BadRequest(new { message = "请输入内容。" });
        if (request.Mode is not ("chat" or "image")) return Results.BadRequest(new { message = "生成模式无效。" });
        var pose = await PoseLibrary.FindAsync(request.PoseId, db, ct);
        if (!string.IsNullOrWhiteSpace(request.PoseId) && pose is null) return Results.BadRequest(new { message = "所选姿势不存在。" });
        if (request.IncludePoseReference && pose is null) return Results.BadRequest(new { message = "请先选择姿势，再启用参考图。" });
        if (pose is not null && request.Mode != "image") return Results.BadRequest(new { message = "姿势选择仅用于图片生成。" });
        if (request.Size is not (null or "1024x1024" or "1536x1024" or "1024x1536")) return Results.BadRequest(new { message = "图片尺寸无效。" });
        var options = generationOptions.Value;
        if (request.Mode == "image" && !IsImageModel(request.Model))
            return Results.BadRequest(new { message = "请选择图片模型。" });
        if (request.IncludePoseReference)
        {
            var reference = await PoseLibrary.LoadReferenceAsync(pose!, db, ct);
            if (reference is null) return Results.BadRequest(new { message = "姿势参考图暂时不可用，请稍后再试。" });
            pose = pose! with { ReferenceData = reference };
        }
        var recordedPrompt = pose is null ? prompt : $"{prompt}\n\n姿势：{pose.Title}（{(request.IncludePoseReference ? "含参考图" : "仅描述")}）\n{pose.Prompt}";
        var effectivePrompt = pose is null
            ? prompt
            : recordedPrompt + (request.IncludePoseReference ? "\n附图仅用于动作与机位；人物、服装和场景遵循用户要求，不要复制灰色人偶、关节标记或线稿材质。" : "");

        var conversation = await db.Conversations.Include(item => item.Messages)
            .SingleOrDefaultAsync(item => item.Id == id && item.UserId == userId, ct);
        if (conversation is null) return Results.NotFound();
        var shouldSummarizeTitle = conversation.Messages.Count == 0;

        var userMessage = new ConversationMessage
        {
            ConversationId = id,
            UserId = userId,
            Role = "user",
            Mode = request.Mode,
            Content = recordedPrompt,
            Model = request.Model,
        };
        conversation.Messages.Add(userMessage);
        db.ConversationMessages.Add(userMessage);
        conversation.UpdatedAt = DateTimeOffset.UtcNow;
        if (conversation.Messages.Count == 1) conversation.Title = prompt.Length > 28 ? prompt[..28] + "…" : prompt;
        await db.SaveChangesAsync(ct);

        var user = await db.Users.SingleAsync(item => item.Id == userId, ct);
        var accessToken = await sessions.GetGatewayKeyAsync(user, ct);
        if (shouldSummarizeTitle)
        {
            var titleModel = request.Mode == "image" ? options.TitleModel : request.Model;
            var titleReasoning = request.Mode == "chat" ? request.Reasoning : null;
            await TrySetTitleAsync(client, accessToken, conversation, prompt, titleModel, titleReasoning, db, ct);
        }

        if (request.Mode == "image")
        {
            try
            {
                var image = await GenerateImageAsync(client, accessToken, userId, id, effectivePrompt, request.Model, request.Size, db, options, pose, request.IncludePoseReference, ct, plan);
                return Results.Ok(new
                {
                    messages = new[] { MessageDto.From(image.Message) },
                    imageUrl = image.ImageUrl,
                    conversation = Summary(conversation),
                });
            }
            catch (Exception error) when (error is HttpRequestException or TaskCanceledException || error is Sub2ApiException remote && remote.StatusCode >= 500)
            {
                return Results.Json(new { code = "image_generation_unknown", message = "生成结果暂未确认。请先刷新会话核对图片，避免重复生成。" }, statusCode: StatusCodes.Status502BadGateway);
            }
        }

        var history = conversation.Messages.OrderBy(item => item.CreatedAt).TakeLast(12)
            .Select(item => new { role = item.Role, content = item.Content }).ToList<object>();
        if (plan != null) plan.AddTo(history);
        else history.Insert(0, new { role = "system", content = "You are IoTMate. When the user asks for an image, use the generate_image tool instead of explaining that image generation is unavailable." });

        var chatRequest = CreateChatCompletionRequest(request.Model, history, request.Reasoning, 0.7);
        chatRequest["tools"] = new[] { ImageTool };
        chatRequest["tool_choice"] = "auto";
        chatRequest["parallel_tool_calls"] = false;
        using var response = await client.SendAsync(
            "/v1/chat/completions",
            HttpMethod.Post,
            accessToken,
            JsonSerializer.SerializeToUtf8Bytes(chatRequest),
            "application/json",
            ct);
        var root = await ReadJsonOrThrow(response, ct);
        var toolCalls = ExtractToolCalls(root);
        var generatedMessages = new List<MessageDto>();
        var toolMessages = new List<object>();

        foreach (var toolCall in toolCalls.Take(3))
        {
            var function = toolCall.TryGetProperty("function", out var functionValue) ? functionValue : default;
            var name = Sub2ApiClient.OptionalString(function, "name");
            if (!string.Equals(name, "generate_image", StringComparison.Ordinal)) continue;
            var callId = Sub2ApiClient.OptionalString(toolCall, "id") ?? Guid.NewGuid().ToString("N");
            var arguments = Sub2ApiClient.OptionalString(function, "arguments") ?? "{}";
            using var argumentDocument = JsonDocument.Parse(arguments);
            var argumentRoot = argumentDocument.RootElement;
            var imagePrompt = argumentRoot.ValueKind == JsonValueKind.Object && argumentRoot.TryGetProperty("prompt", out var promptValue) && promptValue.ValueKind == JsonValueKind.String
                ? promptValue.GetString()?.Trim()
                : prompt;
            var size = argumentRoot.ValueKind == JsonValueKind.Object && argumentRoot.TryGetProperty("size", out var sizeValue) && sizeValue.ValueKind == JsonValueKind.String
                ? sizeValue.GetString()
                : "1024x1024";
            var image = await GenerateImageAsync(client, accessToken, userId, id, imagePrompt ?? prompt, request.ImageModel, size, db, options, null, false, ct);
            generatedMessages.Add(MessageDto.From(image.Message));
            toolMessages.Add(new { role = "tool", tool_call_id = callId, content = JsonSerializer.Serialize(new { status = "generated", image_url = image.ImageUrl }) });
        }

        if (generatedMessages.Count == 0)
        {
            var content = ExtractMessageContent(root) ?? "服务返回了空消息，请稍后再试。";
            var assistant = await SaveAssistantAsync(db, conversation, userId, "chat", content, request.Model, ct);
            return Results.Ok(new { messages = new[] { MessageDto.From(assistant) }, conversation = Summary(conversation) });
        }

        var followUp = new List<object>(history)
        {
            new { role = "assistant", content = ExtractMessageContent(root), tool_calls = toolCalls },
        };
        followUp.AddRange(toolMessages);
        try
        {
        var followUpRequest = CreateChatCompletionRequest(request.Model, followUp, request.Reasoning, 0.7);
        using var followUpResponse = await client.SendAsync(
            "/v1/chat/completions",
            HttpMethod.Post,
            accessToken,
            JsonSerializer.SerializeToUtf8Bytes(followUpRequest),
            "application/json",
            ct);
        var followUpRoot = await ReadJsonOrThrow(followUpResponse, ct);
        var finalContent = ExtractMessageContent(followUpRoot);
        if (!string.IsNullOrWhiteSpace(finalContent))
        {
            var assistant = await SaveAssistantAsync(db, conversation, userId, "chat", finalContent, request.Model, ct);
            generatedMessages.Add(MessageDto.From(assistant));
        }
        }
        catch (Exception error) when (error is HttpRequestException or Sub2ApiException or TaskCanceledException)
        {
            // The image is already committed. Return its receipt without repeating generation.
        }

        return Results.Ok(new
        {
            messages = generatedMessages,
            imageUrl = generatedMessages.FirstOrDefault(item => item.Mode == "image")?.ImageUrl,
            conversation = Summary(conversation),
        });
    }

    private static async Task<(ConversationMessage Message, string ImageUrl)> GenerateImageAsync(
        Sub2ApiClient client,
        string accessToken,
        string userId,
        Guid conversationId,
        string prompt,
        string? requestedModel,
        string? requestedSize,
        IoTMateDbContext db,
        IoTMateGenerationOptions options,
        PoseDefinition? pose,
        bool includePoseReference,
        CancellationToken ct,
        PlatformContext? plan = null)
    {
        var recorded = prompt;
        if (plan != null) prompt = plan.ImagePrompt(prompt);
        var requested = requestedModel?.Trim();
        var model = string.IsNullOrWhiteSpace(requested) ? options.DefaultImageModel : requested;
        if (!IsImageModel(model)) throw new Sub2ApiException(400, "请选择图片模型。", default);
        var size = requestedSize is "1536x1024" or "1024x1536" ? requestedSize : "1024x1024";
        using var response = includePoseReference && pose is not null
            ? await SendPoseEditAsync(client, accessToken, pose, model, prompt, size, ct)
            : await client.SendAsync(
                "/v1/images/generations",
                HttpMethod.Post,
                accessToken,
                JsonSerializer.SerializeToUtf8Bytes(new { model, prompt, size, n = 1, response_format = "b64_json" }),
                "application/json",
                ct);
        var root = await ReadJsonOrThrow(response, ct);
        var item = root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array && data.GetArrayLength() > 0 ? data[0] : default;
        var sourceUrl = item.ValueKind == JsonValueKind.Object && item.TryGetProperty("url", out var url) ? url.GetString() : null;
        var base64 = item.ValueKind == JsonValueKind.Object && item.TryGetProperty("b64_json", out var b64) ? b64.GetString() : null;
        var (bytes, contentType) = await LoadImageAsync(sourceUrl, base64, ct);
        if (bytes.Length > options.MaxImageBytes) throw new InvalidOperationException("图片结果过大，未保存。");
        var asset = new ImageAsset
        {
            UserId = userId,
            Prompt = recorded,
            Data = bytes,
            Size = bytes.LongLength,
            ContentType = contentType,
            Sha256 = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),
        };
        db.ImageAssets.Add(asset);
        var message = new ConversationMessage
        {
            ConversationId = conversationId,
            UserId = userId,
            Role = "assistant",
            Mode = "image",
            Content = "图片已生成。你可以继续描述细节，生成下一版。",
            Model = model,
            ImageAssetId = asset.Id,
            ImageAsset = asset,
        };
        db.ConversationMessages.Add(message);
        await db.SaveChangesAsync(ct);
        return (message, $"/api/iotmate/images/{asset.Id}");
    }

    private static bool IsImageModel(string? model)
        => model is { Length: <= 128 } && model.Trim().StartsWith("gpt-image-", StringComparison.OrdinalIgnoreCase);

    private static async Task<HttpResponseMessage> SendPoseEditAsync(
        Sub2ApiClient client,
        string accessToken,
        PoseDefinition pose,
        string model,
        string prompt,
        string size,
        CancellationToken ct)
    {
        if (pose.ReferenceData is null) throw new InvalidOperationException("姿势参考图暂时不可用。");
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(model), "model");
        form.Add(new StringContent(prompt), "prompt");
        form.Add(new StringContent(size), "size");
        form.Add(new StringContent("1"), "n");
        form.Add(new StringContent("medium"), "quality");
        form.Add(new StringContent("png"), "output_format");
        using var image = new ByteArrayContent(pose.ReferenceData);
        image.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(image, "image[]", pose.ReferenceFile);
        return await client.SendMultipartAsync("/v1/images/edits", accessToken, form, ct);
    }

    private static async Task TrySetTitleAsync(
        Sub2ApiClient client,
        string accessToken,
        Conversation conversation,
        string prompt,
        string model,
        string? reasoning,
        IoTMateDbContext db,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(model)) return;
        try
        {
            using var titleCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            titleCts.CancelAfter(TimeSpan.FromSeconds(15));
            var titleRequest = CreateChatCompletionRequest(model, new object[]
            {
                new { role = "system", content = "你是会话标题助手。根据用户的第一条提示词概括其真实意图，只输出一个简洁标题，建议 8 到 20 个汉字，不要引号、编号、解释或句号。" },
                new { role = "user", content = prompt },
            }, reasoning, 0.2);
            titleRequest["max_tokens"] = 32;
            using var response = await client.SendAsync(
                "/v1/chat/completions",
                HttpMethod.Post,
                accessToken,
                JsonSerializer.SerializeToUtf8Bytes(titleRequest),
                "application/json",
                titleCts.Token);
            var root = await ReadJsonOrThrow(response, titleCts.Token);
            var title = NormalizeTitle(ExtractMessageContent(root));
            if (string.IsNullOrWhiteSpace(title)) return;
            conversation.Title = title;
            conversation.UpdatedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(ct);
        }
        catch (Exception error) when (error is HttpRequestException or Sub2ApiException or JsonException or TaskCanceledException or InvalidOperationException)
        {
            // The prompt and fallback title are already committed. A title failure must not fail generation.
        }
    }

    private static Dictionary<string, object?> CreateChatCompletionRequest(string model, object messages, string? reasoning, double temperature)
    {
        var request = new Dictionary<string, object?>
        {
            ["model"] = model,
            ["messages"] = messages,
            ["temperature"] = temperature,
        };
        if (!string.IsNullOrWhiteSpace(reasoning)) request["reasoning_effort"] = reasoning;
        return request;
    }

    private static string? NormalizeTitle(string? content)
    {
        if (string.IsNullOrWhiteSpace(content)) return null;
        var title = content.Trim().Trim('"', '\'', ' ', '\r', '\n', '。', '.', ':', '：');
        var newline = title.IndexOfAny(['\r', '\n']);
        if (newline >= 0) title = title[..newline];
        if (title.StartsWith("标题", StringComparison.OrdinalIgnoreCase))
            title = title.TrimStart('标', '题', ':', '：', ' ');
        return title.Length > 40 ? title[..40] : title;
    }

    private static async Task<ConversationMessage> SaveAssistantAsync(IoTMateDbContext db, Conversation conversation, string userId, string mode, string content, string model, CancellationToken ct)
    {
        var assistant = new ConversationMessage { ConversationId = conversation.Id, UserId = userId, Role = "assistant", Mode = mode, Content = content, Model = model };
        db.ConversationMessages.Add(assistant);
        conversation.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        return assistant;
    }

    private static ConversationSummary Summary(Conversation conversation)
        => new(conversation.Id, conversation.Title, conversation.CreatedAt, conversation.UpdatedAt);

    private static JsonElement[] ExtractToolCalls(JsonElement root)
    {
        if (!root.TryGetProperty("choices", out var choices) || choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() == 0) return [];
        var choice = choices[0];
        if (!choice.TryGetProperty("message", out var message) || !message.TryGetProperty("tool_calls", out var calls) || calls.ValueKind != JsonValueKind.Array) return [];
        return calls.EnumerateArray().Select(item => item.Clone()).ToArray();
    }

    private static async Task<JsonElement> ReadJsonOrThrow(HttpResponseMessage response, CancellationToken ct)
    {
        var text = await response.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "null" : text);
        var root = doc.RootElement.Clone();
        if (!response.IsSuccessStatusCode)
        {
            var message = root.TryGetProperty("error", out var detail) && detail.ValueKind == JsonValueKind.Object
                ? Sub2ApiClient.OptionalString(detail, "message")
                : null;
            throw new Sub2ApiException((int)response.StatusCode, message ?? Sub2ApiClient.OptionalString(root, "message") ?? "所选模型未能完成请求，请检查模型可用性。", root);
        }
        return Sub2ApiClient.UnwrapData(root);
    }

    private static string? ExtractMessageContent(JsonElement root)
    {
        if (!root.TryGetProperty("choices", out var choices) || choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() == 0) return null;
        var choice = choices[0];
        if (!choice.TryGetProperty("message", out var message) || !message.TryGetProperty("content", out var content)) return null;
        if (content.ValueKind == JsonValueKind.String) return content.GetString();
        if (content.ValueKind == JsonValueKind.Array) return string.Join("\n", content.EnumerateArray().Select(item => item.TryGetProperty("text", out var text) ? text.GetString() : item.GetString()));
        return null;
    }

    private static async Task<(byte[] Bytes, string ContentType)> LoadImageAsync(string? url, string? base64, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(base64)) return (Convert.FromBase64String(base64), "image/png");
        if (string.IsNullOrWhiteSpace(url)) throw new InvalidOperationException("图片服务没有返回可保存的结果。");
        if (url.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase))
        {
            var comma = url.IndexOf(',');
            if (comma < 0 || !url[..comma].EndsWith(";base64", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("图片服务返回了无效的图片数据。");
            var type = url[5..comma].Split(';')[0];
            return (Convert.FromBase64String(url[(comma + 1)..]), type);
        }
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) throw new InvalidOperationException("图片服务返回了无效地址。");
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        var contentType = response.Content.Headers.ContentType?.MediaType ?? "image/png";
        return (await response.Content.ReadAsByteArrayAsync(ct), contentType);
    }
}

public sealed record MessageDto(Guid Id, string Role, string Mode, string Content, string? Model, DateTimeOffset CreatedAt, string? ImageUrl)
{
    public static MessageDto From(ConversationMessage message) => new(message.Id, message.Role, message.Mode, message.Content, message.Model, message.CreatedAt, message.ImageAssetId is Guid id ? $"/api/iotmate/images/{id}" : null);
}

public sealed record ConversationDto(Guid Id, string Title, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, IReadOnlyList<MessageDto> Messages)
{
    public static ConversationDto From(Conversation conversation) => new(conversation.Id, conversation.Title, conversation.CreatedAt, conversation.UpdatedAt, conversation.Messages.OrderBy(item => item.CreatedAt).Select(MessageDto.From).ToArray());
}
