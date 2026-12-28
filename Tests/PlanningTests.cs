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
        ExpectFailure(() => Service.Validate("bad model", "dummy"), check);
        ExpectFailure(() => Service.Validate("model", "bad\r\nvalue"), check);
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

        foreach (var provider in Enum.GetValues<Provider>())
        {
            var spec = Service.For(provider);
            bool claude = provider == Provider.Claude;
            string secret = Guid.NewGuid().ToString();
            int calls = 0;
            using var http = new HttpClient(new Stub(async (request, token) =>
            {
                calls++;
                check(request.Method == HttpMethod.Post && request.RequestUri?.AbsoluteUri == spec.Endpoint
                    && request.RequestUri.Scheme == "https", spec.Name + " Ziel");
                var body = await request.Content!.ReadAsStringAsync(token);
                check(!body.Contains(secret) && body.Contains("Mein Entwurf"), spec.Name + " Nutzdaten");
                var json = JsonDocument.Parse(body).RootElement;
                check(json.GetProperty("model").GetString() == spec.DefaultModel, spec.Name + " Modell");
                check(json.GetProperty("messages").GetArrayLength() == (claude ? 1 : 2), "Nachrichten");
                check(json.GetProperty(provider == Provider.OpenAI ? "max_completion_tokens" : "max_tokens").GetInt32() > 0, "Ausgabelimit");
                check(claude
                    ? request.Headers.GetValues("x-api-key").Single() == secret && request.Headers.Authorization == null
                        && request.Headers.Contains("anthropic-version") && json.TryGetProperty("system", out _)
                    : request.Headers.Authorization?.ToString() == "Bearer " + secret && !request.Headers.Contains("x-api-key"), spec.Name + " Authentifizierung");
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(claude
                    ? JsonSerializer.Serialize(new { stop_reason = "end_turn", content = new[] { new { type = "text", text = output } } })
                    : JsonSerializer.Serialize(new { choices = new[] { new { finish_reason = "stop", message = new { content = output } } } })) };
            }));
            var result = await new PlanningClient(http).GenerateAsync(provider, spec.DefaultModel, secret, input, default);
            check(result.SequenceEqual(steps) && calls == 1, spec.Name + " ein Aufruf");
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
                await new PlanningClient(http).GenerateAsync(Provider.Claude, "model", "test", input, default);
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
            await new PlanningClient(pending).GenerateAsync(Provider.OpenAI, "model", "test", input, cts.Token);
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
