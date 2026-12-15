using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using OpenExamSuite.Creator.Services;
using OpenExamSuite.Shared.Utilities;
using OpenExamSuite.Storage.Services;

namespace OpenExamSuite.Creator.Views.Dialogs;

public sealed class ProviderManagementView : UserControl
{
    private Popup? _activeHelpPopup;
    private readonly GitHubSettingsStore _settingsStore = new();
    private readonly ProviderCatalogService _catalog = new();
    private readonly ProviderScheduleService _scheduleService = new();
    private readonly ProviderDependencyService _dependencies = new(new ExamLibraryService(), new Reader());
    private readonly List<ProviderProfile> _providers;
    private readonly ListBox _list = new() { HorizontalAlignment = HorizontalAlignment.Stretch, MinHeight = 180 };
    private readonly TextBox _name = new();
    private readonly ComboBox _type = new() { ItemsSource = new[] { "Individual", "Organisation" }, SelectedIndex = 0 };
    private readonly TextBox _logoUrl = new();
    private readonly TextBox _description = new() { AcceptsReturn = true, Height = 70, TextWrapping = TextWrapping.Wrap };
    private readonly TextBox _website = new();
    private readonly TextBox _email = new();
    private readonly TextBox _phone = new();
    private readonly TextBox _location = new();
    private readonly ComboBox _delivery = new() { ItemsSource = new[] { "Online", "In person", "Hybrid" }, SelectedIndex = 0 };
    private readonly TextBlock _websiteValidation = ValidationHint();
    private readonly TextBlock _emailValidation = ValidationHint();
    private readonly TextBlock _phoneValidation = ValidationHint();
    private readonly TextBlock _imageValidation = ValidationHint();
    private readonly CheckBox _enabled = new() { Content = "Provider is enabled", IsChecked = true };
    private readonly CheckBox _published = new() { Content = "Publish this provider on the website" };
    private readonly List<(CheckBox Enabled, TimePicker Opens, TimePicker Closes)> _days = [];
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, FontWeight = FontWeight.SemiBold };
    private readonly TextBlock _providerState = new() { TextWrapping = TextWrapping.Wrap };
    private readonly ComboBox _scheduleAction = new() { ItemsSource = new[] { "Publish", "Unpublish" }, SelectedIndex = 0 };
    private readonly DatePicker _scheduleDate = new() { SelectedDate = DateTimeOffset.Now.Date.AddDays(1) };
    private readonly TimePicker _scheduleTime = new() { ClockIdentifier = "24HourClock", MinuteIncrement = 15, SelectedTime = TimeSpan.FromHours(9) };
    private readonly TextBox _scheduleTimeZone = new() { Text = TimeZoneInfo.Local.Id };
    private readonly ListBox _scheduleList = new() { Height = 130 };

    public ProviderManagementView()
    {
        _providers = _catalog.LoadLocal();
        _list.ItemsSource = _providers;
        _list.SelectionChanged += (_, _) => LoadSelected();
        _website.TextChanged += (_, _) => ValidateWebsite(showOptional: true);
        _email.TextChanged += (_, _) => ValidateEmail(showOptional: true);
        _phone.TextChanged += (_, _) => ValidatePhone(showOptional: true);
        _logoUrl.TextChanged += (_, _) => ValidateImageUrl(showOptional: true);

        var add = new Button { Content = "Add provider" };
        var delete = new Button { Content = "Remove provider" };
        var save = new Button { Content = "Save draft" };
        var publish = new Button { Content = "Publish website catalogue" };
        add.Click += (_, _) => AddProvider();
        delete.Click += async (_, _) => await RemoveProviderAsync();
        save.Click += (_, _) => SaveProvider();
        publish.Click += async (_, _) => await PublishCatalogueAsync();

        var fields = new StackPanel { Spacing = 16, Margin = new Thickness(26, 22, 30, 28), MinWidth = 760, HorizontalAlignment = HorizontalAlignment.Stretch };
        fields.Children.Add(Section("Provider details", "Basic information visitors will see."));
        fields.Children.Add(Field("Provider name *", _name, "Example: Nagendra Kumar or Acme Learning"));
        fields.Children.Add(Field("Provider type", _type, "Choose Individual for a person or Organisation for a company or institution."));
        fields.Children.Add(FieldWithValidation("Logo / profile image URL (optional)", _logoUrl, "Paste a publicly accessible HTTPS image URL. Image upload is not available in this version.", _imageValidation));
        fields.Children.Add(Field("Description (optional)", _description, "Briefly explain who you are and what you provide."));
        fields.Children.Add(Section("Contact and delivery", "Add the details customers can use to learn more or contact the provider."));
        fields.Children.Add(FieldWithValidation("Website (optional)", _website, "Example: https://example.com", _websiteValidation));
        fields.Children.Add(FieldWithValidation("Contact email (optional)", _email, "Example: contact@example.com", _emailValidation));
        fields.Children.Add(FieldWithValidation("Contact phone (optional)", _phone, "Include country code where possible, e.g. +91 98765 43210.", _phoneValidation));
        fields.Children.Add(Field("Location / operating area (optional)", _location, "Example: Hyderabad, India or Online"));
        fields.Children.Add(Field("Delivery option", _delivery, "Choose how this provider delivers services."));
        fields.Children.Add(Section("Availability", "Select the days and hours when this provider is available. Leave a day unchecked when closed."));
        var daysPanel = new Grid { ColumnDefinitions = new ColumnDefinitions("112,*,*"), ColumnSpacing = 12, RowSpacing = 10, HorizontalAlignment = HorizontalAlignment.Stretch };
        AddDayHeader(daysPanel);
        var names = new[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
        for (var i = 0; i < names.Length; i++)
        {
            var enabled = new CheckBox { Content = names[i], VerticalAlignment = VerticalAlignment.Center };
            var opens = new TimePicker { ClockIdentifier = "24HourClock", MinuteIncrement = 15, SelectedTime = TimeSpan.FromHours(9), HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Center };
            var closes = new TimePicker { ClockIdentifier = "24HourClock", MinuteIncrement = 15, SelectedTime = TimeSpan.FromHours(17), Width = 176, MinWidth = 176, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
            _days.Add((enabled, opens, closes));
            daysPanel.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Grid.SetRow(enabled, i + 1); Grid.SetColumn(enabled, 0); daysPanel.Children.Add(enabled);
            Grid.SetRow(opens, i + 1); Grid.SetColumn(opens, 1); daysPanel.Children.Add(opens);
            Grid.SetRow(closes, i + 1); Grid.SetColumn(closes, 2); daysPanel.Children.Add(closes);
        }
        fields.Children.Add(daysPanel);
        fields.Children.Add(Section("Website visibility", "Control whether the provider is active and whether it appears in the public catalogue."));
        fields.Children.Add(_enabled);
        fields.Children.Add(_published);
        fields.Children.Add(_providerState);
        fields.Children.Add(Section("Scheduled publication", "Schedule a provider to appear or disappear from the public catalogue at a chosen local date and time. The schedule is stored in the private ProfessionalHub repository."));
        fields.Children.Add(Field("Action", _scheduleAction, "Publish adds the provider to the public catalogue. Unpublish removes it."));
        fields.Children.Add(Field("Effective date", _scheduleDate, "Choose the local calendar date."));
        fields.Children.Add(Field("Effective time", _scheduleTime, "24-hour time in 15-minute intervals."));
        fields.Children.Add(Field("Time zone", _scheduleTimeZone, "Windows time-zone ID, e.g. India Standard Time. The scheduled instant is stored in UTC."));
        var scheduleButtons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var schedule = new Button { Content = "Schedule action" };
        var refreshSchedules = new Button { Content = "Refresh schedules" };
        var cancelSchedule = new Button { Content = "Cancel selected" };
        schedule.Click += async (_, _) => await ScheduleProviderActionAsync();
        refreshSchedules.Click += async (_, _) => await RefreshSchedulesAsync();
        cancelSchedule.Click += async (_, _) => await CancelSelectedScheduleAsync();
        scheduleButtons.Children.Add(schedule); scheduleButtons.Children.Add(refreshSchedules); scheduleButtons.Children.Add(cancelSchedule);
        fields.Children.Add(scheduleButtons);
        fields.Children.Add(_scheduleList);
        fields.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { save, publish, delete } });
        fields.Children.Add(_status);

        var left = new StackPanel { Spacing = 8, Margin = new Thickness(12), MinWidth = 250 };
        left.Children.Add(new TextBlock { Text = "Your providers", FontSize = 16, FontWeight = FontWeight.SemiBold });
        left.Children.Add(_list);
        left.Children.Add(add);
        var layout = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto"),
            ColumnDefinitions = new ColumnDefinitions("270,*")
        };
        var sidebarScroll = new ScrollViewer
        {
            Content = left,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        var sidebarTopHorizontal = CreateHorizontalBar(14);
        var sidebarBottomHorizontal = CreateHorizontalBar(14);
        var syncingSidebarBars = false;
        void SetSidebarHorizontal(double value)
        {
            if (syncingSidebarBars) return;
            syncingSidebarBars = true;
            sidebarScroll.Offset = new Vector(value, sidebarScroll.Offset.Y);
            sidebarTopHorizontal.Value = sidebarBottomHorizontal.Value = value;
            syncingSidebarBars = false;
        }
        sidebarTopHorizontal.ValueChanged += (_, _) => SetSidebarHorizontal(sidebarTopHorizontal.Value);
        sidebarBottomHorizontal.ValueChanged += (_, _) => SetSidebarHorizontal(sidebarBottomHorizontal.Value);
        sidebarScroll.ScrollChanged += (_, _) =>
        {
            var maximum = Math.Max(0, sidebarScroll.Extent.Width - sidebarScroll.Viewport.Width);
            syncingSidebarBars = true;
            foreach (var bar in new[] { sidebarTopHorizontal, sidebarBottomHorizontal })
            {
                bar.Maximum = maximum;
                bar.ViewportSize = sidebarScroll.Viewport.Width;
                bar.Value = Math.Clamp(sidebarScroll.Offset.X, 0, maximum);
                bar.IsVisible = true;
                bar.IsEnabled = maximum > 0;
            }
            syncingSidebarBars = false;
        };
        // The sidebar scrolls only in the centre row; its horizontal bars
        // are placed in the fixed outer rows of the dialog.
        var sidebarBorder = new Border
        {
            BorderBrush = new SolidColorBrush(Color.Parse("#B8C2CC")),
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = sidebarScroll
        };
        Grid.SetRow(sidebarBorder, 1);
        layout.Children.Add(sidebarBorder);
        var editorScroll = new ScrollViewer
        {
            Content = fields,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        var editorTopHorizontal = CreateHorizontalBar(16);
        var editorBottomHorizontal = CreateHorizontalBar(16);
        editorTopHorizontal.Margin = new Thickness(12, 4, 12, 0);
        editorBottomHorizontal.Margin = new Thickness(12, 0, 12, 4);
        var syncingEditorBars = false;
        void SetEditorHorizontal(double value)
        {
            if (syncingEditorBars) return;
            syncingEditorBars = true;
            editorScroll.Offset = new Vector(value, editorScroll.Offset.Y);
            editorTopHorizontal.Value = editorBottomHorizontal.Value = value;
            syncingEditorBars = false;
        }
        editorTopHorizontal.ValueChanged += (_, _) => SetEditorHorizontal(editorTopHorizontal.Value);
        editorBottomHorizontal.ValueChanged += (_, _) => SetEditorHorizontal(editorBottomHorizontal.Value);
        editorScroll.ScrollChanged += (_, _) =>
        {
            var maximum = Math.Max(0, editorScroll.Extent.Width - editorScroll.Viewport.Width);
            syncingEditorBars = true;
            foreach (var bar in new[] { editorTopHorizontal, editorBottomHorizontal })
            {
                bar.Maximum = maximum;
                bar.ViewportSize = editorScroll.Viewport.Width;
                bar.Value = Math.Clamp(editorScroll.Offset.X, 0, maximum);
                bar.IsVisible = maximum > 0;
            }
            syncingEditorBars = false;
        };
        Grid.SetColumn(editorScroll, 1);
        Grid.SetRow(editorScroll, 1);
        layout.Children.Add(editorScroll);

        // Fixed horizontal scrollbar strips sit outside both vertical scroll
        // viewers and remain visible while either pane is scrolled vertically.
        var topBars = new Grid { ColumnDefinitions = new ColumnDefinitions("270,*") };
        Grid.SetColumn(editorTopHorizontal, 1);
        topBars.Children.Add(sidebarTopHorizontal);
        topBars.Children.Add(editorTopHorizontal);
        Grid.SetRow(topBars, 0);
        layout.Children.Add(topBars);

        var bottomBars = new Grid { ColumnDefinitions = new ColumnDefinitions("270,*") };
        Grid.SetColumn(editorBottomHorizontal, 1);
        bottomBars.Children.Add(sidebarBottomHorizontal);
        bottomBars.Children.Add(editorBottomHorizontal);
        Grid.SetRow(bottomBars, 2);
        layout.Children.Add(bottomBars);
        Content = layout;
        if (_providers.Count > 0) _list.SelectedIndex = 0;
        else AddProvider();
        _ = RefreshSchedulesAsync();
    }

    private Window OwnerWindow => TopLevel.GetTopLevel(this) as Window ?? throw new InvalidOperationException("Provider settings must be opened inside the Creator settings window.");

    private Control Section(string title, string description)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 12, 0, 2) };
        row.Children.Add(new TextBlock { Text = title, FontSize = 16, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        var info = HelpButton(title, description); Grid.SetColumn(info, 1); row.Children.Add(info);
        return row;
    }

    private static ScrollBar CreateHorizontalBar(double height) => new()
    {
        Orientation = Orientation.Horizontal,
        Height = height,
        Minimum = 0,
        SmallChange = 24,
        LargeChange = 120
    };

    private static TextBlock ValidationHint() => new() { TextWrapping = TextWrapping.Wrap, FontSize = 11, Foreground = Brushes.Gray };

    private Control FieldWithValidation(string label, Control editor, string hint, TextBlock validation)
    {
        var stack = new StackPanel { Spacing = 2 };
        stack.Children.Add(Field(label, editor, hint)); stack.Children.Add(validation); return stack;
    }

    private Control Field(string label, Control editor, string hint)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("190,Auto,*"), ColumnSpacing = 9, Margin = new Thickness(0, 3) };
        row.Children.Add(new TextBlock { Text = label, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
        var info = HelpButton(label, hint); Grid.SetColumn(info, 1); row.Children.Add(info);
        Grid.SetColumn(editor, 2); editor.HorizontalAlignment = HorizontalAlignment.Stretch; editor.MinWidth = 170; row.Children.Add(editor);
        return row;
    }

    private Button HelpButton(string title, string message)
    {
        var button = new Button { Content = "ⓘ", Width = 21, Height = 21, MinWidth = 21, Padding = new Thickness(0), FontSize = 13,
            CornerRadius = new CornerRadius(11), Background = new SolidColorBrush(Color.Parse("#EEF4FC")), Foreground = new SolidColorBrush(Color.Parse("#52739E")),
            BorderBrush = new SolidColorBrush(Color.Parse("#D8E3F0")), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center };
        button.Click += (_, _) => ShowHelp(button, title, message); return button;
    }

    private void ShowHelp(Button anchor, string title, string message)
    {
        if (_activeHelpPopup is not null) _activeHelpPopup.IsOpen = false;
        var popup = new Popup { PlacementTarget = anchor, Placement = PlacementMode.Bottom, VerticalOffset = 7, IsLightDismissEnabled = true,
            Child = new Border { MaxWidth = 340, Padding = new Thickness(14, 11), CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Color.Parse("#C8D9F5")), Background = Brushes.White,
                BoxShadow = new BoxShadows(new BoxShadow { Blur = 18, Spread = 1, Color = Color.Parse("#260B2447") }),
                Child = new StackPanel { Spacing = 5, Children = { new TextBlock { Text = title, FontWeight = FontWeight.SemiBold },
                    new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, FontSize = 12, MaxWidth = 310 } } } } };
        _activeHelpPopup = popup; popup.Closed += (_, _) => { if (ReferenceEquals(_activeHelpPopup, popup)) _activeHelpPopup = null; }; popup.IsOpen = true;
    }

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

    private bool ValidateWebsite(bool showOptional)
    {
        var value = _website.Text?.Trim() ?? "";
        var valid = value.Length == 0 || (Uri.TryCreate(value, UriKind.Absolute, out var uri) && (uri.Scheme == "http" || uri.Scheme == "https") && !string.IsNullOrWhiteSpace(uri.Host));
        _websiteValidation.Text = value.Length == 0 ? (showOptional ? "Optional." : "") : valid ? "✓ Valid website address." : "Enter a complete address such as https://example.com.";
        _websiteValidation.Foreground = value.Length == 0 || valid ? Brushes.Gray : Brushes.IndianRed;
        return valid;
    }

    private bool ValidateEmail(bool showOptional)
    {
        var value = _email.Text?.Trim() ?? "";
        var valid = value.Length == 0 || (System.Net.Mail.MailAddress.TryCreate(value, out var address) && address.Address.Equals(value, StringComparison.OrdinalIgnoreCase));
        _emailValidation.Text = value.Length == 0 ? (showOptional ? "Optional." : "") : valid ? "✓ Valid email address." : "Enter an email address such as name@example.com.";
        _emailValidation.Foreground = value.Length == 0 || valid ? Brushes.Gray : Brushes.IndianRed;
        return valid;
    }

    private bool ValidatePhone(bool showOptional)
    {
        var value = _phone.Text?.Trim() ?? "";
        var digits = value.Count(char.IsDigit);
        var allowed = value.All(ch => char.IsDigit(ch) || ch is '+' or '-' or '(' or ')' or '.' or ' ');
        var valid = value.Length == 0 || (allowed && digits is >= 7 and <= 15 && (!value.Contains('+') || value.StartsWith('+')));
        _phoneValidation.Text = value.Length == 0 ? (showOptional ? "Optional." : "") : valid ? "✓ Phone number format looks valid." : "Use 7–15 digits. You may include +, spaces, brackets or hyphens; put + at the beginning.";
        _phoneValidation.Foreground = value.Length == 0 || valid ? Brushes.Gray : Brushes.IndianRed;
        return valid;
    }

    private bool ValidateImageUrl(bool showOptional)
    {
        var value = _logoUrl.Text?.Trim() ?? "";
        var valid = value.Length == 0 || (Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == "https" && !string.IsNullOrWhiteSpace(uri.Host));
        _imageValidation.Text = value.Length == 0 ? (showOptional ? "Optional." : "") : valid ? "✓ HTTPS image address looks valid." : "Enter a complete HTTPS image address, or leave it blank.";
        _imageValidation.Foreground = value.Length == 0 || valid ? Brushes.Gray : Brushes.IndianRed;
        return valid;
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
        _location.Text = p.Location;
        _delivery.SelectedItem = new[] { "Online", "In person", "Hybrid" }.FirstOrDefault(x => x.Equals(p.DeliveryOptions, StringComparison.OrdinalIgnoreCase)) ?? "Online";
        ValidateWebsite(showOptional: true); ValidateEmail(showOptional: true); ValidatePhone(showOptional: true); ValidateImageUrl(showOptional: true);
        _enabled.IsChecked = p.Enabled; _published.IsChecked = p.Published;
        UpdateProviderState(p);
        for (var i = 0; i < _days.Count; i++)
        {
            var day = p.Availability.FirstOrDefault(x => x.Day == _days[i].Enabled.Content?.ToString());
            _days[i].Enabled.IsChecked = day?.Enabled ?? false;
            _days[i].Opens.SelectedTime = TimeSpan.TryParseExact(day?.OpensAt ?? "09:00", @"hh\:mm", CultureInfo.InvariantCulture, out var opens) ? opens : TimeSpan.FromHours(9);
            _days[i].Closes.SelectedTime = TimeSpan.TryParseExact(day?.ClosesAt ?? "17:00", @"hh\:mm", CultureInfo.InvariantCulture, out var closes) ? closes : TimeSpan.FromHours(17);
        }
    }

    private bool SaveProvider()
    {
        if (_list.SelectedItem is not ProviderProfile p) return false;
        if (string.IsNullOrWhiteSpace(_name.Text)) { _status.Text = "Provider name is required. Enter a person or organisation name."; _name.Focus(); return false; }
        if (!ValidateWebsite(showOptional: false)) { _status.Text = "Correct the website address or leave it blank."; _website.Focus(); return false; }
        if (!ValidateImageUrl(showOptional: false)) { _status.Text = "Correct the HTTPS profile image URL or leave it blank."; _logoUrl.Focus(); return false; }
        if (!ValidateEmail(showOptional: false)) { _status.Text = "Correct the contact email address or leave it blank."; _email.Focus(); return false; }
        if (!ValidatePhone(showOptional: false)) { _status.Text = "Enter a valid phone number with 7 to 15 digits, or leave it blank."; _phone.Focus(); return false; }
        for (var i = 0; i < _days.Count; i++)
        {
            if (_days[i].Enabled.IsChecked != true) continue;
            if (_days[i].Opens.SelectedTime is not TimeSpan opens
                || _days[i].Closes.SelectedTime is not TimeSpan closes
                || closes <= opens)
            {
                _status.Text = $"Choose valid opening and closing times for {new[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" }[i]}. Closing time must be later than opening time.";
                return false;
            }
        }
        p.Name = _name.Text.Trim(); p.Type = _type.SelectedItem?.ToString() ?? "Individual";
        p.LogoUrl = _logoUrl.Text?.Trim() ?? ""; p.Description = _description.Text?.Trim() ?? ""; p.Website = _website.Text?.Trim() ?? "";
        p.Email = _email.Text?.Trim() ?? ""; p.Phone = _phone.Text?.Trim() ?? "";
        p.Location = _location.Text?.Trim() ?? ""; p.DeliveryOptions = _delivery.SelectedItem?.ToString() ?? "Online";
        p.Enabled = _enabled.IsChecked == true; p.Published = _published.IsChecked == true;
        var names = new[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
        p.Availability = names.Select((day, i) => new ProviderAvailabilityDay
        {
            Day = day, Enabled = _days[i].Enabled.IsChecked == true,
            OpensAt = (_days[i].Opens.SelectedTime ?? TimeSpan.FromHours(9)).ToString(@"hh\:mm", CultureInfo.InvariantCulture),
            ClosesAt = (_days[i].Closes.SelectedTime ?? TimeSpan.FromHours(17)).ToString(@"hh\:mm", CultureInfo.InvariantCulture)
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
        var dependencyReport = _dependencies.Inspect(p.Id);
        if (!dependencyReport.ScanCompleted || dependencyReport.UnreadableExams.Count > 0)
        {
            _status.Text = BuildDependencyBlockMessage(p.Name, dependencyReport);
            return;
        }
        if (dependencyReport.HasDependencies)
        {
            _status.Text = BuildDependencyBlockMessage(p.Name, dependencyReport);
            return;
        }
        if (p.Published)
        {
            _status.Text = "This provider is still marked for public listing. Clear 'Publish this provider on the website', publish the updated catalogue, and then remove it. This prevents the public catalogue from retaining a provider that was deleted locally.";
            return;
        }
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

        var visible = _providers.Where(p => p.Enabled && p.Published).OrderBy(p => p.Name).ToList();
        var visibleIds = visible.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var provider in _providers.Where(p => p.Published && !visibleIds.Contains(p.Id)))
        {
            var report = _dependencies.Inspect(provider.Id);
            if (!report.CanSafelyChangeProvider)
            {
                _status.Text = BuildDependencyBlockMessage(provider.Name, report);
                return;
            }
        }
        if (!await ConfirmPublishAsync(visible)) return;

        var settings = _settingsStore.Load();
        _status.Text = "Publishing provider catalogue...";
        var result = await _catalog.PublishAsync(settings, _providers);
        _status.Text = result.Success ? result.Message : $"Publishing did not complete. {result.Message}";
        if (result.Success && _list.SelectedItem is ProviderProfile selected) UpdateProviderState(selected);
    }

    private async Task<bool> ConfirmPublishAsync(IReadOnlyList<ProviderProfile> providers)
    {
        var confirmed = false;
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        var summary = new StackPanel { Spacing = 6 };
        summary.Children.Add(new TextBlock
        {
            Text = providers.Count == 0
                ? "No providers are selected for public listing. Confirming will publish an empty catalogue and remove all providers from the website."
                : $"The following {providers.Count} enabled provider(s) will be included in the public website catalogue:",
            TextWrapping = TextWrapping.Wrap
        });

        foreach (var provider in providers)
        {
            var details = string.IsNullOrWhiteSpace(provider.Location)
                ? provider.Type
                : $"{provider.Type} · {provider.Location}";
            summary.Children.Add(new TextBlock
            {
                Text = $"• {provider.Name} — {details}",
                TextWrapping = TextWrapping.Wrap
            });
        }

        summary.Children.Add(new TextBlock
        {
            Text = "Disabled providers and drafts are excluded. Exams that reference a provider removed from the public catalogue will become unavailable to candidates until they are assigned to an available provider and republished, or removed by the site owner.",
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12
        });

        var dialog = new Window
        {
            Title = "Review provider publication",
            Width = 520,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Thickness(20),
                Spacing = 16,
                Children = { summary, buttons }
            }
        };

        var cancel = new Button { Content = "Go back" };
        var publish = new Button { Content = providers.Count == 0 ? "Unpublish all providers" : $"Publish {providers.Count} provider(s)" };
        cancel.Click += (_, _) => dialog.Close();
        publish.Click += (_, _) => { confirmed = true; dialog.Close(); };
        buttons.Children.Add(cancel);
        buttons.Children.Add(publish);

        await dialog.ShowDialog(OwnerWindow);
        return confirmed;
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
        await dialog.ShowDialog(OwnerWindow);
        return confirmed;
    }


    private async Task ScheduleProviderActionAsync()
    {
        if (_list.SelectedItem is not ProviderProfile provider)
        {
            _status.Text = "Select a provider first.";
            return;
        }
        if (!SaveProvider()) return;
        if (_scheduleDate.SelectedDate is not DateTimeOffset date || _scheduleTime.SelectedTime is not TimeSpan time)
        {
            _status.Text = "Choose both a schedule date and time.";
            return;
        }
        var zoneId = _scheduleTimeZone.Text?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(zoneId))
        {
            _status.Text = "Enter a valid time-zone ID."; return;
        }
        DateTimeOffset effectiveAt;
        try
        {
            var zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId);
            var local = DateTime.SpecifyKind(date.Date.Add(time), DateTimeKind.Unspecified);
            if (zone.IsInvalidTime(local))
            {
                _status.Text = "That local time does not exist because of a daylight-saving clock change. Choose another time."; return;
            }
            if (zone.IsAmbiguousTime(local))
            {
                _status.Text = "That local time occurs twice because of a daylight-saving clock change. Choose a time outside the repeated hour."; return;
            }
            effectiveAt = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, zone));
        }
        catch (TimeZoneNotFoundException) { _status.Text = "The time-zone ID was not recognised on this computer."; return; }
        catch (InvalidTimeZoneException) { _status.Text = "The selected time-zone information is invalid."; return; }

        var isUnpublish = string.Equals(_scheduleAction.SelectedItem?.ToString(), "Unpublish", StringComparison.Ordinal);
        if (isUnpublish)
        {
            var report = _dependencies.Inspect(provider.Id);
            if (!report.CanSafelyChangeProvider)
            {
                _status.Text = BuildDependencyBlockMessage(provider.Name, report);
                return;
            }
        }

        var settings = _settingsStore.Load();
        _status.Text = "Saving provider schedule to the private repository...";
        var result = isUnpublish
            ? await _scheduleService.ScheduleUnpublishAsync(settings, provider.Id, effectiveAt, zoneId)
            : await _scheduleService.SchedulePublishAsync(settings, provider, effectiveAt, zoneId);
        _status.Text = result.Success ? result.Message : $"Schedule was not saved. {result.Message}";
        if (result.Success) await RefreshSchedulesAsync();
    }

    private async Task RefreshSchedulesAsync()
    {
        try
        {
            var schedules = await _scheduleService.ListAsync(_settingsStore.Load());
            _scheduleList.ItemsSource = schedules.Select(x =>
                $"{x.EffectiveAtUtc:yyyy-MM-dd HH:mm} UTC · {x.Action} · {x.ProviderId} · {x.Status} · {x.Id}").ToList();
        }
        catch (Exception ex)
        {
            _scheduleList.ItemsSource = new[] { $"Could not load private schedules: {ex.Message}" };
        }
    }

    private async Task CancelSelectedScheduleAsync()
    {
        var selected = _scheduleList.SelectedItem?.ToString();
        var scheduleId = selected?.Split(" · ", StringSplitOptions.None).LastOrDefault();
        if (string.IsNullOrWhiteSpace(scheduleId) || scheduleId.StartsWith("Could not", StringComparison.Ordinal))
        {
            _status.Text = "Select a pending schedule to cancel."; return;
        }
        var result = await _scheduleService.CancelAsync(_settingsStore.Load(), scheduleId);
        _status.Text = result.Success ? result.Message : result.Message;
        await RefreshSchedulesAsync();
    }


    private static string BuildDependencyBlockMessage(string providerName, ProviderDependencyReport report)
    {
        var parts = new List<string> { $"Cannot unpublish or remove '{providerName}' yet." };
        if (report.HasDependencies)
            parts.Add($"These Creator exams still reference this provider: {string.Join(", ", report.DependentExams)}. Reassign those exams to another provider and save their OEF files first.");
        if (report.UnreadableExams.Count > 0)
            parts.Add($"The dependency check could not read these exam files: {string.Join(", ", report.UnreadableExams)}. Resolve access or file-format issues and try again.");
        if (!report.ScanCompleted)
            parts.Add("The Creator exam library could not be scanned. No provider changes were made.");
        return string.Join(" ", parts);
    }

    private void UpdateProviderState(ProviderProfile p)
    {
        var state = !p.Enabled ? "Disabled — visitors will not see this provider."
            : !p.Published ? "Draft — saved locally, not included in the public catalogue."
            : "Marked for publication — this provider appears publicly after the catalogue is published.";
        _providerState.Text = state;
    }

    private void ClearEditor()
    {
        _name.Text = _logoUrl.Text = _description.Text = _website.Text = _email.Text = _phone.Text = _location.Text = "";
        _delivery.SelectedIndex = 0; _enabled.IsChecked = true; _published.IsChecked = false;
        ValidateWebsite(showOptional: true); ValidateEmail(showOptional: true); ValidatePhone(showOptional: true); ValidateImageUrl(showOptional: true);
        foreach (var day in _days) { day.Enabled.IsChecked = false; day.Opens.SelectedTime = TimeSpan.FromHours(9); day.Closes.SelectedTime = TimeSpan.FromHours(17); }
    }
}