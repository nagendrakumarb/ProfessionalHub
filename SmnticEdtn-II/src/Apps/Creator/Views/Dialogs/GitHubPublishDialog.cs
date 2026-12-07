using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Animation;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using OpenExamSuite.Creator.Services;
using OpenExamSuite.Creator.Views;

namespace OpenExamSuite.Creator.Views.Dialogs;

/// <summary>Code-only dialog: edit the GitHub target, store the token with DPAPI, and publish the exam file.</summary>
public sealed class GitHubPublishDialog : Window
{
    private readonly GitHubSettingsStore _store;
    private readonly GitHubPublisher _publisher;
    private readonly string? _file;
    private readonly TextBox _owner = new();
    private readonly TextBox _repo = new();
    private readonly TextBox _branch = new();
    private readonly TextBox _path = new();
    private readonly TextBox _token = new() { PasswordChar = '•' };
    private readonly TextBox _googleClientId = new();
    private readonly CheckBox _showCorrectionOptions = new() { Content = "Show resume correction options panel" };
    private readonly CheckBox _showJobMatchImprovements = new() { Content = "Show job-match improvement suggestions panel" };
    private readonly TextBlock _status = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private readonly Border _statusToast = new() { IsVisible = false, CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 9), BorderThickness = new Thickness(1) };
    private readonly Button _publish = new() { Content = "Publish exam" };
    private readonly Button _clearCatalog = new() { Content = "Clear shared job snapshot" };
    private readonly ListBox _publishedList = new() { MaxHeight = 160 };
    private readonly Button _refreshPublished = new() { Content = "Refresh list" };
    private readonly Button _duplicatePublished = new() { Content = "Duplicate selected" };
    private readonly Button _removePublished = new() { Content = "Remove selected" };

    public GitHubPublishDialog(GitHubSettingsStore store, GitHubPublisher publisher, string? file)
    {
        _store = store; _publisher = publisher; _file = file;
        Title = string.IsNullOrWhiteSpace(file) ? "Website & sign-in settings" : "Publish exam to GitHub";
        Width = 900; Height = 760; MinWidth = 760; MinHeight = 620; CanResize = true;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var settings = store.Load();
        _owner.Text = settings.Owner; _repo.Text = settings.Repo; _branch.Text = settings.Branch;
        _path.Text = settings.Path; _token.Text = settings.Token;
        _googleClientId.Text = settings.GoogleClientId;
        _showCorrectionOptions.IsChecked = settings.ShowCorrectionOptionsPanel;
        _showJobMatchImprovements.IsChecked = settings.ShowJobMatchImprovementsPanel;

        var save = new Button { Content = "Save settings" };
        var close = new Button { Content = "Close" };
        var publishSignIn = new Button { Content = "Publish website settings" };
        _publish.IsVisible = !string.IsNullOrWhiteSpace(file);
        save.Click += (_, _) => SaveSettings();
        close.Click += (_, _) => Close();
        _publish.Click += async (_, _) => await PublishAsync();
        publishSignIn.Click += async (_, _) => await PublishSignInSettingsAsync();
        _clearCatalog.Click += async (_, _) => await ClearJobCatalogAsync();
        _refreshPublished.Click += async (_, _) => await RefreshPublishedAsync();
        _duplicatePublished.Click += async (_, _) => await DuplicatePublishedAsync();
        _removePublished.Click += async (_, _) => await RemovePublishedAsync();
        Opened += async (_, _) => { if (Read().IsComplete) await RefreshPublishedAsync(saveFirst: false); };

        var panel = new StackPanel { Margin = new Thickness(18), Spacing = 12 };
        var tabs = new TabControl { MinHeight = 500 };
        if (!string.IsNullOrWhiteSpace(file))
            panel.Children.Add(new TextBlock { Text = $"File: {Path.GetFileName(file)}", FontWeight = Avalonia.Media.FontWeight.SemiBold });
        panel.Children.Add(new TextBlock
        {
            Text = "Configure the GitHub destination and the public Google sign-in client ID. Settings are saved on this Windows account; use the publish buttons to send the related changes to GitHub.",
            Opacity = 0.8,
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        });
        _status.FontWeight = FontWeight.SemiBold;
        _statusToast.Transitions = new Transitions
        {
            new DoubleTransition { Property = Visual.OpacityProperty, Duration = TimeSpan.FromMilliseconds(300) }
        };
        var dismissStatus = new Button { Content = "×", Padding = new Thickness(6, 0), MinWidth = 28, MinHeight = 28, Background = Brushes.Transparent, BorderThickness = new Thickness(0) };
        dismissStatus.Click += async (_, _) => await HideStatusToastAsync();
        var statusRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
        statusRow.Children.Add(_status);
        Grid.SetColumn(dismissStatus, 1);
        statusRow.Children.Add(dismissStatus);
        _statusToast.Child = statusRow;
        panel.Children.Add(_statusToast);
        panel.Children.Add(tabs);
        var repositorySection = CreateSection("GitHub repository", "Where this website's shared files and exams are stored.");
        var repositoryFields = (Panel)repositorySection.Child!;
        AddField(repositoryFields, "Owner (user or organisation)", _owner, "The GitHub account or organisation that owns the repository.");
        AddField(repositoryFields, "Repository", _repo, "The repository name only, without the owner or a URL.");
        AddField(repositoryFields, "Branch", _branch, "The branch used by the deployed WebApp. Usually main; the deployment workflow must watch this branch.");
        AddField(repositoryFields, "Repository folder served as /exams (default: src/Apps/WebApp/wwwroot/exams)", _path, "Repository-relative folder where the website serves exam files. Keep the default for this project unless the WebApp hosting layout changed.");
        AddField(repositoryFields, "Fine-grained token (Contents: read & write for this repository)", _token, "Create a fine-grained GitHub token limited to this repository and grant Contents read/write. The token is stored encrypted for your Windows account.");
        tabs.Items.Add(new TabItem { Header = "GitHub", Content = repositorySection });

        var signInSection = CreateSection("Website Google sign-in", "Enter the public Google web client ID. Do not enter a client secret.");
        var signInFields = (Panel)signInSection.Child!;
        AddField(signInFields, "Google OAuth web client ID", _googleClientId, "Paste the Client ID ending in .apps.googleusercontent.com from Google Cloud Console → Google Auth Platform → Clients. Add https://professionalhub.co.in as an authorized JavaScript origin (and localhost origin for local testing). This is a public ID; do not enter a secret.");
        signInFields.Children.Add(new TextBlock { Text = "Publishing website settings updates the shared Google sign-in ID and the resume-tool panel choices in the deployed WebApp; it does not publish an exam.", Opacity = 0.75, TextWrapping = Avalonia.Media.TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) });
        signInFields.Children.Add(new TextBlock { Text = "Website resume experience", FontSize = 15, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 8, 0, 0) });
        signInFields.Children.Add(_showCorrectionOptions);
        signInFields.Children.Add(_showJobMatchImprovements);
        signInFields.Children.Add(new TextBlock { Text = "These site-wide options default to off. Select what candidates see, save, then publish sign-in setup to deploy the shared settings.", Opacity = 0.75, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
        tabs.Items.Add(new TabItem { Header = "Website & sign-in", Content = signInSection });

        var examsSection = CreateSection("Published exams", "Administrator-only. Candidates can only take exams; duplicating and removing happens here and reaches the website after deployment.");
        var examFields = (Panel)examsSection.Child!;
        examFields.Children.Add(_publishedList);
        examFields.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8,
            Children = { _refreshPublished, _duplicatePublished, _removePublished }
        });
        tabs.Items.Add(new TabItem { Header = "Published exams", Content = examsSection });

        var snapshotSection = CreateSection("Shared job snapshot", "Remove the optional packaged job snapshot for all website visitors. Live job sources remain available.");
        var snapshotFields = (Panel)snapshotSection.Child!;
        _clearCatalog.HorizontalAlignment = HorizontalAlignment.Left;
        snapshotFields.Children.Add(_clearCatalog);
        tabs.Items.Add(new TabItem { Header = "Shared data", Content = snapshotSection });

        var signingSection = CreateSection("Configuration signing", "Create and protect the owner key, export the public verification key, and sign the website appsettings.json file.");
        signingSection.Child = new ConfigurationSigningView();
        tabs.Items.Add(new TabItem { Header = "Configuration signing", Content = signingSection });
        // Keep related actions in two deliberate, right-aligned rows. A free
        // wrapping panel can leave the final Close button stranded on the left.
        panel.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Children = { save, publishSignIn }
        });
        panel.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Children = { _publish, close }
        });
        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    private static Border CreateSection(string title, string description)
    {
        var content = new StackPanel { Spacing = 7 };
        content.Children.Add(new TextBlock { Text = title, FontSize = 16, FontWeight = FontWeight.SemiBold });
        content.Children.Add(new TextBlock { Text = description, Opacity = 0.75, TextWrapping = Avalonia.Media.TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 3) });
        return new Border
        {
            BorderBrush = new SolidColorBrush(Color.Parse("#B8C2CC")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14),
            Child = content
        };
    }

    private void AddField(Panel panel, string label, TextBox box, string help)
    {
        var labelRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        labelRow.Children.Add(new TextBlock { Text = label });
        var helpIcon = new Button { Content = "ⓘ", Padding = new Thickness(3, 0), MinWidth = 24, MinHeight = 22 };
        helpIcon.Click += async (_, _) => await ShowHelpAsync(label, help);
        labelRow.Children.Add(helpIcon);
        panel.Children.Add(labelRow);
        panel.Children.Add(box);
    }

    private async Task ShowHelpAsync(string title, string help)
    {
        var dialog = new Window
        {
            Title = $"Help: {title}", Width = 440, SizeToContent = SizeToContent.Height,
            CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Thickness(20), Spacing = 16,
                Children =
                {
                    new TextBlock { Text = help, TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                    new Button { Content = "Close", HorizontalAlignment = HorizontalAlignment.Right }
                }
            }
        };
        if (dialog.Content is StackPanel content && content.Children[1] is Button close)
            close.Click += (_, _) => dialog.Close();
        await dialog.ShowDialog(this);
    }

    private GitHubPublishSettings Read() => new()
    {
        Owner = _owner.Text?.Trim() ?? "", Repo = _repo.Text?.Trim() ?? "", Branch = _branch.Text?.Trim() ?? "",
        Path = _path.Text?.Trim() ?? "", Token = _token.Text?.Trim() ?? "",
        GoogleClientId = _googleClientId.Text?.Trim() ?? "",
        ShowCorrectionOptionsPanel = _showCorrectionOptions.IsChecked == true,
        ShowJobMatchImprovementsPanel = _showJobMatchImprovements.IsChecked == true
    };

    private bool SaveSettings()
    {
        try { _store.Save(Read()); SetStatus("Settings saved."); return true; }
        catch (Exception ex) { SetStatus($"Could not save settings: {ex.Message}", warning: true); return false; }
    }

    private async Task PublishAsync()
    {
        if (!SaveSettings()) return;
        _publish.IsEnabled = false;
        SetStatus("Publishing...", info: true, autoDismiss: false);
        try
        {
            if (string.IsNullOrWhiteSpace(_file)) return;
            var result = await _publisher.PublishExamAsync(Read(), _file);
            SetStatus(result.Message + (result.Url is null ? "" : $"\n{result.Url}"), warning: !result.Success);
        }
        finally { _publish.IsEnabled = true; }
    }

    private async Task PublishSignInSettingsAsync()
    {
        if (!SaveSettings()) return;
        _publish.IsEnabled = false;
        SetStatus("Publishing shared sign-in settings...", info: true, autoDismiss: false);
        try
        {
            var result = await _publisher.PublishSignInSettingsAsync(Read());
            SetStatus(result.Message + (result.Url is null ? "" : $"\n{result.Url}"), warning: !result.Success);
        }
        finally { _publish.IsEnabled = true; }
    }

    private string? SelectedPublished => _publishedList.SelectedItem as string;

    private void SetExamButtons(bool enabled) =>
        _refreshPublished.IsEnabled = _duplicatePublished.IsEnabled = _removePublished.IsEnabled = enabled;

    private async Task RefreshPublishedAsync(bool saveFirst = true)
    {
        if (saveFirst && !SaveSettings()) return;
        SetExamButtons(false);
        SetStatus("Reading the published exam list…", info: true, autoDismiss: false);
        try
        {
            var result = await _publisher.ListPublishedExamsAsync(Read());
            _publishedList.ItemsSource = result.Exams.ToList();
            SetStatus(result.Message, warning: !result.Success);
        }
        finally { SetExamButtons(true); }
    }

    private async Task DuplicatePublishedAsync()
    {
        var name = SelectedPublished;
        if (name is null) { SetStatus("Select a published exam first.", warning: true); return; }
        if (!SaveSettings()) return;
        SetExamButtons(false);
        SetStatus($"Duplicating {name}…", info: true, autoDismiss: false);
        try
        {
            var result = await _publisher.DuplicatePublishedExamAsync(Read(), name);
            SetStatus(result.Message, warning: !result.Success);
        }
        finally { SetExamButtons(true); }
        await RefreshPublishedAsync();
    }

    private async Task RemovePublishedAsync()
    {
        var name = SelectedPublished;
        if (name is null) { SetStatus("Select a published exam first.", warning: true); return; }
        if (!await ConfirmAsync("Remove published exam", $"Remove '{name}' from the website for every candidate? Their saved results are kept.", "Remove for everyone")) return;
        if (!SaveSettings()) return;
        SetExamButtons(false);
        SetStatus($"Removing {name}…", info: true, autoDismiss: false);
        try
        {
            var result = await _publisher.RemovePublishedExamAsync(Read(), name);
            SetStatus(result.Message, warning: !result.Success);
        }
        finally { SetExamButtons(true); }
        await RefreshPublishedAsync();
    }

    private async Task<bool> ConfirmAsync(string title, string message, string confirmText)
    {
        var confirmed = false;
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        var dialog = new Window
        {
            Title = title, Width = 440, SizeToContent = SizeToContent.Height,
            CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Thickness(20), Spacing = 16,
                Children = { new TextBlock { Text = message, TextWrapping = Avalonia.Media.TextWrapping.Wrap }, buttons }
            }
        };
        var cancel = new Button { Content = "Cancel" };
        var ok = new Button { Content = confirmText };
        cancel.Click += (_, _) => dialog.Close();
        ok.Click += (_, _) => { confirmed = true; dialog.Close(); };
        buttons.Children.Add(cancel);
        buttons.Children.Add(ok);
        await dialog.ShowDialog(this);
        return confirmed;
    }

    private async Task ClearJobCatalogAsync()
    {
        if (!await ConfirmCatalogClearAsync()) return;
        if (!SaveSettings()) return;
        _clearCatalog.IsEnabled = false;
        SetStatus("Removing the shared snapshot…", info: true, autoDismiss: false);
        try
        {
            var result = await _publisher.ClearSharedJobCatalogAsync(Read());
            SetStatus(result.Message, warning: !result.Success);
        }
        finally { _clearCatalog.IsEnabled = true; }
    }

    private async void SetStatus(string message, bool warning = false, bool info = false, bool autoDismiss = true)
    {
        _status.Text = message;
        var background = info ? "#DBEAFE" : warning ? "#FEF3C7" : "#DCFCE7";
        var foreground = info ? "#1D4ED8" : warning ? "#854D0E" : "#166534";
        var border = info ? "#93C5FD" : warning ? "#FCD34D" : "#86EFAC";
        _statusToast.Background = new SolidColorBrush(Color.Parse(background));
        _statusToast.BorderBrush = new SolidColorBrush(Color.Parse(border));
        _status.Foreground = new SolidColorBrush(Color.Parse(foreground));
        _statusToast.Opacity = 1;
        _statusToast.IsVisible = true;
        if (!autoDismiss) return;
        await Task.Delay(TimeSpan.FromSeconds(5));
        await HideStatusToastAsync(message);
    }

    private async Task HideStatusToastAsync(string? onlyIfMessage = null)
    {
        if (onlyIfMessage is not null && _status.Text != onlyIfMessage) return;
        _statusToast.Opacity = 0;
        await Task.Delay(300);
        Dispatcher.UIThread.Post(() =>
        {
            if (onlyIfMessage is null || _status.Text == onlyIfMessage)
                _statusToast.IsVisible = false;
        });
    }

    private async Task<bool> ConfirmCatalogClearAsync()
    {
        var confirmed = false;
        var dialog = new Window
        {
            Title = "Clear shared job snapshot", Width = 440, SizeToContent = SizeToContent.Height,
            CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Thickness(20), Spacing = 16,
                Children =
                {
                    new TextBlock
                    {
                        Text = "This removes the cached job snapshot for every website visitor after deployment. Live job sources remain available. Continue?",
                        TextWrapping = Avalonia.Media.TextWrapping.Wrap
                    },
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right }
                }
            }
        };
        var buttons = (StackPanel)((StackPanel)dialog.Content!).Children[1]!;
        var cancel = new Button { Content = "Cancel" };
        var clear = new Button { Content = "Clear for everyone" };
        cancel.Click += (_, _) => dialog.Close();
        clear.Click += (_, _) => { confirmed = true; dialog.Close(); };
        buttons.Children.Add(cancel);
        buttons.Children.Add(clear);
        await dialog.ShowDialog(this);
        return confirmed;
    }
}
