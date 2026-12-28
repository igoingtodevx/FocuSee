using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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

    private void WindowSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!IsLoaded || !e.HeightChanged) return;
        var area = SystemParameters.WorkArea;
        if (Top + ActualHeight > area.Bottom && Top < area.Bottom && Top >= area.Top)
            Top = Math.Max(area.Top, area.Bottom - ActualHeight - 8);
    }

    private void LoadProviders()
    {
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
        ProviderPicker.Content = service?.Name ?? "Neues Profil";
        Destination.Text = service?.Endpoint ?? "";
        Destination.Visibility = service == null ? Visibility.Collapsed : Visibility.Visible;
        CustomFields.Visibility = service == null ? Visibility.Visible : Visibility.Collapsed;
        RemoveProfile.Visibility = custom && service != null ? Visibility.Visible : Visibility.Collapsed;
        LocalModels.Visibility = local ? Visibility.Visible : Visibility.Collapsed;
        ProfileName.Clear();
        Address.Clear();
        _format = service?.Format ?? ApiFormat.Chat;
        FormatPicker.Content = FormatLabel(_format);
        if (custom && service != null) Destination.Text += "\n" + FormatLabel(_format);
        Secret.Clear();
        Model.Text = service == null ? "" : StoredModel;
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

    private static void Pick<T>(Button button, IEnumerable<T> options, Func<T, string> label, Action<T> select)
    {
        var menu = new ContextMenu
        {
            PlacementTarget = button, Placement = PlacementMode.Bottom, MinWidth = button.ActualWidth,
            Background = new SolidColorBrush(Color.FromRgb(30, 40, 51)),
            BorderBrush = Brushes.SlateGray, MaxHeight = Math.Min(420, SystemParameters.WorkArea.Height * .65)
        };
        foreach (var option in options)
        {
            var item = new MenuItem { Header = new TextBlock { Text = label(option) }, Padding = new Thickness(10, 5, 10, 5),
                Foreground = Brushes.WhiteSmoke, Background = menu.Background };
            item.Click += (_, _) => select(option);
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }

    private void Provider_Click(object sender, RoutedEventArgs e)
    {
        if (_selected == null || Active.Group == ServiceGroup.Custom)
            Pick(ProviderPicker, _profiles.Cast<Service?>().Prepend(null), s => s?.Name ?? "+ Neues Profil", SelectProvider);
        else
            Pick(ProviderPicker, Service.Presets.Where(p => p.Group == Active.Group), s => s.Name, SelectProvider);
    }

    private void Format_Click(object sender, RoutedEventArgs e) =>
        Pick(FormatPicker, Enum.GetValues<ApiFormat>(), FormatLabel, value =>
        {
            _format = value;
            FormatPicker.Content = FormatLabel(value);
        });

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
            if (models.Length > 0) Pick(LocalModels, models, id => id, id => Model.Text = id);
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
