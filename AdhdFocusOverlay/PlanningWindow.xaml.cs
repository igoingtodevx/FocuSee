using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace AdhdFocusOverlay;

internal sealed record PlanningContext(PlanningMode Mode, string Text, int? Minutes, int Pause,
    IReadOnlyList<FocusTask> Remaining, bool ReplacesPlan);

public partial class PlanningWindow : Window
{
    private enum Stage { Setup, Request, Review }
    private readonly AppSettings _settings;
    private readonly PlanningContext? _context;
    private readonly PlanningClient _client;
    private Stage _stage;
    private Energy _energy;
    private CancellationTokenSource? _pending;
    internal string? AcceptedText { get; private set; }

    internal PlanningWindow(AppSettings settings, PlanningContext? context, PlanningClient? client = null)
    {
        InitializeComponent();
        _settings = settings;
        _settings.Models ??= new();
        _context = context;
        _client = client ?? PlanningClient.Shared;
        MaxHeight = SystemParameters.WorkArea.Height - 16;
        Width = Math.Min(Width, SystemParameters.WorkArea.Width - 16);
        if (context != null)
        {
            SourceText.Text = context.Text;
            Budget.Text = context.Minutes is > 0 and <= PlanningInput.MaxBudget ? context.Minutes.ToString() : "";
            InputLabel.Text = context.Mode switch
            {
                PlanningMode.Replan => "Offene Aufgaben · aktueller Timer auf volle Minuten aufgerundet",
                PlanningMode.Simplify => "Nur diese Aufgabe wird übermittelt",
                _ => "Ziel oder Aufgaben"
            };
            BudgetNote.Text = (RequestBreak == 0 ? "Ohne Pausen." : $"Inklusive {RequestBreak} min Pause je Übergang.")
                + " Zeitbudget leer lassen für eine Schätzung.";
            ChooseEnergy(Energy.Normal);
        }
        LoadProviders();
        ShowStage(context == null || !_canRequest ? Stage.Setup : Stage.Request);
    }

    private int RequestBreak => _context?.Mode == PlanningMode.Simplify ? 0 : _context?.Pause ?? 0;

    private void ChooseEnergy(Energy value)
    {
        _energy = value;
        Segments(Levels, new[] { Energy.Low, Energy.Normal, Energy.High }, value,
            e => e switch { Energy.Low => "Niedrig", Energy.High => "Hoch", _ => "Normal" }, ChooseEnergy);
    }

    private void Segments<T>(Panel host, T[] values, T current, Func<T, string> label, Action<T> select) where T : Enum
    {
        host.Children.Clear();
        foreach (var value in values)
        {
            bool selected = current.Equals(value);
            var button = new Button
            {
                Content = label(value), Height = 32, Margin = new Thickness(0, 0, 4, 0), Padding = new Thickness(2),
                Background = new SolidColorBrush(selected ? Color.FromRgb(37, 76, 73) : Color.FromRgb(37, 48, 60)),
                Foreground = selected ? (Brush)FindResource("Mint") : Brushes.WhiteSmoke
            };
            button.Click += (_, _) => select(value);
            host.Children.Add(button);
        }
    }

    private void ShowStage(Stage stage)
    {
        _stage = stage;
        var name = Active.Name;
        Setup.Visibility = stage == Stage.Setup ? Visibility.Visible : Visibility.Collapsed;
        Request.Visibility = ServiceButton.Visibility = stage == Stage.Request ? Visibility.Visible : Visibility.Collapsed;
        Review.Visibility = stage == Stage.Review ? Visibility.Visible : Visibility.Collapsed;
        ServiceButton.Content = (name.Length > 16 ? name[..14] + "…" : name) + "  ···";
        Next.IsEnabled = true;
        Back.Content = stage == Stage.Review ? "Zurück" : "Abbrechen";
        if (stage != Stage.Setup) Feedback.Text = "";
        switch (stage)
        {
            case Stage.Setup:
                TitleText.Text = "Anbieter einrichten";
                Next.Content = _context == null ? "Speichern" : "Speichern und weiter";
                break;
            case Stage.Request:
                TitleText.Text = _context!.Mode switch
                {
                    PlanningMode.Replan => "Rest neu planen",
                    PlanningMode.Simplify => "Aufgabe aufteilen",
                    _ => "Plan strukturieren"
                };
                Disclosure.Text = $"{name} · {StoredModel}\nText, Zeitvorgaben und Energie gehen an {new Uri(Active.Endpoint).Authority}.";
                if (Active.Group != ServiceGroup.Local) Disclosure.Text += " API-Kosten sind möglich.";
                Next.Content = "Vorschlag erstellen";
                SourceText.Focus();
                break;
            case Stage.Review:
                TitleText.Text = "Vorschlag prüfen";
                Next.Content = "In Plan übernehmen";
                ApplyNote.Text = _context!.ReplacesPlan
                    ? "Übernehmen ersetzt den bisherigen Plan durch einen Entwurf. Der erste Timer wartet auf deinen Start."
                    : "Nach dem Übernehmen entscheidest du, wann der Plan startet.";
                UpdatePreview();
                break;
        }
    }

    private async Task GenerateAsync()
    {
        int? budget = null;
        if (!string.IsNullOrWhiteSpace(Budget.Text))
            budget = int.TryParse(Budget.Text, out int minutes) ? minutes : -1;
        var input = new PlanningInput(SourceText.Text.Trim(), _context!.Mode, _energy, budget, RequestBreak);
        input.Validate();
        var key = CredentialStore.Read(Active.Id) ?? "";
        using var cancel = new CancellationTokenSource();
        _pending = cancel;
        Next.IsEnabled = Request.IsEnabled = ServiceButton.IsEnabled = false;
        Feedback.Text = "Vorschlag wird erstellt …";
        try
        {
            var steps = await _client.GenerateAsync(Active, StoredModel, key, input, cancel.Token);
            cancel.Token.ThrowIfCancellationRequested();
            var proposal = steps.ToList();
            // The rest of the queue stays local when splitting a single task.
            if (input.Mode == PlanningMode.Simplify && _context.Remaining.Count > 1)
            {
                proposal[^1] = proposal[^1] with { BreakAfter = _context.Remaining[0].BreakAfter };
                proposal.AddRange(_context.Remaining.Skip(1));
            }
            Preview.Text = PlanProposal.Format(proposal, _context.Pause);
            ShowStage(Stage.Review);
        }
        finally
        {
            _pending = null;
            Request.IsEnabled = ServiceButton.IsEnabled = true;
            if (_stage == Stage.Request) Next.IsEnabled = true;
        }
    }

    private void PreviewChanged(object sender, TextChangedEventArgs e)
    {
        if (_stage == Stage.Review) UpdatePreview();
    }

    private void UpdatePreview()
    {
        var plan = Preview.Text.Length <= PlanParser.MaxLength ? PlanParser.Parse(Preview.Text, _context!.Pause) : null;
        Next.IsEnabled = plan?.CanStart == true;
        Total.Text = plan == null ? "" : $"{plan.Tasks.Count} {(plan.Tasks.Count == 1 ? "Schritt" : "Schritte")}  ·  {plan.TotalMinutes} min insgesamt";
        Feedback.Text = Next.IsEnabled ? "" : plan?.Notes.FirstOrDefault() ?? "Bitte den Vorschlag prüfen und ggf. kürzen.";
    }

    private async void Next_Click(object sender, RoutedEventArgs e)
    {
        if (_pending != null) return;
        try
        {
            if (_stage == Stage.Setup) SaveProvider();
            else if (_stage == Stage.Request) await GenerateAsync();
            else if (Next.IsEnabled)
            {
                AcceptedText = Preview.Text;
                DialogResult = true;
            }
        }
        catch (PlanningException ex) { Feedback.Text = ex.Message; }
        catch (OperationCanceledException) { Feedback.Text = "Anfrage abgebrochen."; }
        catch (Exception) { Feedback.Text = "Vorgang fehlgeschlagen. Bitte die Einstellungen prüfen."; }
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        SelectProvider(Active);
        ShowStage(Stage.Setup);
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        if (_pending != null) _pending.Cancel();
        else if (_stage == Stage.Review) ShowStage(Stage.Request);
        else Close();
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { e.Handled = true; Close(); }
    }

    private void HeaderDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed) DragMove();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
    private void OnClosedWindow(object? sender, EventArgs e)
    {
        _pending?.Cancel();
        Secret.Clear();
    }
}
