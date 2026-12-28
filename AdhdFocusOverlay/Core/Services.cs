using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace AdhdFocusOverlay;

internal enum ServiceGroup { Cloud, Local, Custom }
internal enum ApiFormat { Chat, ModernChat, Responses, Messages, Azure }

internal sealed record Service(string Id, string Name, string DefaultModel, string Endpoint,
    ApiFormat Format = ApiFormat.Chat, ServiceGroup Group = ServiceGroup.Cloud)
{
    internal static readonly Service Claude = new("Claude", "Claude", "claude-sonnet-4-6",
        "https://api.anthropic.com/v1/messages", ApiFormat.Messages);
    internal static readonly Service OpenAI = new("OpenAI", "OpenAI", "gpt-4.1-mini",
        "https://api.openai.com/v1/chat/completions", ApiFormat.ModernChat);

    // IDs are the credential names and settings keys. Keep the 1.3 IDs stable.
    internal static IReadOnlyList<Service> Presets { get; } =
    [
        Claude, OpenAI,
        new("OpenRouter", "OpenRouter", "openai/gpt-4.1-mini", "https://openrouter.ai/api/v1/chat/completions"),
        new("Nvidia", "NVIDIA NIM", "meta/llama-3.3-70b-instruct", "https://integrate.api.nvidia.com/v1/chat/completions"),
        new("Gemini", "Google Gemini", "gemini-3.5-flash", "https://generativelanguage.googleapis.com/v1beta/openai/chat/completions"),
        new("DeepSeek", "DeepSeek", "deepseek-flash", "https://api.deepseek.com/chat/completions"),
        new("Grok", "Grok (xAI)", "grok-4.7", "https://api.grok.com/v1/responses", ApiFormat.Responses),
        new("Mistral", "Mistral AI", "mistral-small-latest", "https://api.mistral.ai/v1/chat/completions"),
        new("Groq", "Groq", "llama-3.3-70b-versatile", "https://api.groq.com/openai/v1/chat/completions"),
        new("Cerebras", "Cerebras", "qwen-3.8-27b", "https://api.cerebras.ai/v1/chat/completions"),
        new("Cohere", "Cohere", "command-a-plus-05-2026", "https://api.cohere.ai/compatibility/v1/chat/completions"),
        new("Fireworks", "Fireworks AI", "accounts/fireworks/models/llama-v3p1-8b-instruct", "https://api.fireworks.ai/inference/v1/chat/completions"),
        new("HuggingFace", "Hugging Face", "Qwen/Qwen3-32B", "https://router.huggingface.co/v1/chat/completions"),
        new("Moonshot", "Kimi (Moonshot)", "kimi-k2.5", "https://api.moonshot.ai/v1/chat/completions"),
        new("Together", "Together AI", "MiniMaxAI/MiniMax-M3.1-Flash", "https://api.together.ai/v1/chat/completions"),
        new("Zai", "Z.ai", "glm-5.4", "https://api.z.ai/api/paas/v4/chat/completions"),
        Local("Ollama", "Ollama", 11434),
        Local("LMStudio", "LM Studio", 1234),
        Local("LlamaCpp", "llama.cpp", 8080),
        Local("Vllm", "vLLM", 8000)
    ];

    private static Service Local(string id, string name, int port) =>
        new(id, name, "", $"http://127.0.0.1:{port}/v1/chat/completions", Group: ServiceGroup.Local);

    internal static Service Custom(string name, string address, ApiFormat format)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 36 || name.Any(char.IsControl) || LooksLikeKey(name))
            throw new PlanningException("Bitte einen kurzen Profilnamen wählen.");
        if (!Enum.IsDefined(format) || string.IsNullOrWhiteSpace(address) || address.Length > 512
            || address.Any(c => c <= ' ' || c > '~') || address.IndexOfAny(['?', '#', '\\', '@']) >= 0
            || !Uri.TryCreate(address, UriKind.Absolute, out var uri)
            || uri.Scheme != "https" && !(uri.Scheme == "http" && IsLocal(uri))
            || uri.HostNameType is not (UriHostNameType.Dns or UriHostNameType.IPv4 or UriHostNameType.IPv6)
            || uri.Segments.Any(s => LooksLikeKey(Uri.UnescapeDataString(s))))
            throw new PlanningException("HTTPS-URL ohne Zugangsdaten, Parameter oder Fragment angeben. HTTP ist nur lokal möglich.");

        string endpoint = uri.AbsoluteUri.TrimEnd('/');
        if (uri.AbsolutePath == "/") endpoint += "/v1";
        if (endpoint.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
            endpoint += format switch
            {
                ApiFormat.Messages => "/messages",
                ApiFormat.Responses => "/responses",
                _ => "/chat/completions"
            };

        // Windows credential identifiers are case insensitive, URL paths are not.
        // Derive the target from the exact destination, never trust an ID from settings.
        var identity = Encoding.UTF8.GetBytes($"{format}\n{endpoint}\n{name}");
        var id = "Custom-" + Convert.ToHexString(SHA256.HashData(identity));
        return new(id, name, "", endpoint, format, ServiceGroup.Custom);
    }

    private static bool IsLocal(Uri uri) => uri.Host == "localhost" ||
        IPAddress.TryParse(uri.IdnHost, out var address) && IPAddress.IsLoopback(address);

    private static bool LooksLikeKey(string value) =>
        value.StartsWith("sk-", StringComparison.OrdinalIgnoreCase) || value.StartsWith("nvapi-", StringComparison.OrdinalIgnoreCase)
        || value.StartsWith("AIza", StringComparison.Ordinal) || value.StartsWith("gsk_", StringComparison.Ordinal);

    internal void Validate(string model, string key)
    {
        if (string.IsNullOrWhiteSpace(model) || model.Length > 160 || model.Any(c => c is < '!' or > '~')
            || model == key || LooksLikeKey(model))
            throw new PlanningException("Bitte eine gültige Modell-ID eintragen.");
        if (key.Length == 0 && Group != ServiceGroup.Cloud) return;
        if (string.IsNullOrWhiteSpace(key) || key.Length > 1024 || key.Any(c => c is < '!' or > '~')
            || Group == ServiceGroup.Custom && (Name.Contains(key) || Endpoint.Contains(key)))
            throw new PlanningException("Bitte den API-Key nur im Key-Feld und ohne Leerzeichen eingeben.");
    }
}
