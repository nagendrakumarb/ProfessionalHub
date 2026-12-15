using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Animation;
using Avalonia.Layout;
using Avalonia.Media;
using OpenExamSuite.Creator.Services;
using OpenExamSuite.Creator.Views;
using Avalonia.Threading;

namespace OpenExamSuite.Creator.Views.Dialogs;

/// <summary>Guided provider-neutral deployment and website settings dialog; legacy class name retained for compatibility.</summary>
public sealed class GitHubPublishDialog : Window
{
    private Popup? _activeHelpPopup;
    private readonly GitHubSettingsStore _store;
    private readonly GitHubPublisher _publisher;
    private readonly GitHubRepositoryCatalog _repositoryCatalog = new();
    private IReadOnlyList<GitHubRepositoryOption> _repositoryOptions = [];
    private string _savedRepositoryFullName = "";
    private bool _settingRepositorySelection;
    private readonly DeploymentProviderFactory _providerFactory = new();
    private readonly DeploymentHistoryStore _historyStore = new();
    private readonly ListBox _deploymentHistoryList = new() { MaxHeight = 520 };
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
    private Button? _publishSignIn;
    private Button? _publishAdvertising;
    private TextBlock? _setupProgress;
    private readonly Button _clearCatalog = new() { Content = "Clear shared job snapshot" };
    private readonly ListBox _publishedList = new() { MaxHeight = 220 };
    private readonly Button _refreshPublished = new() { Content = "Refresh list" };
    private readonly Button _duplicatePublished = new() { Content = "Duplicate selected" };
    private readonly Button _removePublished = new() { Content = "Remove selected" };
    private TabControl? tabs;
    private TabControl? rootTabs;
    private TabControl? creatorTabs;
    private TabControl? websiteTabs;
    private TabItem? visitorTab;
    private TabItem? contentTab;
    private TabItem? securityTab;
    private TabItem? signInTab;
    private TabItem? advertisingTab;
    private TabItem? signConfigurationTab;
    private TabControl? visitorTabs;
    private TabControl? securityTabs;
    private ConfigurationSigningView? ownerSigningView;

    public GitHubPublishDialog(GitHubSettingsStore store, GitHubPublisher publisher, string? file, string? selectedTab = null)
    {
        _store = store; _publisher = publisher; _file = file;
        Title = string.IsNullOrWhiteSpace(file) ? "Website & sign-in settings" : "Publish exam to GitHub";
        Width = 1040; Height = 760; MinWidth = 900; MinHeight = 640; CanResize = true;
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
            field.TextChanged += (_, _) => { _verifiedTargetFingerprint = null; RefreshWorkflowAccess(); };
        _repo.SelectionChanged += async (_, _) => { if (!_settingRepositorySelection) await OnGitHubRepositorySelectedAsync(); RefreshWorkflowAccess(); };
        _branch.SelectionChanged += (_, _) => { _verifiedTargetFingerprint = null; RefreshWorkflowAccess(); };

        var save = new Button { Content = "Save settings" };
        var disconnect = new Button { Content = "Disconnect & clear saved token" };
        var testConnection = new Button { Content = "Connect & load repositories" };
        var close = new Button { Content = "Close" };
        var publishSignIn = new Button { Content = "Publish website settings" };
        var publishAdvertising = new Button { Content = "Publish signed advertising settings" };
        _publishSignIn = publishSignIn;
        _publishAdvertising = publishAdvertising;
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
                            RefreshWorkflowAccess();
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
                    RefreshWorkflowAccess();
                    SetStatus(result.Message + (result.Url is null ? "" : Environment.NewLine + result.Url), warning: !result.Success || result.IsPartial);
                }

                // Save again after repository/branch discovery, so the final selections
                // survive closing the settings window.
                _store.Save(Read());
                RefreshWorkflowAccess();
            }
            catch (OperationCanceledException)
            {
                SetStatus("The connection check was cancelled. No publishing action was performed.", warning: true);
            }
            catch (Exception ex)
            {
                _verifiedTargetFingerprint = null;
                RefreshWorkflowAccess();
                SetStatus($"Could not connect or load repository details: {ex.Message}", warning: true);
            }
            finally { testConnection.IsEnabled = true; }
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

        // The settings are presented as workflows first, then grouped by the
        // part of the Blazor website they change. This separates true sequences
        // from independent maintenance tasks.
        tabs = new TabControl { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
        var deploymentTab = new TabItem { Header = CreateTabHeader("\uE713", "Connect website & choose where it publishes") };
        visitorTab = new TabItem { Header = CreateTabHeader("\uE774", "Choose what visitors see") };
        contentTab = new TabItem { Header = CreateTabHeader("\uE716", "Manage website content") };
        securityTab = new TabItem { Header = CreateTabHeader("\uE72E", "Protect website & sign settings") };
        var requestedTab = selectedTab;

        var repositorySection = CreateSection("Connect the website repository",
            "This is the required deployment connection. Choose one provider, authenticate, select the website repository and branch, set the exam folder, then verify the exact target.");
        var repositoryFields = (Panel)repositorySection.Child!;
        if (!string.IsNullOrWhiteSpace(file))
            repositoryFields.Children.Add(new Border { Padding = new Thickness(10, 8), CornerRadius = new CornerRadius(7), Background = new SolidColorBrush(Color.Parse("#EFF6FF")),
                Child = new TextBlock { Text = $"Exam ready to publish: {Path.GetFileName(file)}", FontWeight = FontWeight.SemiBold } });
        AddField(repositoryFields, "Deployment provider", _deploymentProvider, "GitHub supports the complete website workflow. Azure DevOps currently supports exam-file publishing only.");
        var githubTargetFields = new StackPanel { Spacing = 8 };
        AddField(githubTargetFields, "GitHub access token", _token, "A fine-grained token with Contents read/write access. It is protected in this Creator profile.");
        var openTokenSetup = new Button { Content = "Create GitHub token ↗" };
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
        AddField(githubTargetFields, "Website repository", _repo, "Select the repository after connecting. Only repositories available to this token are listed.");
        AddField(githubTargetFields, "Branch", _branch, "Loaded from the selected repository. The saved branch or repository default is selected automatically.");
        AddField(githubTargetFields, "Repository owner", _owner, "Filled automatically from the selected repository.");
        repositoryFields.Children.Add(githubTargetFields);

        var azureTargetFields = new StackPanel { Spacing = 8 };
        AddField(azureTargetFields, "Organization", _azureOrganization, "Azure DevOps organization name.");
        AddField(azureTargetFields, "Project", _azureProject, "The project containing the Azure Repos repository.");
        AddField(azureTargetFields, "Repository", _azureRepository, "The Git repository inside the selected project.");
        AddField(azureTargetFields, "Branch", _azureBranch, "Branch name in the selected Azure Repos repository.");
        AddField(azureTargetFields, "Personal access token", _azureToken, "Azure DevOps PAT with Code (Read & write) scope. Protected in this Creator profile.");
        repositoryFields.Children.Add(azureTargetFields);

        void RefreshDeploymentTargetFields()
        {
            var azureSelected = string.Equals(_deploymentProvider.SelectedItem?.ToString(), "Azure DevOps", StringComparison.OrdinalIgnoreCase);
            githubTargetFields.IsVisible = !azureSelected;
            azureTargetFields.IsVisible = azureSelected;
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
            if (!capabilities.WebsiteSettings || !capabilities.AdvertisingSettings || !capabilities.PublishedExamManagement || !capabilities.SharedWebsiteData)
                SetStatus("Azure DevOps currently supports exam publishing only. Select GitHub for sign-in, advertising, provider, published-exam and shared-data workflows.", warning: true);
        }
        _deploymentProvider.SelectionChanged += (_, _) =>
        {
            _verifiedTargetFingerprint = null;
            RefreshDeploymentTargetFields();
            RefreshProviderCapabilities();
            RefreshWorkflowAccess();
        };
        RefreshDeploymentTargetFields();
        RefreshProviderCapabilities();
        AddField(repositoryFields, "Website exam folder", _path, "Repository-relative folder containing candidate exam files, normally wwwroot/exams. Website configuration files are written relative to the corresponding web root.");
        var githubActions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        githubActions.Children.Add(save);
        githubActions.Children.Add(disconnect);
        if (!string.IsNullOrWhiteSpace(file)) githubActions.Children.Add(_publish);
        repositoryFields.Children.Add(githubActions);

        var signInSection = CreateSection("Google sign-in & visitor experience",
            "These settings update the Blazor WebApp wwwroot/appsettings.json file: Authentication.Google.ClientId and ResumeSettings display options. They are independent of the repository connection, but require a verified GitHub deployment target to publish.");
        var signInFields = (Panel)signInSection.Child!;
        AddField(signInFields, "Google web client ID", _googleClientId, "Public OAuth Client ID ending in .apps.googleusercontent.com. Do not enter a client secret.");
        signInFields.Children.Add(CreateOptionRow(_showCorrectionOptions, "Resume correction panel", "Controls whether visitors see the optional resume-correction panel."));
        signInFields.Children.Add(CreateOptionRow(_showJobMatchImprovements, "Job-match suggestions", "Controls whether visitors see optional job-match improvement suggestions."));
        var signInActions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0), Children = { publishSignIn } };
        signInFields.Children.Add(signInActions);

        var advertisingSection = CreateSection("Advertising & site ownership verification",
            "Optional workflow. The signed advertising configuration is published under wwwroot/_content/ProfessionalHub.Advertising, the public owner key is published beside it, and wwwroot/ads.txt is updated. Live ad placements remain disabled on interactive application routes.");
        var advertisingFields = (Panel)advertisingSection.Child!;
        _adsEnabled.IsEnabled = false;
        _adsDashboard.IsEnabled = false;
        _adsLearning.IsEnabled = false;
        _adsPractice.IsEnabled = false;
        advertisingFields.Children.Add(CreateOptionRow(_adsEnabled, "Live ad placements", "Currently disabled by the application publishing policy. This control is intentionally locked; no ad placements are activated."));
        advertisingFields.Children.Add(CreateOptionRow(_adsApproved, "AdSense site approval", "Select only after Google has approved the deployed website."));
        advertisingFields.Children.Add(CreateOptionRow(_adsVerification, "Publish ownership verification", "Publishes the AdSense ownership record and signed verification configuration without creating live ad placements."));
        AddField(advertisingFields, "AdSense publisher ID", _adsPublisher, "Public ID in the format ca-pub- followed by 16 digits. Never enter an account password or secret. A valid ID is required for ownership verification.");
        var advertisingActions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0), Children = { publishAdvertising } };
        advertisingFields.Children.Add(advertisingActions);

        var historySection = CreateSection("Deployment activity",
            "Local history of publishing actions from this Creator profile. It records outcomes and links, not access tokens or request payloads.");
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

        var providersSection = CreateSection("Provider catalogue",
            "Create or update the people and organisations shown in the public provider catalogue. Drafts are local until you publish the catalogue from this section.");
        providersSection.Child = new ProviderManagementView();

        var examsSection = CreateSection("Published exams",
            "These are the exam files listed for candidates by the website exam index. Publishing, duplicating or removing an exam updates the repository files and exam index.");
        var examFields = (Panel)examsSection.Child!;
        examFields.Children.Add(_publishedList);
        examFields.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 10, 0, 0),
            Children = { _refreshPublished, _duplicatePublished, _removePublished }
        });

        var snapshotSection = CreateSection("Shared job data",
            "Removes the packaged wwwroot/data/jobs.json snapshot for all visitors. Live job-source providers remain available.");
        var snapshotFields = (Panel)snapshotSection.Child!;
        _clearCatalog.HorizontalAlignment = HorizontalAlignment.Left;
        snapshotFields.Children.Add(_clearCatalog);

        // Keep local signing tools as focused pages in the Creator workspace.
        var ownerKeySection = CreateSection("Owner signing key",
            "Create and protect the private owner key on this computer. Only its public verification key is published to the website.");
        ownerSigningView = new ConfigurationSigningView(showKeyTools: true);
        ownerKeySection.Child = ownerSigningView;
        var signConfigSection = CreateSection("Sign website configuration",
            "After creating the owner key, select the WebApp configuration file and create a signed copy. This is a local signing action; it does not publish the file by itself.");
        signConfigSection.Child = new ConfigurationSigningView(showKeyTools: false);
        signConfigurationTab = new TabItem();
        ownerSigningView.OwnerKeyStateChanged += (_, _) => RefreshWorkflowAccess();

        // Each workspace uses a quiet left navigation rail and one focused content
        // surface. Only the two primary workspaces remain tabs.
        var creatorPages = new (string Group, string Number, string Glyph, string Title, Control View)[]
        {
            ("SECURITY & SIGNING", "1a", "\uE72E", "Create owner key", TabScroll(ownerKeySection)),
            ("SECURITY & SIGNING", "1b", "\uE8D7", "Sign website settings", TabScroll(signConfigSection)),
            ("ACTIVITY", "2", "\uE81C", "Publishing history", TabScroll(historySection))
        };
        var websitePages = new (string Group, string Number, string Glyph, string Title, Control View)[]
        {
            ("WEBSITE CONNECTION", "1", "\uE713", "Connect & publish", TabScroll(repositorySection)),
            ("VISITOR EXPERIENCE", "2a", "\uE774", "Sign-in & visitor options", TabScroll(signInSection)),
            ("VISITOR EXPERIENCE", "2b", "\uE8D7", "Advertising & verification", TabScroll(advertisingSection)),
            ("WEBSITE CONTENT", "3a", "\uE716", "Providers", TabScroll(providersSection)),
            ("WEBSITE CONTENT", "3b", "\uE8A5", "Published exams", TabScroll(examsSection)),
            ("WEBSITE CONTENT", "3c", "\uE753", "Shared job data", TabScroll(snapshotSection))
        };

        (Grid Surface, Action<int> Select) BuildWorkspace(
            (string Group, string Number, string Glyph, string Title, Control View)[] pages,
            int initialIndex)
        {
            // Keep every page attached to the visual tree exactly once. Swapping
            // ContentControl.Content on every click reparents complex Avalonia views
            // (including lists and provider controls) and can trigger layout/lifecycle
            // failures. Visibility switching avoids that teardown/re-creation path.
            var pageHost = new Grid { ClipToBounds = true };
            var rail = new StackPanel { Spacing = 5, Margin = new Thickness(10, 14, 8, 10) };
            var pageButtons = new List<Button>();
            var activeIndex = -1;

            for (var i = 0; i < pages.Length; i++)
            {
                pages[i].View.IsVisible = false;
                pageHost.Children.Add(pages[i].View);
            }

            void SelectPage(int index)
            {
                if (index < 0 || index >= pages.Length) return;
                activeIndex = index;
                for (var i = 0; i < pages.Length; i++)
                    pages[i].View.IsVisible = i == activeIndex;

                for (var i = 0; i < pageButtons.Count; i++)
                {
                    var active = i == activeIndex;
                    pageButtons[i].Background = new SolidColorBrush(Color.Parse(active ? "#E8F0FC" : "#00000000"));
                    pageButtons[i].Foreground = new SolidColorBrush(Color.Parse(active ? "#174A8B" : "#334155"));
                    pageButtons[i].FontWeight = active ? FontWeight.SemiBold : FontWeight.Normal;
                    pageButtons[i].BorderBrush = new SolidColorBrush(Color.Parse(active ? "#C7D9F2" : "#00000000"));
                }
            }

            string? previousGroup = null;
            for (var i = 0; i < pages.Length; i++)
            {
                var page = pages[i];
                if (!string.Equals(previousGroup, page.Group, StringComparison.Ordinal))
                {
                    rail.Children.Add(new TextBlock
                    {
                        Text = page.Group, FontSize = 10, FontWeight = FontWeight.Bold,
                        Foreground = new SolidColorBrush(Color.Parse("#8290A3")),
                        Margin = new Thickness(10, previousGroup is null ? 4 : 18, 4, 5)
                    });
                    previousGroup = page.Group;
                }

                var number = page.Number;
                var label = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
                label.Children.Add(new Border
                {
                    Width = 24, Height = 24, CornerRadius = new CornerRadius(7),
                    Background = new SolidColorBrush(Color.Parse("#F0F3F8")),
                    Child = new TextBlock { Text = number, FontSize = 11, FontWeight = FontWeight.SemiBold,
                        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
                });
                label.Children.Add(new TextBlock { Text = page.Glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 14, Foreground = new SolidColorBrush(Color.Parse("#718096")), VerticalAlignment = VerticalAlignment.Center });
                label.Children.Add(new TextBlock { Text = page.Title, FontSize = 12, TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center });
                var button = new Button
                {
                    Content = label, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    HorizontalAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(9, 8),
                    MinHeight = 42,
                    BorderThickness = new Thickness(1), Background = Brushes.Transparent,
                    BorderBrush = Brushes.Transparent
                };
                var pageIndex = i;
                button.Click += (_, _) => SelectPage(pageIndex);
                pageButtons.Add(button);
                rail.Children.Add(button);
            }

            var railBorder = new Border
            {
                Width = 238, Background = new SolidColorBrush(Color.Parse("#F8FAFD")),
                BorderBrush = new SolidColorBrush(Color.Parse("#E4EAF1")),
                BorderThickness = new Thickness(0, 0, 1, 0), Child = rail
            };
            var surface = new Grid { ColumnDefinitions = new ColumnDefinitions("238,*"), Children = { railBorder, pageHost } };
            Grid.SetColumn(pageHost, 1);
            SelectPage(initialIndex);
            return (surface, SelectPage);
        }

        var creatorWorkspace = BuildWorkspace(creatorPages, 0);
        var websiteWorkspaceNavigation = BuildWorkspace(websitePages, 0);
        Action<int> selectCreatorPage = creatorWorkspace.Select;
        Action<int> selectWebsitePage = websiteWorkspaceNavigation.Select;
        var setupGuide = new Border
        {
            Margin = new Thickness(12, 10, 12, 4), Padding = new Thickness(12, 8),
            CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Color.Parse("#E1E8F0")),
            Background = new SolidColorBrush(Color.Parse("#FAFBFD")),
            Child = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children =
            {
                new TextBlock { Text = "SETUP", FontSize = 10, FontWeight = FontWeight.Bold,
                    Foreground = new SolidColorBrush(Color.Parse("#718096")), VerticalAlignment = VerticalAlignment.Center },
                (_setupProgress = new TextBlock { Text = "1 · Connect and verify the website. Other settings can be prepared independently.",
                    FontSize = 12, FontWeight = FontWeight.Medium, TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center })
            }}
        };
        var websiteWorkspace = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), Children = { setupGuide, websiteWorkspaceNavigation.Surface } };
        Grid.SetRow(websiteWorkspaceNavigation.Surface, 1);

        // Make the two work areas unmistakable. These large, descriptive selectors
        // remain visible above the workspace instead of relying on compact tab labels.
        var creatorButton = new Button
        {
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            MinHeight = 68, Padding = new Thickness(16, 10),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10),
            Content = new StackPanel { Spacing = 3, Children =
            {
                new TextBlock { Text = "CREATOR  ·  THIS COMPUTER", FontSize = 14, FontWeight = FontWeight.Bold },
                new TextBlock { Text = "Create your signing key, sign files and review publishing activity.", FontSize = 11, TextWrapping = Avalonia.Media.TextWrapping.Wrap, Opacity = 0.82 }
            }}
        };
        var websiteButton = new Button
        {
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            MinHeight = 68, Padding = new Thickness(16, 10),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10),
            Content = new StackPanel { Spacing = 3, Children =
            {
                new TextBlock { Text = "WEBSITE  ·  WHAT VISITORS SEE", FontSize = 14, FontWeight = FontWeight.Bold },
                new TextBlock { Text = "Connect your website, choose visitor options and manage published content.", FontSize = 11, TextWrapping = Avalonia.Media.TextWrapping.Wrap, Opacity = 0.82 }
            }}
        };
        var topNavigation = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            ColumnSpacing = 12,
            Margin = new Thickness(14, 12, 14, 8),
            Children = { creatorButton, websiteButton }
        };
        Grid.SetColumn(websiteButton, 1);

        var workspaceContent = new Grid
        {
            Children = { creatorWorkspace.Surface, websiteWorkspace },
            ClipToBounds = true
        };
        void ShowWorkspace(bool showCreator)
        {
            creatorWorkspace.Surface.IsVisible = showCreator;
            websiteWorkspace.IsVisible = !showCreator;
            creatorButton.Background = new SolidColorBrush(Color.Parse(showCreator ? "#E8F0FC" : "#F8FAFD"));
            creatorButton.BorderBrush = new SolidColorBrush(Color.Parse(showCreator ? "#8FB5E8" : "#E1E8F0"));
            creatorButton.Foreground = new SolidColorBrush(Color.Parse(showCreator ? "#174A8B" : "#334155"));
            websiteButton.Background = new SolidColorBrush(Color.Parse(showCreator ? "#F8FAFD" : "#E8F0FC"));
            websiteButton.BorderBrush = new SolidColorBrush(Color.Parse(showCreator ? "#E1E8F0" : "#8FB5E8"));
            websiteButton.Foreground = new SolidColorBrush(Color.Parse(showCreator ? "#334155" : "#174A8B"));
        }
        creatorButton.Click += (_, _) => ShowWorkspace(true);
        websiteButton.Click += (_, _) => ShowWorkspace(false);
        ShowWorkspace(false); // Open on the Website workspace by default.

        var footer = new DockPanel { LastChildFill = true, Margin = new Thickness(14, 8, 14, 12) };
        var closeButton = new Button { Content = "Close", HorizontalAlignment = HorizontalAlignment.Right, MinWidth = 90 };
        closeButton.Click += (_, _) => Close();
        DockPanel.SetDock(closeButton, Dock.Right);
        footer.Children.Add(closeButton);
        footer.Children.Add(_statusToast);
        Content = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto"),
            Children = { topNavigation, workspaceContent, footer }
        };
        Grid.SetRow(workspaceContent, 1);
        Grid.SetRow(footer, 2);
        if (!string.IsNullOrWhiteSpace(requestedTab))
        {
            var isCreator = requestedTab is "Owner key" or "Sign configuration" or "Security" or "Deployment history" or "Activity" or "Workflows";
            ShowWorkspace(isCreator);
            if (isCreator)
            {
                selectCreatorPage(requestedTab switch
                {
                    "Sign configuration" => 1,
                    "Deployment history" or "Activity" => 2,
                    _ => 0
                });
            }
            else
            {
                selectWebsitePage(requestedTab switch
                {
                    "Website setup" or "Deployment" => 0,
                    "Web settings" or "Website & sign-in" => 1,
                    "Advertising" => 2,
                    "Providers" => 3,
                    "Published exams" => 4,
                    "Shared data" => 5,
                    _ => 0
                });
            }
        }

        RefreshWorkflowAccess();
        if (!string.IsNullOrWhiteSpace(store.LastLoadError))
            SetStatus(store.LastLoadError + " Check the local settings file and encryption key before reconnecting.", warning: true);
    }

    private void RefreshWorkflowAccess()
    {
            if (ownerSigningView is null)
                return;

            var currentSettings = Read();
            var deploymentVerified = currentSettings.IsDeploymentComplete
                && string.Equals(_verifiedTargetFingerprint, GetTargetFingerprint(currentSettings), StringComparison.Ordinal);
            var githubDeployment = deploymentVerified
                && string.Equals(currentSettings.DeploymentProvider, "GitHub", StringComparison.OrdinalIgnoreCase);
            var ownerKeyReady = new ConfigurationSigningService().HasKey;

            if (_setupProgress is not null)
                _setupProgress.Text = deploymentVerified
                    ? "1 · Website connected and verified. Continue with visitor experience or website content."
                    : "1 · Connect and verify the website. You can prepare the other sections while connection is pending.";

            // Navigation stays open: prerequisites apply to publishing actions, not to browsing or preparing settings.
            visitorTab.IsEnabled = true;
            signInTab.IsEnabled = true;
            contentTab.IsEnabled = true;
            advertisingTab.IsEnabled = true;
            signConfigurationTab.IsEnabled = true;

            var capabilities = _providerFactory.Create(currentSettings).Capabilities;
            if (_publishSignIn is not null)
                _publishSignIn.IsEnabled = githubDeployment && capabilities.WebsiteSettings;
            if (_publishAdvertising is not null)
                _publishAdvertising.IsEnabled = githubDeployment && ownerKeyReady && capabilities.AdvertisingSettings;

            // Each action waits only for the capability and prerequisite it actually needs.
            var canManageExams = deploymentVerified && capabilities.PublishedExamManagement;
            _refreshPublished.IsEnabled = canManageExams;
            _duplicatePublished.IsEnabled = canManageExams;
            _removePublished.IsEnabled = canManageExams;
            _publishedList.IsEnabled = canManageExams;
            _clearCatalog.IsEnabled = deploymentVerified && capabilities.SharedWebsiteData;
            _publish.IsEnabled = deploymentVerified;
    }

    private static Border CreateWorkflowCard(string number, string title, string relationship, string sequence, string webEffect, string actionText, Action action)
    {
        var badge = new Border
        {
            Width = 42, Height = 42, CornerRadius = new CornerRadius(12),
            Background = new SolidColorBrush(Color.Parse("#EAF2FF")),
            Child = new TextBlock { Text = number, FontSize = 15, FontWeight = FontWeight.Bold,
                Foreground = new SolidColorBrush(Color.Parse("#2456A6")),
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center }
        };
        var heading = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
        heading.Children.Add(new TextBlock { Text = title, FontSize = 16, FontWeight = FontWeight.SemiBold, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center });
        var tag = new Border { Padding = new Thickness(8, 4), CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(Color.Parse("#F1F5F9")),
            Child = new TextBlock { Text = relationship, FontSize = 10, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(Color.Parse("#475569")) } };
        Grid.SetColumn(tag, 1); heading.Children.Add(tag);
        var body = new StackPanel { Spacing = 8 };
        body.Children.Add(heading);
        body.Children.Add(new TextBlock { Text = sequence, TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(Color.Parse("#315B91")) });
        body.Children.Add(new TextBlock { Text = webEffect, TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontSize = 12, Opacity = 0.82 });
        var actionButton = new Button { Content = actionText, MinWidth = 150, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right };
        actionButton.Click += (_, _) => action();
        body.Children.Add(actionButton);
        var layout = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 14 };
        layout.Children.Add(badge); Grid.SetColumn(body, 1); layout.Children.Add(body);
        return new Border { Padding = new Thickness(14), CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Color.Parse("#DCE5EF")), Background = Brushes.White, Child = layout };
    }

    private static Control CreateTabHeader(string glyph, string title)
    {
        var header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7, VerticalAlignment = VerticalAlignment.Center };
        header.Children.Add(new TextBlock
        {
            Text = glyph,
            FontFamily = new FontFamily("Segoe MDL2 Assets"),
            FontSize = 19,
            VerticalAlignment = VerticalAlignment.Center
        });
        header.Children.Add(new TextBlock { Text = title, FontSize = 15, FontWeight = FontWeight.SemiBold,
            VerticalAlignment = VerticalAlignment.Center });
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
        // Use the available horizontal space instead of stacking labels above
        // controls. This keeps the settings form compact and aligned.
        var row = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("190,Auto,*"),
            ColumnSpacing = 10,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            Margin = new Thickness(0, 2, 0, 2)
        };
        var caption = new TextBlock
        {
            Text = label,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        };
        row.Children.Add(caption);
        var helpButton = CreateHelpButton(label, help);
        Grid.SetColumn(helpButton, 1);
        row.Children.Add(helpButton);
        Grid.SetColumn(box, 2);
        box.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;
        row.Children.Add(box);
        panel.Children.Add(row);
    }

    private Control CreateOptionRow(CheckBox option, string helpTitle, string help)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8, Margin = new Thickness(0, 3) };
        row.Children.Add(option);
        var info = CreateHelpButton(helpTitle, help);
        Grid.SetColumn(info, 1);
        row.Children.Add(info);
        return row;
    }

    private Button CreateHelpButton(string title, string help)
    {
        var button = new Button
        {
            Content = "ⓘ",
            Width = 21,
            Height = 21,
            MinWidth = 21,
            MinHeight = 21,
            Padding = new Thickness(0),
            FontSize = 13,
            CornerRadius = new CornerRadius(11),
            Background = new SolidColorBrush(Color.Parse("#EEF4FC")),
            Foreground = new SolidColorBrush(Color.Parse("#52739E")),
            BorderBrush = new SolidColorBrush(Color.Parse("#D8E3F0")),
            BorderThickness = new Thickness(1),
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
        };
        ToolTip.SetTip(button, "More information");
        button.Click += (_, _) => ShowHelpAsync(button, title, help);
        return button;
    }

    private void ShowHelpAsync(Button anchor, string title, string help)
    {
        if (_activeHelpPopup is not null)
            _activeHelpPopup.IsOpen = false;

        var popup = new Popup
        {
            PlacementTarget = anchor,
            Placement = PlacementMode.Bottom,
            HorizontalOffset = 0,
            VerticalOffset = 7,
            IsLightDismissEnabled = true,
            Child = new Border
            {
                MaxWidth = 340,
                Padding = new Thickness(14, 11),
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Color.Parse("#C8D9F5")),
                Background = new SolidColorBrush(Color.Parse("#FFFFFF")),
                BoxShadow = new BoxShadows(new BoxShadow { Blur = 18, Spread = 1, Color = Color.Parse("#260B2447") }),
                Child = new StackPanel
                {
                    Spacing = 5,
                    Children =
                    {
                        new TextBlock { Text = title, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(Color.Parse("#173B70")) },
                        new TextBlock { Text = help, TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontSize = 12, LineHeight = 18, MaxWidth = 310 }
                    }
                }
            }
        };
        _activeHelpPopup = popup;
        popup.Closed += (_, _) =>
        {
            if (ReferenceEquals(_activeHelpPopup, popup))
                _activeHelpPopup = null;
        };
        popup.IsOpen = true;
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
        try { _store.Save(settings); RefreshWorkflowAccess(); SetStatus("Settings saved."); return true; }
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
            RefreshWorkflowAccess();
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
