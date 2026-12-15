using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.Controls.Primitives;
using Avalonia.Animation;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using OpenExamSuite.Creator.Services;
using OpenExamSuite.Creator.Views;

namespace OpenExamSuite.Creator.Views.Dialogs;

/// <summary>Guided provider-neutral deployment and website settings dialog; legacy class name retained for compatibility.</summary>
public sealed class GitHubPublishDialog : Window
{
    private readonly GitHubSettingsStore _store;
    private readonly GitHubPublisher _publisher;
    private readonly GitHubRepositoryCatalog _repositoryCatalog = new();
    private IReadOnlyList<GitHubRepositoryOption> _repositoryOptions = [];
    private string _savedRepositoryFullName = "";
    private bool _settingRepositorySelection;
    private readonly DeploymentProviderFactory _providerFactory = new();
    private readonly DeploymentHistoryStore _historyStore = new();
    private readonly ListBox _deploymentHistoryList = new() { MaxHeight = 430 };
    private readonly string? _file;
    private string? _verifiedTargetFingerprint;
    private readonly ComboBox _deploymentProvider = new() { ItemsSource = new[] { "GitHub", "Azure DevOps" }, SelectedIndex = 0 };
    private readonly TextBox _azureOrganization = new();
    private readonly TextBox _azureProject = new();
    private readonly TextBox _azureRepository = new();
    private readonly TextBox _owner = new();
    private readonly ComboBox _repo = new() { MinWidth = 320 };
    private readonly ComboBox _branch = new() { MinWidth = 260 };
    private readonly TextBox _azureBranch = new();
    private readonly TextBox _path = new();
    private readonly TextBox _token = new() { PasswordChar = '•' };
    private readonly TextBox _azureToken = new() { PasswordChar = '•' };
    private readonly TextBox _googleClientId = new();
    private readonly CheckBox _showCorrectionOptions = new() { Content = "Show resume correction options panel" };
    private readonly CheckBox _showJobMatchImprovements = new() { Content = "Show job-match improvement suggestions panel" };
    private readonly CheckBox _adsEnabled = new() { Content = "Enable advertising for website visitors" };
    private readonly CheckBox _adsApproved = new() { Content = "Google AdSense has approved this site" };
    private readonly CheckBox _adsVerification = new() { Content = "Enable site verification mode (no ad placements)" };
    private readonly TextBox _adsPublisher = new();
    private readonly TextBox _adsDashboard = new();
    private readonly TextBox _adsLearning = new();
    private readonly TextBox _adsPractice = new();
    private readonly TextBlock _status = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private readonly Border _statusToast = new() { IsVisible = false, CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 9), BorderThickness = new Thickness(1) };
    private readonly Button _publish = new() { Content = "Publish exam" };
    private readonly Button _clearCatalog = new() { Content = "Clear shared job snapshot" };
    private readonly ListBox _publishedList = new() { MaxHeight = 160 };
    private readonly Button _refreshPublished = new() { Content = "Refresh list" };
    private readonly Button _duplicatePublished = new() { Content = "Duplicate selected" };
    private readonly Button _removePublished = new() { Content = "Remove selected" };

    public GitHubPublishDialog(GitHubSettingsStore store, GitHubPublisher publisher, string? file, string? selectedTab = null)
    {
        _store = store; _publisher = publisher; _file = file;
        Title = string.IsNullOrWhiteSpace(file) ? "Website & sign-in settings" : "Publish exam to GitHub";
        Width = 780; Height = 650; MinWidth = 680; MinHeight = 520; CanResize = true;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var settings = store.Load();
        _deploymentProvider.SelectedItem = string.Equals(settings.DeploymentProvider, "AzureDevOps", StringComparison.OrdinalIgnoreCase) ? "Azure DevOps" : "GitHub";
        _azureOrganization.Text = settings.AzureOrganization; _azureProject.Text = settings.AzureProject; _azureRepository.Text = settings.AzureRepository;
        _owner.Text = settings.Owner; _azureBranch.Text = settings.Branch;
        _savedRepositoryFullName = string.IsNullOrWhiteSpace(settings.Owner) || string.IsNullOrWhiteSpace(settings.Repo) ? "" : $"{settings.Owner}/{settings.Repo}";
        _owner.IsReadOnly = true;
        _path.Text = settings.Path; _token.Text = settings.Token; _azureToken.Text = settings.Token;
        _googleClientId.Text = settings.GoogleClientId;
        _showCorrectionOptions.IsChecked = settings.ShowCorrectionOptionsPanel;
        _showJobMatchImprovements.IsChecked = settings.ShowJobMatchImprovementsPanel;
        _adsEnabled.IsChecked = settings.AdvertisingEnabled;
        _adsApproved.IsChecked = settings.AdvertisingSiteApproved;
        _adsVerification.IsChecked = settings.AdvertisingVerificationMode;
        _adsPublisher.Text = settings.AdvertisingPublisherId;
        _adsDashboard.Text = settings.AdvertisingDashboardSlot;
        _adsLearning.Text = settings.AdvertisingLearningSlot;
        _adsPractice.Text = settings.AdvertisingPracticeSlot;
        foreach (var field in new[] { _owner, _path, _token, _azureToken, _azureOrganization, _azureProject, _azureRepository, _azureBranch })
            field.TextChanged += (_, _) => _verifiedTargetFingerprint = null;
        _repo.SelectionChanged += async (_, _) => { if (!_settingRepositorySelection) await OnGitHubRepositorySelectedAsync(); };
        _branch.SelectionChanged += (_, _) => _verifiedTargetFingerprint = null;

        var save = new Button { Content = "Save settings" };
        var disconnect = new Button { Content = "Disconnect & clear saved token" };
        Action? refreshProvisioningStatus = null;
        var testConnection = new Button { Content = "Connect & load repositories" };
        var close = new Button { Content = "Close" };
        var publishSignIn = new Button { Content = "Publish website settings" };
        var publishAdvertising = new Button { Content = "Publish signed advertising settings" };
        _publish.IsVisible = !string.IsNullOrWhiteSpace(file);
        save.Click += (_, _) => SaveSettings();
        disconnect.Click += async (_, _) => await DisconnectProviderAsync();
        testConnection.Click += async (_, _) =>
        {
            testConnection.IsEnabled = false;
            _verifiedTargetFingerprint = null;
            // Persist the entered credentials and repository choices before the network check.
            // Previously, closing this dialog after Connect (without a separate Save click)
            // discarded the token, even when repository discovery succeeded.
            try
            {
                _store.Save(Read());
            }
            catch (Exception ex)
            {
                SetStatus($"Could not securely save provider settings: {ex.Message}", warning: true);
                testConnection.IsEnabled = true;
                return;
            }
            try
            {
                if (!string.Equals(_deploymentProvider.SelectedItem?.ToString(), "Azure DevOps", StringComparison.OrdinalIgnoreCase))
                {
                    SetStatus("Connecting to GitHub and loading repositories available to this token…", info: true, autoDismiss: false);
                    _repositoryOptions = await _repositoryCatalog.ListRepositoriesAsync(_token.Text ?? "");
                    _repo.ItemsSource = _repositoryOptions.Select(x => x.FullName).ToList();
                    var selected = _repositoryOptions.FirstOrDefault(x => string.Equals(x.FullName, _savedRepositoryFullName, StringComparison.OrdinalIgnoreCase));
                    _settingRepositorySelection = true;
                    if (selected is not null) _repo.SelectedItem = selected.FullName;
                    else
                    {
                        _repo.SelectedItem = null;
                        _branch.ItemsSource = Array.Empty<string>();
                        _branch.SelectedItem = null;
                    }
                    _settingRepositorySelection = false;

                    if (_repo.SelectedItem is string)
                    {
                        await OnGitHubRepositorySelectedAsync();
                        var selectedSettings = Read();
                        if (selectedSettings.IsComplete)
                        {
                            var result = await _publisher.TestConnectionAsync(selectedSettings);
                            _verifiedTargetFingerprint = result.Success ? GetTargetFingerprint(selectedSettings) : null;
                            SetStatus(result.Message + Environment.NewLine + $"Loaded {_repositoryOptions.Count} repositories and the selected repository's branches.", warning: !result.Success);
                        }
                        else SetStatus($"Connected to GitHub. Loaded {_repositoryOptions.Count} repositories. Select a repository and branch to finish setup.");
                    }
                    else SetStatus($"Connected to GitHub. Loaded {_repositoryOptions.Count} repositories. Select the website repository from the list.");
                }
                else
                {
                    SetStatus("Checking Azure DevOps repository and branch access…", info: true, autoDismiss: false);
                    var settingsToTest = Read();
                    var result = await _providerFactory.Create(settingsToTest).TestConnectionAsync(settingsToTest);
                    _verifiedTargetFingerprint = result.Success ? GetTargetFingerprint(settingsToTest) : null;
                    SetStatus(result.Message + (result.Url is null ? "" : Environment.NewLine + result.Url), warning: !result.Success || result.IsPartial);
                }

                // Save again after repository/branch discovery, so the final selections
                // survive closing the settings window.
                _store.Save(Read());
            }
            catch (OperationCanceledException)
            {
                SetStatus("The connection check was cancelled. No publishing action was performed.", warning: true);
            }
            catch (Exception ex)
            {
                _verifiedTargetFingerprint = null;
                SetStatus($"Could not connect or load repository details: {ex.Message}", warning: true);
            }
            finally { refreshProvisioningStatus?.Invoke(); testConnection.IsEnabled = true; }
        };
        close.Click += (_, _) => Close();
        // Always persist the editable draft when the settings window is closed,
        // including the title-bar close button. This is intentionally independent
        // of connection verification: partial setup must survive between sessions.
        Closed += (_, _) =>
        {
            try { _store.Save(Read()); }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError($"Creator website settings could not be saved on close: {ex}");
            }
        };
        _publish.Click += async (_, _) => await PublishAsync();
        publishSignIn.Click += async (_, _) => await PublishSignInSettingsAsync();
        publishAdvertising.Click += async (_, _) => await PublishAdvertisingSettingsAsync();
        _clearCatalog.Click += async (_, _) => await ClearJobCatalogAsync();
        Opened += (_, _) => RefreshDeploymentHistory();
        _refreshPublished.Click += async (_, _) => await RefreshPublishedAsync();
        _duplicatePublished.Click += async (_, _) => await DuplicatePublishedAsync();
        _removePublished.Click += async (_, _) => await RemovePublishedAsync();
        Opened += async (_, _) => { if (Read().IsComplete && string.Equals(Read().DeploymentProvider, "GitHub", StringComparison.OrdinalIgnoreCase)) await RefreshPublishedAsync(saveFirst: false); };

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

        // One horizontal tab strip owns every settings area. Each tab scrolls
        // independently; the window itself never becomes a long vertical form.
        var tabs = new TabControl { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
        var requestedTab = selectedTab;
        var repositorySection = CreateSection("Deployment target", "Choose where Creator publishes exam files. GitHub continues to support the full website publishing workflow. Azure DevOps currently supports exam file publishing.");
        var repositoryFields = (Panel)repositorySection.Child!;
        if (!string.IsNullOrWhiteSpace(file))
            repositoryFields.Children.Add(new TextBlock { Text = $"File to publish: {Path.GetFileName(file)}", FontWeight = FontWeight.SemiBold });
        AddField(repositoryFields, "Deployment provider", _deploymentProvider, "Choose GitHub or Azure DevOps (Azure Repos).");
        var githubTargetFields = new StackPanel { Spacing = 8 };
        var githubConnectGuide = new TextBlock
        {
            Text = "Step 1 — Enter your GitHub access token below. Step 2 — Select “Connect & load repositories”. Step 3 — Choose your website repository; Creator will automatically load its branches. You do not need to type the owner, repository or branch.",
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 8)
        };
        githubTargetFields.Children.Add(githubConnectGuide);
        AddField(githubTargetFields, "1. GitHub access token", _token, "Paste the fine-grained token you create in GitHub. Creator uses it to read your accessible repositories and branches and to publish website files.");
        var tokenHelp = new Border
        {
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12),
            Margin = new Thickness(0, 2, 0, 8),
            Child = new StackPanel
            {
                Spacing = 7,
                Children =
                {
                    new TextBlock { Text = "Create your GitHub token — follow these exact steps", FontSize = 16, FontWeight = FontWeight.Bold },
                    new TextBlock { Text = "A token is a password-like key that lets Creator connect to GitHub. Create a fine-grained token (not a classic token). You only need to do this once, unless the token expires or is revoked.", TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                    new TextBlock { Text = "STEP 1 — Open the correct GitHub page", FontWeight = FontWeight.SemiBold },
                    new TextBlock { Text = "Click the “Open GitHub — create fine-grained token” button below this guide. GitHub opens in your browser. If asked, sign in to the GitHub account that can access the website repository.", TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                    new TextBlock { Text = "If you need to find the page yourself: GitHub profile picture (top-right) → Settings → Developer settings (near the bottom of the left menu) → Personal access tokens → Fine-grained tokens → Generate new token.", TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                    new TextBlock { Text = "STEP 2 — Complete the token details", FontWeight = FontWeight.SemiBold },
                    new TextBlock { Text = "• Token name: ProfessionalHub Website Publisher\n• Description: Allow Creator to publish website files\n• Expiration: choose 90 days (or the period allowed by your organisation). You can create a replacement token when it expires.", TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                    new TextBlock { Text = "STEP 3 — Choose who owns the repository", FontWeight = FontWeight.SemiBold },
                    new TextBlock { Text = "Find “Resource owner”. Open its dropdown and select the GitHub personal account or organisation that owns the website repository. For a repository under your own GitHub profile, select your personal account. Do not select a different account.", TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                    new TextBlock { Text = "STEP 4 — Allow access to only the website repository", FontWeight = FontWeight.SemiBold },
                    new TextBlock { Text = "Under “Repository access”, select “Only select repositories”. A repository picker appears. Open it and tick the exact website repository you intend to select later in Creator. Do not choose “All repositories”.", TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                    new TextBlock { Text = "STEP 5 — Give the one required permission", FontWeight = FontWeight.SemiBold },
                    new TextBlock { Text = "Scroll to “Repository permissions” and click “Add permissions” if the permission list is not already open. Find “Contents” and set its dropdown to “Read and write”. This is required so Creator can list and publish files. “Metadata: Read-only” is added automatically by GitHub. Leave every other permission unchanged / not set. You do not need Account permissions or Organization permissions for this setup.", TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                    new TextBlock { Text = "STEP 6 — Generate and copy the token", FontWeight = FontWeight.SemiBold },
                    new TextBlock { Text = "Scroll to the bottom and click “Generate token”. If GitHub shows a review/confirmation page, check the repository and Contents permission, then confirm “Generate token”. GitHub displays the new token (it normally starts with github_pat_). Click its Copy button immediately. GitHub will not show the full value again.", TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                    new TextBlock { Text = "STEP 7 — Return to Creator and connect", FontWeight = FontWeight.SemiBold },
                    new TextBlock { Text = "Come back to this Creator window. Paste the copied value into the “GitHub access token” box above. Click “Connect & load repositories”. Wait for the repository list to load, choose your website repository, and then choose its branch. Creator fills the owner and branch list for you. Finally click “Save settings”.", TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                    new TextBlock { Text = "If you cannot see your repository: check that you selected the correct Resource owner and included the repository in Step 4. If it belongs to an organisation, that organisation may need to approve the token before it can access the repository.", TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                    new TextBlock { Text = "Security: treat this token like your GitHub password. Do not send it to anyone, include it in screenshots, or paste it into chat. If it is exposed, revoke it in GitHub and create a new one.", TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontWeight = FontWeight.SemiBold }
                }
            }
        };
        tokenHelp.BorderBrush = new SolidColorBrush(Color.Parse("#64748B"));
        // Keep the lengthy one-time token walkthrough out of the normal setup flow.
        // Users see the token field and Connect action first, and expand help only if needed.
        githubTargetFields.Children.Add(new Expander
        {
            Header = "Need help creating a GitHub token? (one-time setup)",
            IsExpanded = false,
            Content = tokenHelp,
            Margin = new Thickness(0, 2, 0, 4)
        });
        var openTokenSetup = new Button { Content = "Open GitHub — create fine-grained token" };
        openTokenSetup.Click += async (_, _) =>
        {
            try
            {
                var tokenUrl = new Uri("https://github.com/settings/personal-access-tokens/new?name=ProfessionalHub%20Website%20Publisher&description=Publish%20website%20files%20from%20Creator&contents=write");
                var launcher = TopLevel.GetTopLevel(this)?.Launcher;
                if (launcher is null) SetStatus("Could not open a browser. Visit GitHub Settings → Developer settings → Personal access tokens → Fine-grained tokens.", warning: true);
                else await launcher.LaunchUriAsync(tokenUrl);
            }
            catch (Exception ex) { SetStatus($"Could not open GitHub token setup: {ex.Message}", warning: true); }
        };
        githubTargetFields.Children.Add(openTokenSetup);
        var connectRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Left };
        connectRow.Children.Add(testConnection);
        githubTargetFields.Children.Add(connectRow);
        AddField(githubTargetFields, "2. Website repository", _repo, "Choose the repository after connecting. The list contains repositories available to the supplied token.");
        AddField(githubTargetFields, "3. Branch", _branch, "Loaded automatically after selecting a repository. The default branch is selected unless a saved branch is available.");
        AddField(githubTargetFields, "Repository owner (automatic)", _owner, "Filled automatically from the selected repository. No manual entry is required.");
        repositoryFields.Children.Add(githubTargetFields);

        var azureTargetFields = new StackPanel { Spacing = 8 };
        AddField(azureTargetFields, "Azure DevOps organization", _azureOrganization, "Organization name only, e.g. contoso.");
        AddField(azureTargetFields, "Azure DevOps project", _azureProject, "The Azure DevOps project that contains the Azure Repos Git repository.");
        AddField(azureTargetFields, "Azure Repos repository", _azureRepository, "The Git repository name inside the selected project.");
        AddField(azureTargetFields, "Azure Repos branch", _azureBranch, "Enter the branch name in the selected Azure Repos repository.");
        AddField(azureTargetFields, "Azure DevOps Personal Access Token", _azureToken, "Enter a PAT with Code (Read & write) scope. It is protected in your user profile.");
        repositoryFields.Children.Add(azureTargetFields);
        var providerGuide = new TextBlock
        {
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 10),
            Text = "Choose a task below. For a first-time deployment, start with the provider connection. Creator checks that it can read the selected repository and branch; this check does not prove write access. The first publish is the write-permission check, and Creator will show a review before it changes repository files."
        };
        void RefreshDeploymentTargetFields()
        {
            var azureSelected = string.Equals(_deploymentProvider.SelectedItem?.ToString(), "Azure DevOps", StringComparison.OrdinalIgnoreCase);
            githubTargetFields.IsVisible = !azureSelected;
            azureTargetFields.IsVisible = azureSelected;
            providerGuide.Text = azureSelected
                ? "Azure DevOps setup: use your organization name, project, Azure Repos repository, branch and repository folder. Create a Personal Access Token with Code (Read & write) scope and a short practical expiry. Test connection checks repository and branch read access only; the first publish is the write-permission check. Azure DevOps currently publishes exam files only; configure a separate website pipeline to deploy them."
                : "GitHub setup: first enter your access token and connect. Creator then fills the repository and branch dropdowns for you. Select the website repository and branch, then confirm the website exam folder. You do not need to type the owner, repository or branch. Use a fine-grained token with Contents read/write permission.";
        }
        void RefreshProviderCapabilities()
        {
            var capabilities = _providerFactory.Create(Read()).Capabilities;
            publishSignIn.IsEnabled = capabilities.WebsiteSettings;
            publishAdvertising.IsEnabled = capabilities.AdvertisingSettings;
            _refreshPublished.IsEnabled = capabilities.PublishedExamManagement;
            _duplicatePublished.IsEnabled = capabilities.PublishedExamManagement;
            _removePublished.IsEnabled = capabilities.PublishedExamManagement;
            _clearCatalog.IsEnabled = capabilities.SharedWebsiteData;
            _publishedList.IsEnabled = capabilities.PublishedExamManagement;

            var unsupported = new List<string>();
            if (!capabilities.WebsiteSettings) unsupported.Add("website sign-in");
            if (!capabilities.AdvertisingSettings) unsupported.Add("advertising settings");
            if (!capabilities.PublishedExamManagement) unsupported.Add("published-exam management");
            if (!capabilities.SharedWebsiteData) unsupported.Add("shared website data");
            if (unsupported.Count > 0)
                SetStatus($"{_providerFactory.Create(Read()).ProviderId} does not currently provide: {string.Join(", ", unsupported)}. These options remain available when you select a provider that supports them.", warning: true);
        }
        _deploymentProvider.SelectionChanged += (_, _) =>
        {
            _verifiedTargetFingerprint = null;
            RefreshDeploymentTargetFields();
            RefreshProviderCapabilities();
            refreshProvisioningStatus?.Invoke();
        };
        RefreshDeploymentTargetFields();
        RefreshProviderCapabilities();
        AddField(repositoryFields, "Website exam folder", _path, "Repository-relative folder where the website serves exam files (normally /exams).");
        repositoryFields.Children.Add(new TextBlock { Text = "Azure DevOps currently supports exam file publishing only. Website sign-in, AdSense configuration and published-exam management require GitHub.", TextWrapping = Avalonia.Media.TextWrapping.Wrap, Opacity = 0.75, Margin = new Thickness(0, 6, 0, 0) });
        var githubActions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        githubActions.Children.Add(save);
        githubActions.Children.Add(disconnect);
        if (!string.IsNullOrWhiteSpace(file)) githubActions.Children.Add(_publish);
        repositoryFields.Children.Add(githubActions);
        TabControl? webSettingsTabs = null;
        var provisioningSection = CreateSection("Website provisioning", "Choose what you want to do. Creator will take you directly to the existing settings and publishing action; your saved configuration and signing controls remain unchanged.");
        var provisioningFields = (Panel)provisioningSection.Child!;
        var provisioningChoice = new StackPanel { Spacing = 9 };
        provisioningFields.Children.Add(providerGuide);
        var choices = new[]
        {
            ("Configure deployment provider", "Required first: choose GitHub or Azure DevOps, then set the repository, branch, exam folder and access token.", 1, -1),
            ("Configure website sign-in", "Set the public Google OAuth client ID and choose the visitor resume experience.", 3, 0),
            ("Configure advertising", "Optional: keep ads OFF until AdSense approval, publisher ID, placements and consent requirements are ready.", 3, 1),
            ("Review exam publishing setup", "Check the repository destination. The Publish exam action is available when Creator is opened with an exam selected.", 1, -1),
            ("Manage published exams", "Refresh, duplicate or remove exams available to candidates.", 4, -1),
            ("Manage shared website data", "Clear the optional shared job snapshot. This does not remove candidate records.", 5, -1),
            ("Manage owner signing key", "Create or protect the owner key. Keep the private key in your protected user profile.", 6, -1),
            ("Sign website configuration", "Publish a signed configuration after reviewing the website settings.", 7, -1)
        };
        var selectedProvisioningTab = 1;
        var selectedWebSettingsTab = 0;
        foreach (var choice in choices)
        {
            var radio = new RadioButton
            {
                GroupName = "WebsiteProvisioningAction",
                Content = new StackPanel
                {
                    Spacing = 2,
                    Children =
                    {
                        new TextBlock { Text = choice.Item1, FontWeight = FontWeight.SemiBold },
                        new TextBlock { Text = choice.Item2, Opacity = 0.72, TextWrapping = Avalonia.Media.TextWrapping.Wrap }
                    }
                },
                IsChecked = choice.Item3 == 1 && choice.Item4 == -1
            };
            radio.IsCheckedChanged += (_, _) =>
            {
                if (radio.IsChecked == true)
                {
                    selectedProvisioningTab = choice.Item3;
                    selectedWebSettingsTab = choice.Item4;
                }
            };
            provisioningChoice.Children.Add(radio);
        }
        provisioningFields.Children.Add(provisioningChoice);
        var provisioningStatus = new TextBlock { TextWrapping = Avalonia.Media.TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 0) };
        void RefreshProvisioningStatus()
        {
            var azureSelected = string.Equals(_deploymentProvider.SelectedItem?.ToString(), "Azure DevOps", StringComparison.OrdinalIgnoreCase);
            var repositoryReady = azureSelected
                ? !string.IsNullOrWhiteSpace(_azureOrganization.Text) && !string.IsNullOrWhiteSpace(_azureProject.Text)
                    && !string.IsNullOrWhiteSpace(_azureRepository.Text) && !string.IsNullOrWhiteSpace(_azureBranch.Text)
                    && !string.IsNullOrWhiteSpace(_path.Text) && !string.IsNullOrWhiteSpace(_azureToken.Text)
                : !string.IsNullOrWhiteSpace(_owner.Text) && _repo.SelectedItem is string
                    && _branch.SelectedItem is string && !string.IsNullOrWhiteSpace(_path.Text)
                    && !string.IsNullOrWhiteSpace(_token.Text);
            var signInReady = !string.IsNullOrWhiteSpace(_googleClientId.Text);
            var advertisingPublisherValid = System.Text.RegularExpressions.Regex.IsMatch(
                _adsPublisher.Text?.Trim() ?? "", @"^ca-pub-\d{16}$");
            var advertisingStatus = _adsEnabled.IsChecked != true
                ? (_adsVerification.IsChecked == true && advertisingPublisherValid
                    ? "OFF — ownership verification only; no ad requests"
                    : "OFF — safe default")
                : "BLOCKED — live placements are disabled on interactive application routes. Use only separately approved public editorial pages with required consent controls.";
            var currentSettings = Read();
            var targetVerified = repositoryReady && string.Equals(
                _verifiedTargetFingerprint, GetTargetFingerprint(currentSettings), StringComparison.Ordinal);
            var deploymentStatus = !repositoryReady
                ? (azureSelected ? "Needs organization, project, repository, branch, folder and PAT" : "Needs owner, repository, branch, folder and token")
                : targetVerified
                    ? (azureSelected ? "Azure DevOps connection verified" : "GitHub connection verified")
                    : (azureSelected ? "Details entered — test Azure DevOps connection" : "Details entered — test GitHub connection");
            provisioningStatus.Text = string.Join(Environment.NewLine,
                "READINESS CHECK",
                $"Deployment target: {deploymentStatus}",
                $"Website sign-in: {(signInReady ? "Client ID configured" : "Optional — not configured")}",
                $"Advertising: {advertisingStatus}",
                "Recommended order: connect repository → configure sign-in → optionally configure advertising → sign configuration → publish.");
        }
        foreach (var checkBox in new[] { _adsApproved, _adsVerification })
            checkBox.IsCheckedChanged += (_, _) => RefreshProvisioningStatus();
        _adsPublisher.TextChanged += (_, _) => RefreshProvisioningStatus();
        RefreshProvisioningStatus();
        refreshProvisioningStatus = RefreshProvisioningStatus;
        foreach (var field in new[] { _owner, _path, _token, _azureToken, _azureOrganization, _azureProject, _azureRepository, _azureBranch })
            field.TextChanged += (_, _) => RefreshProvisioningStatus();
        _repo.SelectionChanged += (_, _) => RefreshProvisioningStatus();
        _branch.SelectionChanged += (_, _) => RefreshProvisioningStatus();
        provisioningFields.Children.Add(provisioningStatus);
        var continueProvisioning = new Button { Content = "Continue", HorizontalAlignment = HorizontalAlignment.Right, MinWidth = 110, Margin = new Thickness(0, 12, 0, 0) };
        continueProvisioning.Click += (_, _) => { RefreshProvisioningStatus(); if (selectedProvisioningTab == 3 && selectedWebSettingsTab >= 0) webSettingsTabs!.SelectedIndex = selectedWebSettingsTab; tabs.SelectedIndex = selectedProvisioningTab; };
        provisioningFields.Children.Add(continueProvisioning);
        tabs.Items.Add(new TabItem { Header = CreateTabHeader("\uE713", "Provision website"), Content = TabScroll(provisioningSection) });

        tabs.Items.Add(new TabItem { Header = CreateTabHeader("\uE774", "Website setup"), Content = TabScroll(repositorySection) });

        var historySection = CreateSection("Deployment history", "A local record of recent publishing actions on this Creator profile. Access tokens and request payloads are never stored here.");
        var historyFields = (Panel)historySection.Child!;
        var refreshHistory = new Button { Content = "Refresh history", HorizontalAlignment = HorizontalAlignment.Right };
        refreshHistory.Click += (_, _) => RefreshDeploymentHistory();
        historyFields.Children.Add(refreshHistory);
        historyFields.Children.Add(_deploymentHistoryList);
        var historyDetails = new TextBlock { TextWrapping = Avalonia.Media.TextWrapping.Wrap, Opacity = 0.8 };
        _deploymentHistoryList.SelectionChanged += (_, _) =>
        {
            if (_deploymentHistoryList.SelectedItem is DeploymentHistoryEntry entry)
                historyDetails.Text = $"{entry.Message}{(string.IsNullOrWhiteSpace(entry.Url) ? "" : Environment.NewLine + entry.Url)}";
            else historyDetails.Text = "";
        };
        historyFields.Children.Add(historyDetails);
        tabs.Items.Add(new TabItem { Header = CreateTabHeader("\uE81C", "Deployment history"), Content = TabScroll(historySection) });

        var providersSection = CreateSection("Provider profiles", "Manage individual and organisation profiles, contact details, delivery options and weekly availability. Save drafts locally, then publish the public provider catalogue when ready.");
        providersSection.Child = new ProviderManagementView();
        tabs.Items.Add(new TabItem
        {
            Header = CreateTabHeader("\uE716", "Providers"),
            Content = TabScroll(providersSection)
        });

        var signInSection = CreateSection("Website & sign-in", "Configure the public Google sign-in client ID and the resume experience shown to visitors.");
        var signInFields = (Panel)signInSection.Child!;
        AddField(signInFields, "Google OAuth web client ID", _googleClientId, "Use the public Client ID ending in .apps.googleusercontent.com. Never enter a client secret.");
        signInFields.Children.Add(new TextBlock { Text = "Website resume experience", FontSize = 15, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 10, 0, 0) });
        signInFields.Children.Add(_showCorrectionOptions);
        signInFields.Children.Add(_showJobMatchImprovements);
        signInFields.Children.Add(new TextBlock { Text = "These site-wide options default to off. Save your changes, then publish website settings to update the deployed WebApp.", Opacity = 0.75, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
        var signInActions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        signInActions.Children.Add(publishSignIn);
        signInFields.Children.Add(signInActions);
        webSettingsTabs = new TabControl
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };
        webSettingsTabs.Items.Add(new TabItem { Header = CreateTabHeader("\uE774", "Website & sign-in"), Content = TabScroll(signInSection) });

        var advertisingSection = CreateSection("Advertising", "Creator can publish signed AdSense ownership-verification settings. Live placements are deliberately blocked on the interactive application because AdSense inventory must be limited to eligible public editorial content, with applicable consent controls.");
        var advertisingFields = (Panel)advertisingSection.Child!;
        _adsEnabled.IsEnabled = false;
        _adsDashboard.IsEnabled = false;
        _adsLearning.IsEnabled = false;
        _adsPractice.IsEnabled = false;
        advertisingFields.Children.Add(_adsEnabled);
        advertisingFields.Children.Add(_adsApproved);
        advertisingFields.Children.Add(_adsVerification);
        AddField(advertisingFields, "AdSense publisher ID (ca-pub-…)", _adsPublisher, "Enter the public publisher ID from AdSense. Never enter account passwords or secrets.");
        advertisingFields.Children.Add(new TextBlock
        {
            Text = "Live application placements are disabled. Dashboard, learning and practice are application screens, not eligible editorial inventory. The ad-unit fields are retained only for configuration compatibility and cannot be published as live placements.",
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            Opacity = 0.8,
            Margin = new Thickness(0, 6, 0, 8)
        });
        advertisingFields.Children.Add(new TextBlock { Text = "Save settings, then publish signed advertising settings. The private Owner key stays in this Creator user profile; only the public verification key and signed configuration are published. Google approval must be completed separately in AdSense. For visitors in the EEA, UK or Switzerland, configure a Google-certified consent management platform (CMP) before enabling ads; this adapter does not provide the CMP itself.", TextWrapping = Avalonia.Media.TextWrapping.Wrap, Opacity = 0.8 });
        advertisingFields.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { publishAdvertising } });
        webSettingsTabs.Items.Add(new TabItem { Header = CreateTabHeader("\uE7F4", "Advertising"), Content = TabScroll(advertisingSection) });
        tabs.Items.Add(new TabItem
        {
            Header = CreateTabHeader("\uE713", "Web settings"),
            Content = webSettingsTabs
        });

        var examsSection = CreateSection("Published exams", "Manage exams currently published for candidates. Removed exams do not delete candidates' saved results.");
        var examFields = (Panel)examsSection.Child!;
        examFields.Children.Add(_publishedList);
        examFields.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 10, 0, 0),
            Children = { _refreshPublished, _duplicatePublished, _removePublished }
        });
        tabs.Items.Add(new TabItem { Header = CreateTabHeader("\uE8A5", "Published exams"), Content = TabScroll(examsSection) });

        var snapshotSection = CreateSection("Shared data", "Remove the optional packaged job snapshot for all website visitors. Live job sources remain available.");
        var snapshotFields = (Panel)snapshotSection.Child!;
        _clearCatalog.HorizontalAlignment = HorizontalAlignment.Left;
        snapshotFields.Children.Add(_clearCatalog);
        tabs.Items.Add(new TabItem { Header = CreateTabHeader("\uE753", "Shared data"), Content = TabScroll(snapshotSection) });

        var securityTabs = new TabControl { Margin = new Thickness(0, 4, 0, 0) };
        var ownerKeySection = CreateSection("Owner key", "Create and protect the owner key, then export the public verification key for the website.");
        ownerKeySection.Child = new ConfigurationSigningView(showKeyTools: true);
        securityTabs.Items.Add(new TabItem { Header = CreateTabHeader("\uE72E", "Owner key"), Content = TabScroll(ownerKeySection) });

        var signConfigSection = CreateSection("Sign configuration", "Create a signed copy of the website configuration using the protected owner key.");
        signConfigSection.Child = new ConfigurationSigningView(showKeyTools: false);
        securityTabs.Items.Add(new TabItem { Header = CreateTabHeader("\uE8D7", "Sign configuration"), Content = TabScroll(signConfigSection) });
        tabs.Items.Add(new TabItem { Header = CreateTabHeader("\uE72E", "Security"), Content = securityTabs });

        var footer = new DockPanel { LastChildFill = true, Margin = new Thickness(14, 8, 14, 12) };
        var closeButton = new Button { Content = "Close", HorizontalAlignment = HorizontalAlignment.Right, MinWidth = 90 };
        closeButton.Click += (_, _) => Close();
        DockPanel.SetDock(closeButton, Dock.Right);
        footer.Children.Add(closeButton);
        footer.Children.Add(_statusToast);
        Content = new Grid
        {
            RowDefinitions = new RowDefinitions("*,Auto"),
            Children = { tabs, footer }
        };
        Grid.SetRow(footer, 1);
        if (!string.IsNullOrWhiteSpace(requestedTab))
        {
            var index = requestedTab switch { "Providers" => 2, "Published exams" => 4, "Website setup" => 1, "Web settings" => 3, "Shared data" => 5, "Owner key" or "Sign configuration" => 6, _ => 0 };
            tabs.SelectedIndex = Math.Min(index, tabs.ItemCount - 1);
            if (requestedTab == "Sign configuration") securityTabs.SelectedIndex = 1;
        }

        if (!string.IsNullOrWhiteSpace(store.LastLoadError))
            SetStatus(store.LastLoadError + " Check the local settings file and encryption key before reconnecting.", warning: true);
    }

    private static Control CreateTabHeader(string glyph, string title)
    {
        var header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7, VerticalAlignment = VerticalAlignment.Center };
        header.Children.Add(new TextBlock
        {
            Text = glyph,
            FontFamily = new FontFamily("Segoe MDL2 Assets"),
            FontSize = 15,
            VerticalAlignment = VerticalAlignment.Center
        });
        header.Children.Add(new TextBlock { Text = title, VerticalAlignment = VerticalAlignment.Center });
        return header;
    }

    private static ScrollViewer TabScroll(Control content) => new()
    {
        Content = content,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        Margin = new Thickness(14, 10)
    };

    private Border CreateSection(string title, string description)
    {
        var content = new StackPanel { Spacing = 9 };
        var heading = new DockPanel { LastChildFill = true };
        var help = CreateHelpButton("Section guide", description);
        DockPanel.SetDock(help, Dock.Right);
        heading.Children.Add(help);
        heading.Children.Add(new TextBlock { Text = title, FontSize = 16, FontWeight = FontWeight.SemiBold, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center });
        content.Children.Add(heading);
        return new Border
        {
            BorderBrush = new SolidColorBrush(Color.Parse("#B8C2CC")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14),
            Child = content
        };
    }

    private void AddField(Panel panel, string label, Control box, string help)
    {
        var labelRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        labelRow.Children.Add(new TextBlock { Text = label });
        labelRow.Children.Add(CreateHelpButton(label, help));
        panel.Children.Add(labelRow);
        panel.Children.Add(box);
    }

    private Button CreateHelpButton(string title, string help)
    {
        var button = new Button
        {
            Content = "ⓘ  Help",
            Padding = new Thickness(9, 3),
            MinWidth = 66,
            MinHeight = 25,
            FontSize = 11,
            CornerRadius = new CornerRadius(13),
            Background = new SolidColorBrush(Color.Parse("#EAF2FF")),
            Foreground = new SolidColorBrush(Color.Parse("#2457A7")),
            BorderBrush = new SolidColorBrush(Color.Parse("#C8D9F5")),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right
        };
        button.Click += async (_, _) => await ShowHelpAsync(title, help);
        // Subtle, short attention pulse; it stops automatically and never flashes continuously.
        var ticks = 0;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(520) };
        timer.Tick += (_, _) =>
        {
            button.Opacity = button.Opacity > 0.85 ? 0.68 : 1;
            if (++ticks >= 6) { timer.Stop(); button.Opacity = 1; }
        };
        timer.Start();
        return button;
    }

    private async Task ShowHelpAsync(string title, string help)
    {
        var close = new Button { Content = "Got it", MinWidth = 88, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right };
        var body = new StackPanel { Margin = new Thickness(22), Spacing = 18 };
        body.Children.Add(new TextBlock { Text = help, TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontSize = 13, LineHeight = 20 });
        body.Children.Add(close);
        var dialog = new Window
        {
            Title = title, Width = 470, SizeToContent = SizeToContent.Height,
            CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = new SolidColorBrush(Color.Parse("#FAFBFE")),
            Content = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = Brushes.White,
                Child = body
            }
        };
        close.Click += (_, _) => dialog.Close();
        await dialog.ShowDialog(this);
    }

    private string SelectedGitHubRepositoryName()
    {
        var fullName = _repo.SelectedItem as string;
        if (!string.IsNullOrWhiteSpace(fullName))
        {
            var parts = fullName.Split('/', 2);
            if (parts.Length == 2)
            {
                _owner.Text = parts[0];
                return parts[1];
            }
        }
        return "";
    }

    private async Task OnGitHubRepositorySelectedAsync()
    {
        if (string.Equals(_deploymentProvider.SelectedItem?.ToString(), "Azure DevOps", StringComparison.OrdinalIgnoreCase))
            return;
        var fullName = _repo.SelectedItem as string;
        var selected = _repositoryOptions.FirstOrDefault(x => string.Equals(x.FullName, fullName, StringComparison.OrdinalIgnoreCase));
        if (selected is null) return;

        _owner.Text = selected.Owner;
        _verifiedTargetFingerprint = null;
        _branch.ItemsSource = Array.Empty<string>();
        _branch.SelectedItem = null;
        if (string.IsNullOrWhiteSpace(_token.Text)) return;

        try
        {
            SetStatus($"Loading branches for {selected.FullName}…", info: true, autoDismiss: false);
            var branches = await _repositoryCatalog.ListBranchesAsync(_token.Text, selected.Owner, selected.Name);
            _branch.ItemsSource = branches;
            var savedBranch = _store.Load().Branch;
            var preferred = branches.FirstOrDefault(x => string.Equals(x, savedBranch, StringComparison.OrdinalIgnoreCase))
                ?? branches.FirstOrDefault(x => string.Equals(x, selected.DefaultBranch, StringComparison.OrdinalIgnoreCase))
                ?? branches.FirstOrDefault();
            if (preferred is not null) _branch.SelectedItem = preferred;
            SetStatus($"Loaded {branches.Count} branch(es) for {selected.FullName}. The default branch is selected automatically.");
        }
        catch (Exception ex)
        {
            SetStatus($"The repository was selected, but its branches could not be loaded: {ex.Message}", warning: true);
        }
    }

    private GitHubPublishSettings Read() => new()
    {
        DeploymentProvider = string.Equals(_deploymentProvider.SelectedItem?.ToString(), "Azure DevOps", StringComparison.OrdinalIgnoreCase) ? "AzureDevOps" : "GitHub",
        AzureOrganization = _azureOrganization.Text?.Trim() ?? "", AzureProject = _azureProject.Text?.Trim() ?? "", AzureRepository = _azureRepository.Text?.Trim() ?? "",
        Owner = _owner.Text?.Trim() ?? "", Repo = SelectedGitHubRepositoryName(), Branch = string.Equals(_deploymentProvider.SelectedItem?.ToString(), "Azure DevOps", StringComparison.OrdinalIgnoreCase) ? _azureBranch.Text?.Trim() ?? "" : _branch.SelectedItem as string ?? "",
        Path = _path.Text?.Trim() ?? "", Token = (string.Equals(_deploymentProvider.SelectedItem?.ToString(), "Azure DevOps", StringComparison.OrdinalIgnoreCase) ? _azureToken.Text : _token.Text)?.Trim() ?? "",
        GoogleClientId = _googleClientId.Text?.Trim() ?? "",
        ShowCorrectionOptionsPanel = _showCorrectionOptions.IsChecked == true,
        ShowJobMatchImprovementsPanel = _showJobMatchImprovements.IsChecked == true,
        AdvertisingEnabled = _adsEnabled.IsChecked == true,
        AdvertisingSiteApproved = _adsApproved.IsChecked == true,
        AdvertisingVerificationMode = _adsVerification.IsChecked == true,
        AdvertisingPublisherId = _adsPublisher.Text?.Trim() ?? "",
        AdvertisingDashboardSlot = _adsDashboard.Text?.Trim() ?? "",
        AdvertisingLearningSlot = _adsLearning.Text?.Trim() ?? "",
        AdvertisingPracticeSlot = _adsPractice.Text?.Trim() ?? ""
    };

    private static string GetTargetFingerprint(DeploymentSettings settings)
    {
        // Include the secret only in this in-memory comparison; never persist or display the fingerprint.
        var target = string.Join("\n",
            settings.DeploymentProvider.Trim(),
            settings.AzureOrganization.Trim(),
            settings.AzureProject.Trim(),
            settings.AzureRepository.Trim(),
            settings.Owner.Trim(),
            settings.Repo.Trim(),
            settings.Branch.Trim(),
            settings.Path.Trim().Trim('/'),
            settings.Token);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(target)));
    }

    private bool SaveSettings()
    {
        var settings = Read();
        if (settings.IsDeploymentComplete && !string.Equals(_verifiedTargetFingerprint, GetTargetFingerprint(settings), StringComparison.Ordinal))
        {
            SetStatus("The deployment target has changed since it was tested. Test this exact provider, repository, branch, folder and token again before saving or publishing.", warning: true);
            return false;
        }
        try { _store.Save(settings); SetStatus("Settings saved."); return true; }
        catch (Exception ex) { SetStatus($"Could not save settings: {ex.Message}", warning: true); return false; }
    }

    private async Task DisconnectProviderAsync()
    {
        var settings = Read();
        if (string.IsNullOrWhiteSpace(settings.Token))
        {
            SetStatus("No saved provider token is present. Repository details were kept.", info: true);
            return;
        }

        var providerName = string.Equals(settings.DeploymentProvider, "AzureDevOps", StringComparison.OrdinalIgnoreCase)
            ? "Azure DevOps" : "GitHub";
        var confirmed = await ConfirmAsync(
            $"Disconnect {providerName}",
            $"Remove the saved {providerName} token from this Creator profile? Repository details and website settings will be kept. This does not revoke the token at {providerName}; revoke it separately in the provider account if it should no longer be valid.",
            "Clear saved token");
        if (!confirmed) return;

        try
        {
            settings.Token = "";
            _store.Save(settings);
            _token.Text = ""; _azureToken.Text = "";
            _verifiedTargetFingerprint = null;
            // Keep repository and website settings so reconnecting requires only
            // a fresh token and a new connection check.
            SetStatus($"Disconnected from {providerName}. The saved token was cleared from this Creator profile. Revoke it separately in {providerName} if it should no longer be valid.");
        }
        catch (Exception ex)
        {
            SetStatus($"The saved token could not be cleared: {ex.Message}", warning: true);
        }
    }

    private void RefreshDeploymentHistory()
    {
        _deploymentHistoryList.ItemsSource = _historyStore.Load();
    }

    private void RecordDeployment(DeploymentSettings settings, string action, DeploymentResult result)
    {
        try
        {
            _historyStore.Record(settings, action, result.Success, result.Message, result.Url, result.IsPartial);
            RefreshDeploymentHistory();
        }
        catch (Exception ex)
        {
            // History is helpful but must never turn a successful deployment into a failure.
            SetStatus($"Deployment completed, but its local history entry could not be saved: {ex.Message}", warning: true);
        }
    }

    private async Task PublishAsync()
    {
        if (string.IsNullOrWhiteSpace(_file)) return;
        var settings = Read();
        if (!await ConfirmAsync("Review exam publishing", BuildExamDeploymentSummary(settings), "Publish exam")) return;
        if (!SaveSettings()) return;

        _publish.IsEnabled = false;
        SetStatus("Publishing exam file to the selected repository…", info: true, autoDismiss: false);
        try
        {
            var result = await _providerFactory.Create(settings).PublishExamAsync(settings, new ExamDeploymentRequest(_file));
            RecordDeployment(settings, $"Publish exam: {Path.GetFileName(_file)}", result);
            SetStatus(result.Message + (result.Url is null ? "" : $"\n{result.Url}"), warning: !result.Success || result.IsPartial);
        }
        catch (OperationCanceledException)
        {
            RecordDeployment(settings, $"Publish exam: {Path.GetFileName(_file)}", new DeploymentResult(false, "Publishing was cancelled; verify the remote repository before retrying."));
            SetStatus("Exam publishing was cancelled. Check the repository before retrying because the remote write may already have completed.", warning: true);
        }
        catch (Exception ex)
        {
            RecordDeployment(settings, $"Publish exam: {Path.GetFileName(_file)}", new DeploymentResult(false, ex.Message));
            SetStatus($"Exam publishing could not be completed: {ex.Message}", warning: true);
        }
        finally { _publish.IsEnabled = true; }
    }

    private string BuildExamDeploymentSummary(DeploymentSettings settings)
    {
        var fileName = Path.GetFileName(_file);
        var azure = string.Equals(settings.DeploymentProvider, "AzureDevOps", StringComparison.OrdinalIgnoreCase);
        var target = azure
            ? $"Azure DevOps organization: {settings.AzureOrganization}{Environment.NewLine}Project: {settings.AzureProject}{Environment.NewLine}Repository: {settings.AzureRepository}"
            : $"GitHub owner: {settings.Owner}{Environment.NewLine}Repository: {settings.Repo}";
        var destination = string.IsNullOrWhiteSpace(settings.Path)
            ? fileName
            : $"{settings.Path.Trim('/')}/{fileName}";
        var publicNote = azure
            ? "Azure DevOps receives the exam file only. A separate website pipeline or publishing process is required to make that repository content available to candidates."
            : "The file is placed in the configured exam folder. Candidate availability depends on the website's configured publishing workflow.";
        return string.Join(Environment.NewLine,
            azure
                ? "Creator will publish the exam file and update the exam index in one Azure Repos commit."
                : "Creator will publish the exam file and update the exam index in GitHub. No unrelated repository files are intentionally changed.",
            "",
            target,
            $"Branch: {settings.Branch}",
            $"Destination: {destination}",
            $"Action: Upload / update exam file",
            "",
            publicNote,
            "",
            "The access token is not included in this summary.");
    }

    private async Task PublishSignInSettingsAsync()
    {
        if (!IsGitHubSelected("Website sign-in publishing")) return;
        if (!SaveSettings()) return;
        _publish.IsEnabled = false;
        SetStatus("Publishing shared sign-in settings...", info: true, autoDismiss: false);
        try
        {
            var settings = Read();
            var result = await _publisher.PublishSignInSettingsAsync(settings);
            RecordDeployment(settings, "Publish website settings", result);
            SetStatus(result.Message + (result.Url is null ? "" : $"\n{result.Url}"), warning: !result.Success);
        }
        catch (OperationCanceledException)
        {
            RecordDeployment(Read(), "Publish website settings", new DeploymentResult(false, "Publishing was cancelled; verify the remote repository before retrying."));
            SetStatus("Website sign-in settings publishing was cancelled. Verify the repository before retrying.", warning: true);
        }
        catch (Exception ex)
        {
            RecordDeployment(Read(), "Publish website settings", new DeploymentResult(false, ex.Message));
            SetStatus($"Website sign-in settings could not be published: {ex.Message}", warning: true);
        }
        finally { _publish.IsEnabled = true; }
    }

    private async Task PublishAdvertisingSettingsAsync()
    {
        if (!IsGitHubSelected("Advertising settings publishing")) return;
        if (!SaveSettings()) return;
        var signer = new ConfigurationSigningService();
        _publish.IsEnabled = false;
        SetStatus("Signing and publishing advertising settings…", info: true, autoDismiss: false);
        try
        {
            var settings = Read();
            var result = await _publisher.PublishAdvertisingSettingsAsync(settings, signer);
            RecordDeployment(settings, "Publish signed advertising settings", result);
            SetStatus(result.Message + (result.Url is null ? "" : $"\n{result.Url}"), warning: !result.Success);
        }
        catch (OperationCanceledException)
        {
            RecordDeployment(Read(), "Publish signed advertising settings", new DeploymentResult(false, "Publishing was cancelled; verify the remote repository before retrying."));
            SetStatus("Advertising settings publishing was cancelled. Verify the repository before retrying.", warning: true);
        }
        catch (Exception ex)
        {
            RecordDeployment(Read(), "Publish signed advertising settings", new DeploymentResult(false, ex.Message));
            SetStatus($"Advertising settings could not be published: {ex.Message}", warning: true);
        }
        finally { _publish.IsEnabled = true; }
    }

    private bool IsGitHubSelected(string operation)
    {
        if (string.Equals(Read().DeploymentProvider, "GitHub", StringComparison.OrdinalIgnoreCase))
            return true;
        SetStatus($"{operation} is currently supported only with the GitHub deployment provider. Switch the deployment target to GitHub to use this operation.", warning: true);
        return false;
    }

    private string? SelectedPublished => _publishedList.SelectedItem as string;

    private void SetExamButtons(bool enabled) =>
        _refreshPublished.IsEnabled = _duplicatePublished.IsEnabled = _removePublished.IsEnabled = enabled;

    private async Task RefreshPublishedAsync(bool saveFirst = true)
    {
        if (!IsGitHubSelected("Published-exam management")) return;
        if (saveFirst && !SaveSettings()) return;
        SetExamButtons(false);
        SetStatus("Reading the published exam list…", info: true, autoDismiss: false);
        try
        {
            var result = await _publisher.ListPublishedExamsAsync(Read());
            _publishedList.ItemsSource = result.Exams.ToList();
            SetStatus(result.Message, warning: !result.Success);
        }
        catch (Exception ex) { SetStatus($"Published exams could not be loaded: {ex.Message}", warning: true); }
        finally { SetExamButtons(true); }
    }

    private async Task DuplicatePublishedAsync()
    {
        var name = SelectedPublished;
        if (name is null) { SetStatus("Select a published exam first.", warning: true); return; }
        if (!SaveSettings()) return;
        SetExamButtons(false);
        SetStatus($"Duplicating {name}…", info: true, autoDismiss: false);
        var settings = Read();
        try
        {
            var result = await _publisher.DuplicatePublishedExamAsync(settings, name);
            RecordDeployment(settings, $"Duplicate published exam: {name}", result);
            SetStatus(result.Message, warning: !result.Success);
        }
        catch (OperationCanceledException)
        {
            RecordDeployment(settings, $"Duplicate published exam: {name}", new DeploymentResult(false, "Duplication was cancelled; refresh the published-exam list before retrying."));
            SetStatus($"'{name}' duplication was cancelled. Refresh the published-exam list before retrying.", warning: true);
        }
        catch (Exception ex)
        {
            RecordDeployment(settings, $"Duplicate published exam: {name}", new DeploymentResult(false, ex.Message));
            SetStatus($"'{name}' could not be duplicated: {ex.Message}", warning: true);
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
        var settings = Read();
        try
        {
            var result = await _publisher.RemovePublishedExamAsync(settings, name);
            RecordDeployment(settings, $"Remove published exam: {name}", result);
            SetStatus(result.Message, warning: !result.Success);
        }
        catch (OperationCanceledException)
        {
            RecordDeployment(settings, $"Remove published exam: {name}", new DeploymentResult(false, "Removal was cancelled; refresh the published-exam list before retrying."));
            SetStatus($"Removal of '{name}' was cancelled. Refresh the published-exam list before retrying.", warning: true);
        }
        catch (Exception ex)
        {
            RecordDeployment(settings, $"Remove published exam: {name}", new DeploymentResult(false, ex.Message));
            SetStatus($"'{name}' could not be removed: {ex.Message}", warning: true);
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
        if (!IsGitHubSelected("Shared job snapshot management")) return;
        if (!await ConfirmCatalogClearAsync()) return;
        if (!SaveSettings()) return;
        _clearCatalog.IsEnabled = false;
        SetStatus("Removing the shared snapshot…", info: true, autoDismiss: false);
        var settings = Read();
        try
        {
            var result = await _publisher.ClearSharedJobCatalogAsync(settings);
            RecordDeployment(settings, "Clear shared job snapshot", result);
            SetStatus(result.Message, warning: !result.Success);
        }
        catch (OperationCanceledException)
        {
            RecordDeployment(settings, "Clear shared job snapshot", new DeploymentResult(false, "The operation was cancelled; refresh shared data before retrying."));
            SetStatus("Clearing the shared job snapshot was cancelled. Refresh shared data before retrying.", warning: true);
        }
        catch (Exception ex)
        {
            RecordDeployment(settings, "Clear shared job snapshot", new DeploymentResult(false, ex.Message));
            SetStatus($"The shared job snapshot could not be cleared: {ex.Message}", warning: true);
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
