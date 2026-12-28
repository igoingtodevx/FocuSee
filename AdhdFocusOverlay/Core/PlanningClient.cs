using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace AdhdFocusOverlay;

internal enum Provider { Claude, OpenAI, OpenRouter, Nvidia }

internal sealed record Service(string Name, string DefaultModel, string Endpoint)
{
    internal static Service For(Provider provider) => provider switch
    {
        Provider.Claude => new("Claude", "claude-sonnet-4-6", "https://api.anthropic.com/v1/messages"),
        Provider.OpenAI => new("OpenAI", "gpt-4.1-mini", "https://api.openai.com/v1/chat/completions"),
        Provider.OpenRouter => new("OpenRouter", "openai/gpt-4.1-mini", "https://openrouter.ai/api/v1/chat/completions"),
        Provider.Nvidia => new("NVIDIA NIM", "meta/llama-3.3-70b-instruct", "https://integrate.api.nvidia.com/v1/chat/completions"),
        _ => throw new ArgumentOutOfRangeException(nameof(provider))
    };

    internal static void Validate(string model, string key)
    {
        if (string.IsNullOrEmpty(model) || model.Length > 160 || model.Any(c => c is < '!' or > '~')
            || model == key || model.StartsWith("sk-") || model.StartsWith("nvapi-"))
            throw new PlanningException("Bitte eine gültige Modell-ID eintragen.");
        if (string.IsNullOrEmpty(key) || key.Length > 1024 || key.Any(c => c is < '!' or > '~'))
            throw new PlanningException("Bitte einen gültigen API-Key ohne Leerzeichen hinterlegen.");
    }
}

internal sealed class PlanningClient(HttpClient http)
{
    internal static readonly PlanningClient Shared = new(new HttpClient(
        new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    {
        Timeout = TimeSpan.FromSeconds(75),
        MaxResponseContentBufferSize = 512 * 1024
    });

    internal async Task<IReadOnlyList<FocusTask>> GenerateAsync(Provider provider, string model,
        string key, PlanningInput input, CancellationToken token)
    {
        Service.Validate(model, key);
        var service = Service.For(provider);
        string system = input.Prompt();
        using var request = new HttpRequestMessage(HttpMethod.Post, service.Endpoint);
        var user = new { role = "user", content = input.Text };
        const int limit = 3072;
        if (provider == Provider.Claude)
        {
            request.Headers.Add("x-api-key", key);
            request.Headers.Add("anthropic-version", "2023-06-01");
            request.Content = JsonContent.Create(new { model, system, messages = new[] { user }, max_tokens = limit });
        }
        else
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
            request.Content = JsonContent.Create(new Dictionary<string, object>
            {
                ["model"] = model,
                ["messages"] = new[] { new { role = "system", content = system }, user },
                [provider == Provider.OpenAI ? "max_completion_tokens" : "max_tokens"] = limit
            });
        }

        try
        {
            using var response = await http.SendAsync(request, token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                var hint = (int)response.StatusCode switch
                {
                    401 or 403 => "Zugriff verweigert. Key und Modellzugriff prüfen.",
                    402 => "Bitte das API-Guthaben prüfen.",
                    429 => "Limit erreicht. Kontingent prüfen oder später versuchen.",
                    400 or 404 or 422 => "Modell-ID, Eingabelänge und API-Kompatibilität prüfen.",
                    _ => "Anfrage fehlgeschlagen. Bitte später versuchen."
                };
                throw new PlanningException($"{service.Name} · HTTP {(int)response.StatusCode} · {hint}");
            }
            var bytes = await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
            using var json = JsonDocument.Parse(bytes);
            var root = json.RootElement;
            string? text;
            if (provider == Provider.Claude)
            {
                if (root.GetProperty("stop_reason").GetString() != "end_turn") throw PlanProposal.Invalid();
                text = string.Concat(root.GetProperty("content").EnumerateArray()
                    .Where(b => b.GetProperty("type").GetString() == "text")
                    .Select(b => b.GetProperty("text").GetString()));
            }
            else
            {
                var choice = root.GetProperty("choices")[0];
                if (choice.GetProperty("finish_reason").GetString() != "stop") throw PlanProposal.Invalid();
                text = choice.GetProperty("message").GetProperty("content").GetString();
            }
            token.ThrowIfCancellationRequested();
            return PlanProposal.Parse(text ?? "", input);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new PlanningException("Zeitlimit erreicht. Bitte erneut versuchen.");
        }
        catch (HttpRequestException)
        {
            throw new PlanningException("Keine Verbindung zum Anbieter. Bitte später erneut versuchen.");
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException or IndexOutOfRangeException)
        {
            throw PlanProposal.Invalid();
        }
    }
}
