using AdhdFocusOverlay;
using System.Net;
using System.Text.Json;

internal static class PlanningTests
{
    internal static async Task Run(Action<bool, string> check)
    {
        const string output = """{"tasks":[{"title":"Quellen sichten","minutes":10},{"title":"Gliederung schreiben","minutes":20}]}""";
        var input = new PlanningInput("Mein Entwurf", PlanningMode.Structure, Energy.Low, 65, 5);
        var steps = PlanProposal.Parse(output, input);
        check(steps.SequenceEqual(new FocusTask[] { new("Quellen sichten", 20, 5), new("Gliederung schreiben", 40) }), "Budget inklusive Pause");
        check(PlanProposal.Parse(output, input with { Budget = null }).SequenceEqual(
            new FocusTask[] { new("Quellen sichten", 10, 5), new("Gliederung schreiben", 20) }), "Schätzung");
        check(input.Prompt().Contains("Wenig Energie") && input.Prompt().Contains("65 Minuten"), "Energie und Budget");
        foreach (var total in new[] { 7, 8, 24, 35, 40, 100, 1440 })
        {
            var tasks = PlanProposal.Parse(output, input with { Budget = total });
            check(tasks.All(t => t.Minutes is >= 1 and <= 720) && tasks.Sum(t => t.Minutes + t.BreakAfter) == total, $"Budget {total}");
        }
        foreach (var bad in new[] { "", "[]", "null", "{}", "Unexpected text", output.Replace(":10", ":0"),
            output.Replace(":10", ":1.5"), output.Replace(":20", ":721"), output.Replace("Quellen sichten", "Pause"),
            output.Replace("Quellen sichten", "X\\nPause → 5 min"), output.Replace("Quellen sichten", "1. Neu"),
            output.Replace("Quellen sichten", new string('a', 121)), output.Replace("tasks", "missing") })
        {
            ExpectFailure(() => PlanProposal.Parse(bad, input), check);
        }
        ExpectFailure(() => PlanProposal.Parse(output, input with { Budget = 6 }), check);
        ExpectFailure(() => (input with { Text = new string('a', 12001) }).Validate(), check);
        ExpectFailure(() => (input with { Budget = 0 }).Validate(), check);
        ExpectFailure(() => Service.Claude.Validate("bad model", "dummy"), check);
        ExpectFailure(() => Service.Claude.Validate("model", "bad\r\nvalue"), check);
        var clock = new FakeClock();
        var run = new FocusSession(steps, clock);
        run.Start();
        clock.Pass(62);
        run.Pause();
        check(PlanProposal.Remaining(run)[0].Minutes == 19, "Aufrunden auf verbleibende Minuten");
        run.Skip();
        check(PlanProposal.Remaining(run).Single() == steps[1], "Während einer Pause nur die nächste Aufgabe");
        run.Skip();
        check(PlanProposal.Remaining(run).Single() == steps[1], "Erledigte Aufgaben auslassen");
        run.Skip();
        check(PlanProposal.Remaining(run).Count == 0, "Fertig");
        var split = new FocusTask[] { new("Einstieg", 3), new("Weiter", 7, 2), new("Ende", 4) };
        check(PlanParser.Parse(PlanProposal.Format(split, 5), 5).Tasks.SequenceEqual(split), "Eigene Pausen beibehalten");

        check(Service.Presets.Count == Service.Presets.Select(x => x.Id).Distinct().Count(), "Eindeutige Voreinstellungen");
        check(Service.Presets.Take(4).Select(x => x.Id).SequenceEqual(["Claude", "OpenAI", "OpenRouter", "Nvidia"]), "Bestehende Keys");
        var custom = Enum.GetValues<ApiFormat>().Select(f => Service.Custom("Test", "https://example.org/v1/", f)).ToArray();
        check(custom.Select(s => s.Id).Distinct().Count() == custom.Length, "Key pro Format");
        var example = Service.Custom("Test", "https://example.org", ApiFormat.Chat);
        check(example == custom[0] && example.Endpoint == "https://example.org/v1/chat/completions", "Basis-URL");
        check(Service.Custom("Test", "https://example.org/v1/messages", ApiFormat.Messages).Endpoint == "https://example.org/v1/messages", "Vollständige URL");
        check(Service.Custom("Test", "https://example.org/openai/v1", ApiFormat.Azure).Endpoint.EndsWith("/openai/v1/chat/completions"), "Azure v1");
        foreach (var address in new[] { "https://other.example.org", "https://example.org:8443", "https://example.org/v1/Chat/completions" })
            check(Service.Custom("Test", address, ApiFormat.Chat).Id != example.Id, "An Ziel gebundene Keys");
        foreach (var url in new[] { "http://example.org", "http://localhost.example.org", "http://127.0.0.1.example.org",
            "http://192.168.1.1", "https://user:pw@example.org", "https://example.org/v1?key=x",
            "https://example.org/#abc", "file:///test", "https://example.org/sk-secret", "https://a.org/\n", "bad" })
            ExpectFailure(() => Service.Custom("Test", url, ApiFormat.Chat), check);
        foreach (var url in new[] { "http://127.0.0.1:8000", "http://localhost:9000/v1", "http://[::1]:8080/v1" })
            check(Service.Custom("Test", url, ApiFormat.Chat).Endpoint.EndsWith("/v1/chat/completions"), "Lokaler Server");
        foreach (var spec in Service.Presets.Concat(custom))
        {
            bool claude = spec.Format == ApiFormat.Messages;
            bool responses = spec.Format == ApiFormat.Responses;
            bool local = spec.Group == ServiceGroup.Local;
            string secret = local ? "" : Guid.NewGuid().ToString();
            string model = spec.DefaultModel.Length == 0 ? "local/model:q4" : spec.DefaultModel;
            int calls = 0;
            using var http = new HttpClient(new Stub(async (request, token) =>
            {
                calls++;
                check(request.Method == HttpMethod.Post && request.RequestUri?.AbsoluteUri == spec.Endpoint
                    && (local ? request.RequestUri.IsLoopback : request.RequestUri.Scheme == "https"), spec.Name + " Ziel");
                var body = await request.Content!.ReadAsStringAsync(token);
                check((local || !body.Contains(secret)) && body.Contains("Mein Entwurf"), spec.Name + " Nutzdaten");
                var json = JsonDocument.Parse(body).RootElement;
                check(json.GetProperty("model").GetString() == model, spec.Name + " Modell");
                check(responses ? json.GetProperty("instructions").GetString() == input.Prompt() && !json.GetProperty("store").GetBoolean()
                    : json.GetProperty("messages").GetArrayLength() == (claude ? 1 : 2), "Nachrichten");
                var limit = responses ? "max_output_tokens" : spec.Format == ApiFormat.ModernChat ? "max_completion_tokens" : "max_tokens";
                check(json.GetProperty(limit).GetInt32() > 0, "Ausgabelimit");
                check(local ? !request.Headers.Any() : spec.Format switch
                {
                    ApiFormat.Messages => request.Headers.GetValues("x-api-key").Single() == secret && request.Headers.Authorization == null
                        && request.Headers.Contains("anthropic-version") && json.TryGetProperty("system", out _),
                    ApiFormat.Azure => request.Headers.GetValues("api-key").Single() == secret && request.Headers.Authorization == null,
                    _ => request.Headers.Authorization?.ToString() == "Bearer " + secret && !request.Headers.Contains("x-api-key")
                }, spec.Name + " Authentifizierung");
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(claude
                    ? JsonSerializer.Serialize(new { stop_reason = "end_turn", content = new[] { new { type = "text", text = output } } })
                    : responses ? JsonSerializer.Serialize(new { status = "completed", output = new[] {
                        new { type = "message", content = new[] { new { type = "output_text", text = output } } } } })
                    : JsonSerializer.Serialize(new { choices = new[] { new { finish_reason = "stop", message = new { content = output } } } })) };
            }));
            var result = await new PlanningClient(http).GenerateAsync(spec, model, secret, input, default);
            check(result.SequenceEqual(steps) && calls == 1, spec.Name + " ein Aufruf");
            if (spec.Group == ServiceGroup.Cloud) ExpectFailure(() => spec.Validate(model, ""), check);
        }

        foreach (var local in Service.Presets.Where(p => p.Group == ServiceGroup.Local))
        {
            using var http = new HttpClient(new Stub((request, _) =>
            {
                check(request.Method == HttpMethod.Get && request.RequestUri!.IsLoopback
                    && request.RequestUri.AbsolutePath == "/v1/models" && request.Content == null, "Lokale Modellliste ohne Plan");
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"data":[{"id":"test"},{"id":"test"},{"id":"bad id"}]}""")
                });
            }));
            var models = await new PlanningClient(http).LocalModelsAsync(local, "", default);
            check(models.SequenceEqual(["test"]), "Modellliste bereinigt");
        }
        foreach (var status in new[] { 200, 307, 400, 401, 402, 403, 404, 429, 500 })
        {
            int calls = 0;
            using var http = new HttpClient(new Stub((_, _) =>
            {
                calls++;
                return Task.FromResult(new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent("private Daten") });
            }));
            try
            {
                await new PlanningClient(http).GenerateAsync(Service.Claude, "model", "test", input, default);
                throw new Exception("Unerwarteter Erfolg");
            }
            catch (PlanningException ex) { check(!ex.Message.Contains("private Daten") && calls == 1, $"Fehler {status}"); }
        }
        using var cts = new CancellationTokenSource();
        using var pending = new HttpClient(new Stub(async (_, token) =>
        {
            cts.Cancel();
            await Task.Delay(TimeSpan.FromSeconds(1), token);
            return new HttpResponseMessage();
        }));
        try
        {
            await new PlanningClient(pending).GenerateAsync(Service.OpenAI, "model", "test", input, cts.Token);
            throw new Exception("Abbruch ignoriert");
        }
        catch (OperationCanceledException) { check(cts.IsCancellationRequested, "Abbruch"); }
    }

    private static void ExpectFailure(Action action, Action<bool, string> check)
    {
        try { action(); throw new Exception("Ungültige Eingabe akzeptiert"); }
        catch (PlanningException) { check(true, "Ungültige Eingabe abgewiesen"); }
    }

    private sealed class Stub(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) => send(request, token);
    }
}
