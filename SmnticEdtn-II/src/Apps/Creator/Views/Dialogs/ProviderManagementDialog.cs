using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using OpenExamSuite.Creator.Services;

namespace OpenExamSuite.Creator.Views.Dialogs;

public sealed class ProviderManagementDialog : Window
{
    private readonly GitHubSettingsStore _settingsStore = new();
    private readonly ProviderCatalogService _catalog = new();
    private readonly List<ProviderProfile> _providers;
    private readonly ListBox _list = new() { Width = 250 };
    private readonly TextBox _name = new();
    private readonly ComboBox _type = new() { ItemsSource = new[] { "Individual", "Organisation" }, SelectedIndex = 0 };
    private readonly TextBox _logoUrl = new();
    private readonly TextBox _description = new() { AcceptsReturn = true, Height = 70, TextWrapping = TextWrapping.Wrap };
    private readonly TextBox _website = new();
    private readonly TextBox _email = new();
    private readonly TextBox _phone = new();
    private readonly TextBox _location = new();
    private readonly TextBox _delivery = new() { Text = "Online" };
    private readonly CheckBox _enabled = new() { Content = "Provider is enabled", IsChecked = true };
    private readonly CheckBox _published = new() { Content = "Publish this provider on the website" };
    private readonly List<(CheckBox Enabled, TextBox Opens, TextBox Closes)> _days = [];
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap };

    public ProviderManagementDialog()
    {
        Title = "Provider Management";
        Width = 1040; Height = 760; MinWidth = 900; MinHeight = 640;
        CanResize = true; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        _providers = _catalog.LoadLocal();
        _list.ItemsSource = _providers;
        _list.SelectionChanged += (_, _) => LoadSelected();
        var add = new Button { Content = "Add provider" };
        var delete = new Button { Content = "Remove" };
        var save = new Button { Content = "Save provider" };
        var publish = new Button { Content = "Publish catalogue" };
        add.Click += (_, _) => AddProvider();
        delete.Click += async (_, _) => await RemoveProviderAsync();
        save.Click += (_, _) => SaveProvider();
        publish.Click += async (_, _) => await PublishCatalogueAsync();

        var fields = new StackPanel { Spacing = 8, Margin = new Thickness(16) };
        fields.Children.Add(Field("Provider name", _name));
        fields.Children.Add(Field("Provider type", _type));
        fields.Children.Add(Field("Logo / profile image URL", _logoUrl));
        fields.Children.Add(Field("Description / background", _description));
        fields.Children.Add(Field("Website", _website));
        fields.Children.Add(Field("Contact email", _email));
        fields.Children.Add(Field("Contact phone", _phone));
        fields.Children.Add(Field("Location / operating area", _location));
        fields.Children.Add(Field("Delivery options (comma separated)", _delivery));
        fields.Children.Add(_enabled);
        fields.Children.Add(_published);
        fields.Children.Add(new TextBlock { Text = "Weekly availability", FontSize = 16, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 8, 0, 0) });
        var daysPanel = new Grid { ColumnDefinitions = new ColumnDefinitions("150,*,*"), RowSpacing = 5 };
        AddDayHeader(daysPanel);
        var names = new[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
        for (var i = 0; i < names.Length; i++)
        {
            var enabled = new CheckBox { Content = names[i] };
            var opens = new TextBox { Watermark = "09:00" };
            var closes = new TextBox { Watermark = "17:00" };
            _days.Add((enabled, opens, closes));
            daysPanel.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Grid.SetRow(enabled, i + 1); Grid.SetColumn(enabled, 0); daysPanel.Children.Add(enabled);
            Grid.SetRow(opens, i + 1); Grid.SetColumn(opens, 1); daysPanel.Children.Add(opens);
            Grid.SetRow(closes, i + 1); Grid.SetColumn(closes, 2); daysPanel.Children.Add(closes);
        }
        fields.Children.Add(daysPanel);
        fields.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { save, publish, delete } });
        fields.Children.Add(_status);

        var left = new StackPanel { Spacing = 8, Margin = new Thickness(12) };
        left.Children.Add(new TextBlock { Text = "Providers", FontSize = 16, FontWeight = FontWeight.SemiBold });
        left.Children.Add(_list);
        left.Children.Add(add);
        var layout = new Grid { ColumnDefinitions = new ColumnDefinitions("270,*") };
        layout.Children.Add(new Border
        {
            BorderBrush = new SolidColorBrush(Color.Parse("#B8C2CC")),
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = left
        });
        var editorScroll = new ScrollViewer
        {
            Content = fields,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        Grid.SetColumn(editorScroll, 1);
        layout.Children.Add(editorScroll);
        Content = layout;
        if (_providers.Count > 0) _list.SelectedIndex = 0;
        else AddProvider();
    }

    private static Control Field(string label, Control editor) => new StackPanel
    {
        Spacing = 3,
        Children = { new TextBlock { Text = label }, editor }
    };

    private static void AddDayHeader(Grid grid)
    {
        var labels = new[] { "Day", "Opens", "Closes" };
        for (var i = 0; i < labels.Length; i++)
        {
            var text = new TextBlock { Text = labels[i], FontWeight = FontWeight.SemiBold };
            Grid.SetRow(text, 0); Grid.SetColumn(text, i); grid.Children.Add(text);
        }
        grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
    }

    private void AddProvider()
    {
        var provider = new ProviderProfile { Name = "New provider" };
        _providers.Add(provider);
        _list.ItemsSource = null; _list.ItemsSource = _providers;
        _list.SelectedItem = provider;
        _name.Focus();
    }

    private void LoadSelected()
    {
        if (_list.SelectedItem is not ProviderProfile p) return;
        _name.Text = p.Name; _type.SelectedItem = p.Type; _logoUrl.Text = p.LogoUrl; _description.Text = p.Description;
        _website.Text = p.Website; _email.Text = p.Email; _phone.Text = p.Phone;
        _location.Text = p.Location; _delivery.Text = p.DeliveryOptions;
        _enabled.IsChecked = p.Enabled; _published.IsChecked = p.Published;
        for (var i = 0; i < _days.Count; i++)
        {
            var day = p.Availability.FirstOrDefault(x => x.Day == _days[i].Enabled.Content?.ToString());
            _days[i].Enabled.IsChecked = day?.Enabled ?? false;
            _days[i].Opens.Text = day?.OpensAt ?? "09:00";
            _days[i].Closes.Text = day?.ClosesAt ?? "17:00";
        }
    }

    private bool SaveProvider()
    {
        if (_list.SelectedItem is not ProviderProfile p) return false;
        if (string.IsNullOrWhiteSpace(_name.Text)) { _status.Text = "Enter a provider name."; return false; }
        for (var i = 0; i < _days.Count; i++)
        {
            if (_days[i].Enabled.IsChecked != true) continue;
            if (!TimeOnly.TryParseExact(_days[i].Opens.Text, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var opens)
                || !TimeOnly.TryParseExact(_days[i].Closes.Text, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var closes)
                || closes <= opens)
            {
                _status.Text = $"Check the opening and closing times for {new[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" }[i]}. Use 24-hour HH:mm times, and make closing later than opening.";
                return false;
            }
        }
        p.Name = _name.Text.Trim(); p.Type = _type.SelectedItem?.ToString() ?? "Individual";
        p.LogoUrl = _logoUrl.Text?.Trim() ?? ""; p.Description = _description.Text?.Trim() ?? ""; p.Website = _website.Text?.Trim() ?? "";
        p.Email = _email.Text?.Trim() ?? ""; p.Phone = _phone.Text?.Trim() ?? "";
        p.Location = _location.Text?.Trim() ?? ""; p.DeliveryOptions = _delivery.Text?.Trim() ?? "";
        p.Enabled = _enabled.IsChecked == true; p.Published = _published.IsChecked == true;
        var names = new[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
        p.Availability = names.Select((day, i) => new ProviderAvailabilityDay
        {
            Day = day, Enabled = _days[i].Enabled.IsChecked == true,
            OpensAt = _days[i].Opens.Text?.Trim() ?? "09:00",
            ClosesAt = _days[i].Closes.Text?.Trim() ?? "17:00"
        }).ToList();
        _catalog.SaveLocal(_providers);
        _list.ItemsSource = null; _list.ItemsSource = _providers;
        _list.SelectedItem = p;
        _status.Text = "Provider saved locally. Publishing is a separate action.";
        return true;
    }

    private async Task RemoveProviderAsync()
    {
        if (_list.SelectedItem is not ProviderProfile p) return;
        if (!await ConfirmRemoveAsync(p.Name)) return;
        _providers.Remove(p);
        _catalog.SaveLocal(_providers);
        _list.ItemsSource = null; _list.ItemsSource = _providers;
        if (_providers.Count > 0) _list.SelectedIndex = 0;
        else ClearEditor();
        _status.Text = "Provider removed from Creator's local list. Publish the catalogue to update the website.";
    }

    private async Task PublishCatalogueAsync()
    {
        if (_list.SelectedItem is not null && !SaveProvider()) return;
        var settings = _settingsStore.Load();
        _status.Text = "Publishing provider catalogue...";
        var result = await _catalog.PublishAsync(settings, _providers);
        _status.Text = result.Message;
    }

    private async Task<bool> ConfirmRemoveAsync(string providerName)
    {
        var confirmed = false;
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        var dialog = new Window
        {
            Title = "Remove provider",
            Width = 420,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Thickness(20),
                Spacing = 16,
                Children =
                {
                    new TextBlock
                    {
                        Text = $"Remove '{providerName}' from Creator? The public catalogue changes only after you publish it again.",
                        TextWrapping = TextWrapping.Wrap
                    },
                    buttons
                }
            }
        };
        var cancel = new Button { Content = "Cancel" };
        var remove = new Button { Content = "Remove" };
        cancel.Click += (_, _) => dialog.Close();
        remove.Click += (_, _) => { confirmed = true; dialog.Close(); };
        buttons.Children.Add(cancel);
        buttons.Children.Add(remove);
        await dialog.ShowDialog(this);
        return confirmed;
    }

    private void ClearEditor()
    {
        _name.Text = _logoUrl.Text = _description.Text = _website.Text = _email.Text = _phone.Text = _location.Text = "";
        _delivery.Text = "Online"; _enabled.IsChecked = true; _published.IsChecked = false;
        foreach (var day in _days) { day.Enabled.IsChecked = false; day.Opens.Text = "09:00"; day.Closes.Text = "17:00"; }
    }
}