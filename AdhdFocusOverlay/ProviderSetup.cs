using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AdhdFocusOverlay;

public partial class PlanningWindow
{
    private readonly List<Service> _profiles = new();
    private Service? _selected;
    private ApiFormat _format;
    private bool _canRequest;
    private Service Active => _selected ?? throw new PlanningException("Bitte zuerst ein Profil einrichten.");
    private string StoredModel => _settings.Models.GetValueOrDefault(Active.Id) ?? Active.DefaultModel;

    private Service?[] _choices = [];
    private bool _updatingProvider;
    private static readonly ApiFormat[] Formats = Enum.GetValues<ApiFormat>();

    private void LoadProviders()
    {
        FormatPicker.ItemsSource = Formats.Select(FormatLabel).ToArray();
        _settings.ApiProfiles ??= [];
        foreach (var profile in _settings.ApiProfiles)
        {
            if (profile == null || !Enum.TryParse<ApiFormat>(profile.Format, out var format)) continue;
            try { _profiles.Add(Service.Custom(profile.Name, profile.Endpoint, format)); }
            catch (PlanningException) { /* Ignore damaged profiles without reusing their credentials. */ }
        }
        var previous = Service.Presets.Concat(_profiles).FirstOrDefault(p => p.Id == _settings.PlanningProvider);
        SelectProvider(previous ?? Service.Claude);
        if (previous == null) _canRequest = false;
    }

    private static string FormatLabel(ApiFormat format) => format switch
    {
        ApiFormat.Messages => "Anthropic Messages · x-api-key",
        ApiFormat.Responses => "OpenAI Responses · Bearer",
        ApiFormat.ModernChat => "Chat Completions · max_completion_tokens",
        ApiFormat.Azure => "Azure OpenAI v1 · api-key",
        _ => "Chat Completions · max_tokens"
    };

    private void SelectProvider(Service? service)
    {
        _selected = service;
        var group = service?.Group ?? ServiceGroup.Custom;
        bool local = group == ServiceGroup.Local;
        bool custom = group == ServiceGroup.Custom;
        Button[] tabs = [CloudTab, LocalTab, CustomTab];
        for (int i = 0; i < tabs.Length; i++)
        {
            bool active = i == (int)group;
            tabs[i].Background = new SolidColorBrush(active ? Color.FromRgb(37, 76, 73) : Color.FromRgb(37, 48, 60));
            tabs[i].Foreground = active ? (Brush)FindResource("Mint") : Brushes.WhiteSmoke;
        }
        var choices = custom ? _profiles.Cast<Service?>().Prepend(null).ToArray()
            : Service.Presets.Where(p => p.Group == group).ToArray();
        ProviderLabel.Text = custom ? "Gespeichertes Profil" : local ? "Lokaler Server" : "Anbieter";
        ProviderLabel.Visibility = ProviderPicker.Visibility = choices.Length > 1 ? Visibility.Visible : Visibility.Collapsed;
        _updatingProvider = true;
        try
        {
            if (!_choices.SequenceEqual(choices))
            {
                _choices = choices;
                ProviderPicker.ItemsSource = _choices.Select(p => p?.Name ?? "+ Neues Profil").ToArray();
            }
            ProviderPicker.SelectedIndex = Array.IndexOf(_choices, service);
        }
        finally { _updatingProvider = false; }
        Destination.Text = service?.Endpoint ?? "";
        Destination.Visibility = service == null ? Visibility.Collapsed : Visibility.Visible;
        CustomFields.Visibility = service == null ? Visibility.Visible : Visibility.Collapsed;
        RemoveProfile.Visibility = custom && service != null ? Visibility.Visible : Visibility.Collapsed;
        LocalModels.Visibility = local ? Visibility.Visible : Visibility.Collapsed;
        ProfileName.Clear();
        Address.Clear();
        _format = service?.Format ?? ApiFormat.Chat;
        FormatPicker.SelectedIndex = Array.IndexOf(Formats, _format);
        if (custom && service != null) Destination.Text += "\n" + FormatLabel(_format);
        Secret.Clear();
        var model = service == null ? "" : StoredModel;
        string[] suggestions = service?.Id switch
        {
            "Claude" => ["claude-opus-4-6", "claude-haiku-4-5"],
            "OpenAI" => ["gpt-4.1", "gpt-4.1-nano", "gpt-4o-mini"],
            "OpenRouter" => ["openai/gpt-4.1", "anthropic/claude-sonnet-4.6"],
            _ when custom => CustomExamples(),
            _ => []
        };
        SetModels(suggestions.Prepend(service?.DefaultModel ?? ""), model);
        Feedback.Text = "";
        bool hasKey = false;
        bool available = true;
        try { hasKey = service != null && CredentialStore.Read(service.Id) != null; }
        catch (PlanningException ex) { Feedback.Text = ex.Message; available = false; }
        _canRequest = available && service != null && !string.IsNullOrWhiteSpace(Model.Text)
            && (hasKey || group != ServiceGroup.Cloud);
        KeyLabel.Text = hasKey ? "Key gespeichert · leer lassen zum Behalten"
            : group == ServiceGroup.Cloud ? "API-Key" : "API-Key · optional";
        Forget.Visibility = hasKey ? Visibility.Visible : Visibility.Collapsed;
        StorageNote.Text = local
            ? "Starte den lokalen Server. „Modelle laden“ fragt seine Modellliste ohne Plantext ab. Eigene Ports kannst du unter „Eigene API“ eintragen."
            : "Windows speichert Keys getrennt je Dienst. Erst „Vorschlag erstellen“ sendet Plandaten. API-Kosten sind möglich.";
        if (custom) StorageNote.Text += " Nur vertrauenswürdige URLs verwenden.";
        ModelLabel.Text = local ? "Modell-ID" : custom ? "Modell-ID · Beispiele oder eigene Eingabe" : "Modell auswählen oder ID eingeben";
    }

    private void SaveProvider()
    {
        var service = _selected ?? Service.Custom(ProfileName.Text.Trim(), Address.Text.Trim(), _format);
        if (_selected == null && _profiles.Any(p => string.Equals(p.Name, service.Name, StringComparison.OrdinalIgnoreCase)))
            throw new PlanningException("Dieser Profilname ist schon vergeben.");
        string model = Model.Text.Trim();
        string key = Secret.Password.Trim();
        bool replace = key.Length != 0;
        if (!replace && _selected != null) key = CredentialStore.Read(service.Id) ?? "";
        service.Validate(model, key);
        if (replace) CredentialStore.Save(service.Id, key);
        else if (_selected == null) CredentialStore.Delete(service.Id);
        Secret.Clear();
        if (_selected == null)
        {
            _profiles.Add(service);
            _settings.ApiProfiles.Add(new(service.Name, service.Endpoint, service.Format.ToString()));
        }
        _selected = service;
        _settings.PlanningProvider = service.Id;
        _settings.Models[service.Id] = model;
        if (_context == null) Close();
        else ShowStage(Stage.Request);
    }

    private void Cloud_Click(object sender, RoutedEventArgs e) => SwitchGroup(ServiceGroup.Cloud);
    private void Local_Click(object sender, RoutedEventArgs e) => SwitchGroup(ServiceGroup.Local);
    private void Custom_Click(object sender, RoutedEventArgs e) => SwitchGroup(ServiceGroup.Custom);

    private void SwitchGroup(ServiceGroup group)
    {
        if ((_selected?.Group ?? ServiceGroup.Custom) == group) return;
        var options = Service.Presets.Concat(_profiles).Where(p => p.Group == group);
        SelectProvider(options.FirstOrDefault(p => p.Id == _settings.PlanningProvider) ?? options.FirstOrDefault());
    }

    private void ProviderChanged(object sender, SelectionChangedEventArgs e)
    {
        int index = ProviderPicker.SelectedIndex;
        if (!_updatingProvider && index >= 0)
            SelectProvider(_choices[index]);
    }

    private void FormatChanged(object sender, SelectionChangedEventArgs e)
    {
        if (FormatPicker.SelectedIndex < 0) return;
        _format = Formats[FormatPicker.SelectedIndex];
        if (_selected == null) SetModels(CustomExamples(), Model.Text);
        FormatHint.Text = _format switch
        {
            ApiFormat.Messages => "Für Claude-kompatible Dienste mit /messages.",
            ApiFormat.Responses => "Für Dienste mit /responses.",
            ApiFormat.Azure => "Für Azure OpenAI. Als Modell den Bereitstellungsnamen eingeben.",
            ApiFormat.ModernChat => "Für neuere OpenAI-Modelle mit /chat/completions.",
            _ => "Üblich für OpenAI-kompatible Server mit /chat/completions."
        };
    }

    // Examples only. Custom servers decide which IDs they accept.
    private string[] CustomExamples() => _format switch
    {
        ApiFormat.Messages => [Service.Claude.DefaultModel, "claude-haiku-4-5"],
        ApiFormat.Azure => [],
        _ => [Service.OpenAI.DefaultModel, "gpt-4.1", "gpt-4o-mini"]
    };

    private void SetModels(IEnumerable<string> options, string current)
    {
        Model.ItemsSource = options.Prepend(current).Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().ToArray();
        Model.Text = current;
    }

    private async void LocalModels_Click(object sender, RoutedEventArgs e)
    {
        if (_pending != null || _selected?.Group != ServiceGroup.Local) return;
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        _pending = cancel;
        Next.IsEnabled = Setup.IsEnabled = false;
        Feedback.Text = "Lokale Modelle werden geladen …";
        try
        {
            string key = Secret.Password.Trim();
            if (key.Length == 0) key = CredentialStore.Read(Active.Id) ?? "";
            var models = await _client.LocalModelsAsync(Active, key, cancel.Token);
            cancel.Token.ThrowIfCancellationRequested();
            Feedback.Text = models.Length == 0 ? "Auf diesem Server sind keine Modelle verfügbar." : "";
            Setup.IsEnabled = true;
            if (models.Length > 0)
            {
                SetModels(models, Model.Text);
                Model.Focus();
                Model.IsDropDownOpen = true;
            }
        }
        catch (Exception) { Feedback.Text = "Keine Modellliste erhalten. Server prüfen oder die Modell-ID direkt eintragen."; }
        finally { _pending = null; Next.IsEnabled = Setup.IsEnabled = true; }
    }

    private void Forget_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, $"Key für {Active.Name} von diesem PC löschen?",
            "FocuSee", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try { CredentialStore.Delete(Active.Id); SelectProvider(Active); }
        catch (PlanningException ex) { Feedback.Text = ex.Message; }
    }

    private void RemoveProfile_Click(object sender, RoutedEventArgs e)
    {
        if (_selected?.Group != ServiceGroup.Custom || MessageBox.Show(this, $"Profil „{Active.Name}“ samt Key löschen?",
            "FocuSee", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            CredentialStore.Delete(Active.Id);
            _settings.ApiProfiles.RemoveAll(p => p?.Name == Active.Name);
            _settings.Models.Remove(Active.Id);
            if (_settings.PlanningProvider == Active.Id) _settings.PlanningProvider = Service.Claude.Id;
            _profiles.Remove(Active);
            SelectProvider(_profiles.FirstOrDefault());
        }
        catch (PlanningException ex) { Feedback.Text = ex.Message; }
    }
}
