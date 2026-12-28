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

internal sealed class PlanningClient(HttpClient http)
{
    internal static readonly PlanningClient Shared = new(new HttpClient(
        new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    {
        Timeout = TimeSpan.FromSeconds(75),
        MaxResponseContentBufferSize = 512 * 1024
    });

    private static void Authorize(HttpRequestMessage request, Service service, string key)
    {
        if (key.Length == 0) return;
        if (service.Format == ApiFormat.Azure) request.Headers.Add("api-key", key);
        else request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
    }

    // Only the explicit local model picker uses this route. No plan is included.
    internal async Task<string[]> LocalModelsAsync(Service service, string key, CancellationToken token)
    {
        if (service.Group != ServiceGroup.Local) throw new InvalidOperationException();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri(service.Endpoint), "/v1/models"));
        Authorize(request, service, key);
        using var response = await http.SendAsync(request, token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false));
        return json.RootElement.GetProperty("data").EnumerateArray()
            .Select(item => item.GetProperty("id").GetString())
            .OfType<string>()
            .Where(id => id.Length is > 0 and <= 160 && id.All(c => c is >= '!' and <= '~'))
            .Distinct().Order().Take(250).ToArray();
    }

    internal async Task<IReadOnlyList<FocusTask>> GenerateAsync(Service service, string model,
        string key, PlanningInput input, CancellationToken token)
    {
        service.Validate(model, key);
        string system = input.Prompt();
        using var request = new HttpRequestMessage(HttpMethod.Post, service.Endpoint);
        var user = new { role = "user", content = input.Text };
        const int limit = 3072;
        if (service.Format == ApiFormat.Messages)
        {
            if (key.Length > 0) request.Headers.Add("x-api-key", key);
            request.Headers.Add("anthropic-version", "2023-06-01");
            request.Content = JsonContent.Create(new { model, system, messages = new[] { user }, max_tokens = limit });
        }
        else
        {
            Authorize(request, service, key);
            request.Content = service.Format == ApiFormat.Responses
                ? JsonContent.Create(new { model, instructions = system, input = input.Text, max_output_tokens = limit, store = false })
                : JsonContent.Create(new Dictionary<string, object>
                {
                    ["model"] = model,
                    ["messages"] = new[] { new { role = "system", content = system }, user },
                    [service.Format == ApiFormat.ModernChat ? "max_completion_tokens" : "max_tokens"] = limit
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
            if (service.Format == ApiFormat.Messages)
            {
                if (root.GetProperty("stop_reason").GetString() != "end_turn") throw PlanProposal.Invalid();
                text = string.Concat(root.GetProperty("content").EnumerateArray()
                    .Where(b => b.GetProperty("type").GetString() == "text")
                    .Select(b => b.GetProperty("text").GetString()));
            }
            else if (service.Format == ApiFormat.Responses)
            {
                if (root.GetProperty("status").GetString() != "completed") throw PlanProposal.Invalid();
                text = string.Concat(root.GetProperty("output").EnumerateArray()
                    .Where(item => item.GetProperty("type").GetString() == "message")
                    .SelectMany(item => item.GetProperty("content").EnumerateArray())
                    .Where(part => part.GetProperty("type").GetString() == "output_text")
                    .Select(part => part.GetProperty("text").GetString()));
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
