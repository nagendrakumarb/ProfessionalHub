using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Animation;
using Avalonia.Layout;
using Avalonia.Media;
using OpenExamSuite.Creator.Services;
using OpenExamSuite.Creator.Views;
using Avalonia.Threading;
using Avalonia.Styling;
using Avalonia.Platform.Storage;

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
    private readonly HashSet<string> _allowedGitHubRepositories = new(StringComparer.OrdinalIgnoreCase);
    private readonly DeploymentProviderFactory _providerFactory = new();
    private readonly DeploymentHistoryStore _historyStore = new();
    private readonly ListBox _deploymentHistoryList = new() { MinHeight = 300 };
    private readonly TextBlock _historyTotal = new() { Text = "0", FontSize = 23, FontWeight = FontWeight.Bold };
    private readonly TextBlock _historySuccessful = new() { Text = "0", FontSize = 23, FontWeight = FontWeight.Bold };
    private readonly TextBlock _historyFailed = new() { Text = "0", FontSize = 23, FontWeight = FontWeight.Bold };
    private string? _file;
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
    private readonly Button _chooseExamAction = new() { Content = "Choose an exam…", HorizontalContentAlignment = HorizontalAlignment.Left };
    private readonly Button _publishWebsiteAction = new() { Content = "Publish website changes", HorizontalContentAlignment = HorizontalAlignment.Left };
    private readonly Button _publishProvidersAction = new() { Content = "Publish provider catalogue", HorizontalContentAlignment = HorizontalAlignment.Left };
    private readonly Popup _publishMenuPopup = new() { Placement = PlacementMode.Bottom, IsLightDismissEnabled = true };
    private ProviderManagementView? _providerManagementView;
    private TextBlock? _examSelectionLabel;
    private string _deployedWebsiteSettingsFingerprint = "";
    private GitHubPublishSettings? _publishedWebsiteSettingsBaseline;
    private TextBlock? _pendingChangesLabel;
    private Button? _resetWebsiteChanges;
    private TextBlock? _setupProgress;
    private readonly Button _clearCatalog = new() { Content = "Clear shared job snapshot" };
    private readonly ListBox _publishedList = new() { MaxHeight = 220 };
    private readonly TextBlock _publishedEmpty = new() { Text = "No exams have been published yet.", IsVisible = false, Margin = new Thickness(4, 8), FontStyle = Avalonia.Media.FontStyle.Italic };
    private readonly Button _refreshPublished = new() { Content = "Refresh list" };
    private readonly Button _duplicatePublished = new() { Content = "Duplicate selected" };
    private readonly Button _removePublished = new() { Content = "Remove selected" };
    private TabControl? rootTabs;
    private TabControl? creatorTabs;
    private TabControl? websiteTabs;
    private readonly List<(Control Section, Button Override)> _prerequisiteSections = [];
    private readonly HashSet<Control> _manuallyEnabledSections = [];
    private readonly List<Control> _connectionRequiredSections = [];

    public GitHubPublishDialog(GitHubSettingsStore store, GitHubPublisher publisher, string? file, string? selectedTab = null)
    {
        RemoveLegacyOwnerSigningMaterial();
        _store = store; _publisher = publisher; _file = file;
        Title = string.IsNullOrWhiteSpace(file) ? "Published Site & Visitor Settings" : "Publish exam to GitHub";
        Width = 1040; Height = 760; MinWidth = 900; MinHeight = 640; CanResize = true;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var settings = store.Load();
        _deploymentProvider.SelectedItem = string.Equals(settings.DeploymentProvider, "AzureDevOps", StringComparison.OrdinalIgnoreCase) ? "Azure DevOps" : "GitHub";
        _azureOrganization.Text = settings.AzureOrganization; _azureProject.Text = settings.AzureProject; _azureRepository.Text = settings.AzureRepository;
        _owner.Text = settings.Owner; _azureBranch.Text = settings.Branch;
        _savedRepositoryFullName = string.IsNullOrWhiteSpace(settings.Owner) || string.IsNullOrWhiteSpace(settings.Repo) ? "" : $"{settings.Owner}/{settings.Repo}";
        foreach (var allowedRepository in settings.AllowedGitHubRepositories) _allowedGitHubRepositories.Add(allowedRepository);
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
        _publishedWebsiteSettingsBaseline = Read();
        _deployedWebsiteSettingsFingerprint = GetWebsiteSettingsFingerprint(_publishedWebsiteSettingsBaseline);
        foreach (var field in new[] { _owner, _path, _token, _azureToken, _azureOrganization, _azureProject, _azureRepository, _azureBranch })
            field.TextChanged += (_, _) => { _verifiedTargetFingerprint = null; RefreshWorkflowAccess(); };
        foreach (var field in new[] { _googleClientId, _adsPublisher, _adsDashboard, _adsLearning, _adsPractice })
            field.TextChanged += (_, _) => RefreshWorkflowAccess();
        foreach (var option in new[] { _showCorrectionOptions, _showJobMatchImprovements, _adsEnabled, _adsApproved, _adsVerification })
        {
            option.Checked += (_, _) => RefreshWorkflowAccess();
            option.Unchecked += (_, _) => RefreshWorkflowAccess();
        }
        _repo.SelectionChanged += async (_, _) => { if (!_settingRepositorySelection) await OnGitHubRepositorySelectedAsync(); RefreshWorkflowAccess(); };
        _branch.SelectionChanged += (_, _) => { _verifiedTargetFingerprint = null; RefreshWorkflowAccess(); };

        var save = new Button { Content = "Save settings" };
        var disconnect = new Button { Content = "Disconnect & clear saved token" };
        var testConnection = new Button { Content = "Connect & load repositories" };
        var close = new Button { Content = "Close" };
        var manageAllowedRepositories = new Button { Content = "Choose permitted repositories…" };
        manageAllowedRepositories.Click += async (_, _) => await ManageAllowedGitHubRepositoriesAsync();
        _publish.Content = "Publish selected exam";
        _publish.IsVisible = true;
        _publish.IsEnabled = !string.IsNullOrWhiteSpace(file);
        _chooseExamAction.Click += async (_, _) => { _publishMenuPopup.IsOpen = false; await ChooseExamFileAsync(); };
        _publish.Click += async (_, _) => { _publishMenuPopup.IsOpen = false; await PublishAsync(); };
        _publishWebsiteAction.Click += async (_, _) => { _publishMenuPopup.IsOpen = false; await PublishWebsiteChangesAsync(); };
        _publishProvidersAction.Click += async (_, _) =>
        {
            _publishMenuPopup.IsOpen = false;
            if (_providerManagementView is not null)
            {
                if (rootTabs is not null) rootTabs.SelectedIndex = 1;
                if (websiteTabs is not null) websiteTabs.SelectedIndex = 3;
                await _providerManagementView.PublishCatalogueFromCentralAsync();
            }
        };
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
                    var discoveredRepositories = await _repositoryCatalog.ListRepositoriesAsync(_token.Text ?? "");
                    _repositoryOptions = _allowedGitHubRepositories.Count == 0 ? discoveredRepositories : discoveredRepositories.Where(x => _allowedGitHubRepositories.Contains(x.FullName)).ToArray();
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
        _clearCatalog.Click += async (_, _) => await ClearJobCatalogAsync();
        Opened += (_, _) => RefreshDeploymentHistory();
        _refreshPublished.Click += async (_, _) => await RefreshPublishedAsync();
        _duplicatePublished.Click += async (_, _) => await DuplicatePublishedAsync();
        _removePublished.Click += async (_, _) => await RemovePublishedAsync();
        Opened += async (_, _) =>
        {
            await RestoreAndVerifySavedGitHubTargetAsync();
            if (Read().IsComplete && string.Equals(Read().DeploymentProvider, "GitHub", StringComparison.OrdinalIgnoreCase))
                await RefreshPublishedAsync(saveFirst: false);
        };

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
        var deploymentTab = new TabItem { Header = CreateTabHeader("\uE713", "Connect website & choose where it publishes") };
        var requestedTab = selectedTab;

        var repositorySection = CreateSection("Connect the website repository",
            "This is the required deployment connection. Choose one provider, authenticate, select the website repository and branch, set the exam folder, then verify the exact target.");
        var repositoryFields = (Panel)repositorySection.Child!;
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
        AddField(githubTargetFields, "Website repository", _repo, "Select a repository permitted in this Creator profile. GitHub may also list public repositories not selected for your fine-grained token.");
        githubTargetFields.Children.Add(manageAllowedRepositories);
        githubTargetFields.Children.Add(new TextBlock { Text = "Limit this list to repositories selected when creating your GitHub token.", TextWrapping = TextWrapping.Wrap, Opacity = 0.72, FontSize = 12 });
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
        repositoryFields.Children.Add(githubActions);

        var googleSignInSection = CreateSection("Google account sign-in",
            "Connect your website to Google Identity so visitors can sign in with their Google account. This is optional and is NOT needed to publish or use the website's public pages. Enter a Google OAuth Web application Client ID only if you want to offer Google sign-in. Creator saves it locally and publishes it to the website configuration when you choose Publish Google sign-in.");
        var googleSignInFields = (Panel)googleSignInSection.Child!;
        AddField(googleSignInFields, "Google OAuth Client ID (Web application)", _googleClientId,
            "A public identifier ending in .apps.googleusercontent.com, created in Google Cloud Console → Google Auth Platform → Clients. It identifies your website to Google; it is not a password or client secret. Leave blank if you do not want Google sign-in.");
        googleSignInFields.Children.Add(new TextBlock
        {
            Text = "Purpose: enables the Google sign-in button and Google authentication for website visitors. It does not control website publishing, visitor permissions, roles or subscriptions.",
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            Opacity = 0.78,
            Margin = new Thickness(0, 4, 0, 8)
        });

        var visitorExperienceSection = CreateSection("Visitor experience options",
            "Choose which optional resume assistance features are displayed to people using the website. These switches only show or hide the corresponding panels; they do not configure sign-in or change who can access the website.");
        var visitorExperienceFields = (Panel)visitorExperienceSection.Child!;
        visitorExperienceFields.Children.Add(CreateOptionRow(_showCorrectionOptions, "Show resume correction options", "Displays the optional resume-correction panel to website visitors."));
        visitorExperienceFields.Children.Add(CreateOptionRow(_showJobMatchImprovements, "Show job-match suggestions", "Displays optional suggestions that help visitors improve how their resume matches a job."));

        var advertisingSection = CreateSection("Advertising & site ownership verification",
            "Optional workflow. Advertising settings are published as a plain JSON configuration under wwwroot/_content/ProfessionalHub.Advertising, and wwwroot/ads.txt is updated when a valid publisher ID is supplied. Live ad placements remain disabled on interactive application routes.");
        _connectionRequiredSections.Add(advertisingSection);
        var advertisingFields = (Panel)advertisingSection.Child!;
        _adsEnabled.IsEnabled = false;
        _adsDashboard.IsEnabled = false;
        _adsLearning.IsEnabled = false;
        _adsPractice.IsEnabled = false;
        advertisingFields.Children.Add(CreateOptionRow(_adsEnabled, "Live ad placements", "Currently disabled by the application publishing policy. This control is intentionally locked; no ad placements are activated."));
        advertisingFields.Children.Add(CreateOptionRow(_adsApproved, "AdSense site approval", "Select only after Google has approved the deployed website."));
        advertisingFields.Children.Add(CreateOptionRow(_adsVerification, "Publish ownership verification", "Publishes the AdSense ownership record and signed verification configuration without creating live ad placements."));
        AddField(advertisingFields, "AdSense publisher ID", _adsPublisher, "Public ID in the format ca-pub- followed by 16 digits. Never enter an account password or secret. A valid ID is required for ownership verification.");

        var historySection = CreateSection("Publishing activity",
            "A polished local record of publishing actions made from this Creator profile. Select an activity to review its destination and result.");
        var historyFields = (Panel)historySection.Child!;
        var historyHeader = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, 16) };
        historyHeader.Children.Add(new StackPanel
        {
            Spacing = 4,
            Children =
            {
                new TextBlock { Text = "Deployment overview", FontSize = 21, FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Color.Parse("#172B4D")) },
                new TextBlock { Text = "Recent publishing results from this computer", FontSize = 12, Foreground = new SolidColorBrush(Color.Parse("#718096")) }
            }
        });
        var refreshHistory = new Button { Content = "↻  Refresh activity", Padding = new Thickness(14, 9), CornerRadius = new CornerRadius(9), VerticalAlignment = VerticalAlignment.Center };
        refreshHistory.Click += (_, _) => RefreshDeploymentHistory();
        Grid.SetColumn(refreshHistory, 1);
        historyHeader.Children.Add(refreshHistory);
        historyFields.Children.Add(historyHeader);

        var metrics = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 12, Margin = new Thickness(0, 0, 0, 18) };
        metrics.Children.Add(CreateHistoryMetric("TOTAL ACTIVITIES", _historyTotal, "#EEF4FF", "#315B91"));
        var completedMetric = CreateHistoryMetric("COMPLETED", _historySuccessful, "#EAF8F0", "#16804A");
        Grid.SetColumn(completedMetric, 1);
        metrics.Children.Add(completedMetric);
        var attentionMetric = CreateHistoryMetric("NEEDS ATTENTION", _historyFailed, "#FFF3E8", "#B45309");
        Grid.SetColumn(attentionMetric, 2);
        metrics.Children.Add(attentionMetric);
        historyFields.Children.Add(metrics);

        var historyContent = new Grid { ColumnDefinitions = new ColumnDefinitions("1.15*,*"), ColumnSpacing = 14 };
        _deploymentHistoryList.ItemTemplate = new FuncDataTemplate<DeploymentHistoryEntry>((entry, _) => BuildHistoryCard(entry), true);
        historyContent.Children.Add(new Border
        {
            Background = new SolidColorBrush(Color.Parse("#FFFFFF")),
            BorderBrush = new SolidColorBrush(Color.Parse("#E4EAF2")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(13),
            Padding = new Thickness(10),
            Child = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new TextBlock { Text = "RECENT ACTIVITY", FontSize = 10, FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Color.Parse("#718096")), Margin = new Thickness(5, 2, 5, 4) },
                    _deploymentHistoryList
                }
            }
        });

        var detailStatusText = new TextBlock { FontSize = 10, FontWeight = FontWeight.Bold };
        var detailStatus = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(9, 5), HorizontalAlignment = HorizontalAlignment.Left, Child = detailStatusText, IsVisible = false };
        var detailAction = new TextBlock { FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(Color.Parse("#344563")), TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        var detailTarget = new TextBlock { FontSize = 12, Foreground = new SolidColorBrush(Color.Parse("#52647A")), TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        var detailTime = new TextBlock { FontSize = 11, Foreground = new SolidColorBrush(Color.Parse("#718096")) };
        var detailMessage = new TextBlock { FontSize = 12, TextWrapping = Avalonia.Media.TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.Parse("#344563")) };
        var detailUrl = new TextBlock { FontSize = 11, TextWrapping = Avalonia.Media.TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.Parse("#2563EB")) };
        var detailStack = new StackPanel
        {
            Spacing = 12,
            Children =
            {
                new TextBlock { Text = "Activity details", FontSize = 17, FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Color.Parse("#172B4D")) },
                detailStatus,
                new TextBlock { Text = "PUBLISHING ACTION", FontSize = 9, FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Color.Parse("#8996A8")) },
                detailAction,
                new TextBlock { Text = "DESTINATION", FontSize = 9, FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Color.Parse("#8996A8")) },
                detailTarget, detailTime,
                new Border { Height = 1, Background = new SolidColorBrush(Color.Parse("#E8EDF4")), Margin = new Thickness(0, 3) },
                new TextBlock { Text = "RESULT DETAILS", FontSize = 9, FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Color.Parse("#8996A8")) },
                detailMessage, detailUrl,
                new TextBlock { Text = "History is stored locally. Live GitHub Actions status is separate.", FontSize = 10, TextWrapping = Avalonia.Media.TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.Parse("#8996A8")) }
            }
        };
        var detailCard = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#FFFFFF")),
            BorderBrush = new SolidColorBrush(Color.Parse("#E4EAF2")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(13),
            Padding = new Thickness(18),
            Child = detailStack
        };
        Grid.SetColumn(detailCard, 1);
        historyContent.Children.Add(detailCard);
        historyFields.Children.Add(historyContent);

        _deploymentHistoryList.SelectionChanged += (_, _) =>
        {
            if (_deploymentHistoryList.SelectedItem is not DeploymentHistoryEntry entry)
            {
                detailAction.Text = "Choose an activity from the list to see its details.";
                detailTarget.Text = detailTime.Text = detailMessage.Text = detailUrl.Text = "";
                detailStatus.IsVisible = false;
                return;
            }
            detailStatus.IsVisible = true;
            detailStatus.Background = new SolidColorBrush(Color.Parse(entry.Partial ? "#FFF3E8" : entry.Success ? "#EAF8F0" : "#FDECEC"));
            detailStatusText.Text = entry.Partial ? "PARTIAL RESULT" : entry.Success ? "COMPLETED" : "FAILED";
            detailStatusText.Foreground = new SolidColorBrush(Color.Parse(entry.Partial ? "#B45309" : entry.Success ? "#16804A" : "#B42318"));
            detailAction.Text = entry.Action;
            detailTarget.Text = $"{entry.Provider}  ·  {entry.Target}\nBranch: {entry.Branch}";
            detailTime.Text = entry.OccurredUtc.ToLocalTime().ToString("dddd, dd MMM yyyy  ·  hh:mm tt");
            detailMessage.Text = entry.Message;
            detailUrl.Text = entry.Url ?? "";
        };
        detailAction.Text = "Choose an activity from the list to see its details.";

        var providersSection = CreateSection("Provider catalogue",
            "Create or update the people and organisations shown in the public provider catalogue. Drafts are local until you publish the catalogue from this section.");
        _providerManagementView = new ProviderManagementView();
        providersSection.Child = _providerManagementView;

        var examsSection = CreateSection("Published exams",
            "These are the exam files listed for candidates by the website exam index. Publishing, duplicating or removing an exam updates the repository files and exam index.");
        _connectionRequiredSections.Add(examsSection);
        var examFields = (Panel)examsSection.Child!;
        examFields.Children.Add(_publishedEmpty);
        examFields.Children.Add(_publishedList);
        examFields.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 10, 0, 0),
            Children = { _refreshPublished, _duplicatePublished, _removePublished }
        });

        var snapshotSection = CreateSection("Shared job data",
            "Removes the packaged wwwroot/data/jobs.json snapshot for all visitors. Live job-source providers remain available.");
        _connectionRequiredSections.Add(snapshotSection);
        var snapshotFields = (Panel)snapshotSection.Child!;
        _clearCatalog.HorizontalAlignment = HorizontalAlignment.Left;
        snapshotFields.Children.Add(_clearCatalog);

        // Creator keeps local publishing history separate from website settings.
        creatorTabs = new TabControl
        {
            TabStripPlacement = Dock.Left,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };
        ApplyPremiumNavigationStyle(creatorTabs);
        creatorTabs.Items.Add(CreateNavigationTab("\uE81C", "Publishing activity", historySection));

        // All published-site features live under the Published Site area.
        // Keep one simple navigation level so users never have to guess
        // whether a feature belongs to Creator or to the published site.
        websiteTabs = new TabControl
        {
            TabStripPlacement = Dock.Left,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };
        ApplyPremiumNavigationStyle(websiteTabs);
        websiteTabs.Items.Add(CreateNavigationTab("\uE713", "Connect & verify website", repositorySection));
        websiteTabs.Items.Add(CreateNavigationTab("\uE774", "Google account sign-in",
            CreatePrerequisiteSection(googleSignInSection, "Configure Google sign-in anyway",
                "You can enter or clear the Google Client ID now. Publishing this setting requires a verified GitHub website connection. Google sign-in itself is optional.")));
        websiteTabs.Items.Add(CreateNavigationTab("\uE8D7", "Visitor experience",
            CreatePrerequisiteSection(visitorExperienceSection, "Configure visitor options anyway",
                "Choose which optional resume assistance panels visitors can see. Publishing these options requires a verified GitHub website connection.")));
        websiteTabs.Items.Add(CreateNavigationTab("\uE8D7", "Advertising & site ownership", advertisingSection));
        websiteTabs.Items.Add(CreateNavigationTab("\uE716", "Provider catalogue",
            CreatePrerequisiteSection(providersSection, "Configure provider catalogue anyway",
                "Prepare provider catalogue changes independently. Publishing still requires a verified website connection."),
            scrollContent: false));
        websiteTabs.Items.Add(CreateNavigationTab("\uE8A5", "Published exams", examsSection));
        websiteTabs.Items.Add(CreateNavigationTab("\uE753", "Shared job data", snapshotSection));

        var setupHelp = CreateHelpButton(
            "Published site setup",
            "Connect and verify the website first. Then configure sign-in, advertising, providers, published exams or shared job data. These are all website settings. Publishing waits for a verified connection.");
        var setupHeading = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        setupHeading.Children.Add(new TextBlock { Text = "Published site setup", FontWeight = FontWeight.SemiBold, FontSize = 13, VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(setupHelp, 1);
        setupHeading.Children.Add(setupHelp);
        var setupGuide = new Border
        {
            Margin = new Thickness(12, 10, 12, 4), Padding = new Thickness(12, 9),
            CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Color.Parse("#DCE5EF")),
            Background = new SolidColorBrush(Color.Parse("#F7FAFE")),
            Child = new StackPanel { Spacing = 5, Children =
            {
                setupHeading,
                (_setupProgress = new TextBlock { Text = "Connect and verify the website. Then configure its visitor settings and other website features in any order. Use Configure Anyway to prepare independent settings before connecting.", FontSize = 12, FontWeight = FontWeight.SemiBold, TextWrapping = Avalonia.Media.TextWrapping.Wrap })
            }}
        };
        var websiteWorkspace = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), Children = { setupGuide, websiteTabs } };
        Grid.SetRow(websiteTabs, 1);

        rootTabs = new TabControl { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
        rootTabs.Items.Add(new TabItem { Header = CreateTabHeader("\uE8D4", "Creator  ·  This computer"), Content = creatorTabs });
        rootTabs.Items.Add(new TabItem { Header = CreateTabHeader("\uE774", "Published Site Settings  ·  Visitor Experience"), Content = websiteWorkspace });

        var resetChanges = new Button { Content = "Reset changes", MinWidth = 120, Padding = new Thickness(13, 9), CornerRadius = new CornerRadius(9) };
        _resetWebsiteChanges = resetChanges;
        resetChanges.Click += (_, _) => ResetWebsiteChanges();
        _pendingChangesLabel = new TextBlock { Text = "No unpublished changes", FontSize = 12, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        _examSelectionLabel = new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(_file) ? "No exam selected" : $"Exam: {Path.GetFileName(_file)}",
            FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Opacity = 0.78,
            TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis, MaxWidth = 220
        };
        var publishMenuButton = new Button
        {
            Content = "Publish  ▾", MinWidth = 150, Padding = new Thickness(16, 9),
            CornerRadius = new CornerRadius(9), FontWeight = FontWeight.SemiBold
        };
        var publishMenuItems = new StackPanel { Spacing = 5, MinWidth = 250 };
        foreach (var action in new[] { _chooseExamAction, _publish, _publishWebsiteAction, _publishProvidersAction })
        {
            action.HorizontalAlignment = HorizontalAlignment.Stretch;
            action.Padding = new Thickness(12, 9);
            action.Background = Brushes.Transparent;
            action.BorderThickness = new Thickness(0);
            publishMenuItems.Children.Add(action);
        }
        _publishMenuPopup.PlacementTarget = publishMenuButton;
        _publishMenuPopup.Placement = PlacementMode.Bottom;
        _publishMenuPopup.Child = new Border
        {
            Padding = new Thickness(7), CornerRadius = new CornerRadius(11),
            Background = new SolidColorBrush(Color.Parse("#FFFFFF")),
            BorderBrush = new SolidColorBrush(Color.Parse("#D8E1ED")),
            BorderThickness = new Thickness(1),
            BoxShadow = new BoxShadows(new BoxShadow { Blur = 18, Spread = 1, Color = Color.Parse("#260B2447") }),
            Child = publishMenuItems
        };
        publishMenuButton.Click += (_, _) => _publishMenuPopup.IsOpen = !_publishMenuPopup.IsOpen;
        var footer = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*,Auto,Auto,Auto"), Margin = new Thickness(14, 8, 14, 12), ColumnSpacing = 10 };
        footer.Children.Add(resetChanges);
        Grid.SetColumn(_pendingChangesLabel, 1);
        footer.Children.Add(_pendingChangesLabel);
        Grid.SetColumn(_examSelectionLabel, 2);
        footer.Children.Add(_examSelectionLabel);
        Grid.SetColumn(_statusToast, 3);
        footer.Children.Add(_statusToast);
        Grid.SetColumn(publishMenuButton, 4);
        footer.Children.Add(publishMenuButton);
        var closeButton = new Button { Content = "Close", HorizontalAlignment = HorizontalAlignment.Right, MinWidth = 90 };
        closeButton.Click += (_, _) => Close();
        Grid.SetColumn(closeButton, 5);
        footer.Children.Add(closeButton);
        Content = new Grid
        {
            RowDefinitions = new RowDefinitions("*,Auto"),
            Children = { rootTabs, footer }
        };
        Grid.SetRow(footer, 1);
        if (!string.IsNullOrWhiteSpace(requestedTab))
        {
            var isCreator = requestedTab is "Security" or "Deployment history" or "Activity" or "Workflows";
            rootTabs.SelectedIndex = isCreator ? 0 : 1;
            if (isCreator)
                creatorTabs.SelectedIndex = 0;
            else
            {
                websiteTabs.SelectedIndex = requestedTab switch
                {
                    "Web settings" or "Website & sign-in" or "Sign-in" => 1,
                    "Advertising" or "Advertising & ownership" => 2,
                    "Providers" or "Provider catalogue" => 3,
                    "Published exams" => 4,
                    "Shared data" => 5,
                    _ => 0
                };
            }
        }
        else if (!string.IsNullOrWhiteSpace(file))
        {
            // When opened with an exam ready to publish, take the user
            // straight to the Published Site tab with the exam selected for the central Publish menu.
            rootTabs.SelectedIndex = 1;
            websiteTabs.SelectedIndex = 0;
        }

        RefreshWorkflowAccess();
        if (!string.IsNullOrWhiteSpace(store.LastLoadError))
            SetStatus(store.LastLoadError + " Check the local settings file and encryption key before reconnecting.", warning: true);
    }

    private static void RemoveLegacyOwnerSigningMaterial()
    {
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "OpenExamSuite", "Creator", "Signing");
        try
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceWarning($"Could not remove obsolete Creator signing material: {ex.Message}");
        }
    }

    private void RefreshWorkflowAccess()
    {
            if (rootTabs is null || websiteTabs is null || creatorTabs is null)
                return;

            var currentSettings = Read();
            var deploymentVerified = currentSettings.IsDeploymentComplete
                && string.Equals(_verifiedTargetFingerprint, GetTargetFingerprint(currentSettings), StringComparison.Ordinal);
            var githubDeployment = deploymentVerified
                && string.Equals(currentSettings.DeploymentProvider, "GitHub", StringComparison.OrdinalIgnoreCase);

            if (_setupProgress is not null)
                _setupProgress.Text = deploymentVerified
                    ? "Website connection verified ✓  You can now configure sign-in, advertising, providers, published exams and shared job data in any order."
                    : "Connect and verify the website. Other website settings remain visible and can be prepared independently using Configure Anyway.";

            foreach (var (section, overrideButton) in _prerequisiteSections)
            {
                var manuallyEnabled = _manuallyEnabledSections.Contains(section);
                section.IsEnabled = deploymentVerified || manuallyEnabled;
                overrideButton.IsVisible = !deploymentVerified && !manuallyEnabled;
            }
            foreach (var section in _connectionRequiredSections)
                section.IsEnabled = deploymentVerified;

            // All destinations remain visible. Independent sections offer an explicit
            // override for local preparation; remote publishing actions remain gated.

            var capabilities = _providerFactory.Create(currentSettings).Capabilities;
            var changedCount = CountWebsiteSettingChanges(currentSettings);
            var hasChanges = changedCount > 0;
            _publishWebsiteAction.IsEnabled = githubDeployment && capabilities.WebsiteSettings && hasChanges;
            _publishWebsiteAction.Content = hasChanges ? $"Publish website changes · {changedCount}" : "Publish website changes";
            _publishProvidersAction.IsEnabled = githubDeployment;
            if (_pendingChangesLabel is not null)
            {
                _pendingChangesLabel.Text = hasChanges ? $"●  {changedCount} setting{(changedCount == 1 ? "" : "s")} modified — not published" : "✓  All website settings are up to date";
                _pendingChangesLabel.Foreground = new SolidColorBrush(Color.Parse(hasChanges ? "#B45309" : "#16804A"));
            }
            if (_resetWebsiteChanges is not null)
                _resetWebsiteChanges.IsEnabled = hasChanges;

            // Each action waits only for the capability and prerequisite it actually needs.
            var canManageExams = deploymentVerified && capabilities.PublishedExamManagement;
            _refreshPublished.IsEnabled = canManageExams;
            _duplicatePublished.IsEnabled = canManageExams;
            _removePublished.IsEnabled = canManageExams;
            _publishedList.IsEnabled = canManageExams;
            _clearCatalog.IsEnabled = deploymentVerified && capabilities.SharedWebsiteData;
            _publish.Content = "Publish selected exam";
            _publish.IsEnabled = deploymentVerified && !string.IsNullOrWhiteSpace(_file);
            _chooseExamAction.IsEnabled = true;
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

    private static void ApplyPremiumNavigationStyle(TabControl navigation)
    {
        navigation.Styles.Add(new Style(selector => selector.OfType<TabItem>())
        {
            Setters =
            {
                new Setter(TemplatedControl.BackgroundProperty, Brushes.Transparent),
                new Setter(TemplatedControl.ForegroundProperty, new SolidColorBrush(Color.Parse("#42536B"))),
                new Setter(TemplatedControl.FontFamilyProperty, new FontFamily("Segoe UI Variable")),
                new Setter(TemplatedControl.FontSizeProperty, 13.5),
                new Setter(TemplatedControl.FontWeightProperty, FontWeight.Medium),
                new Setter(TemplatedControl.PaddingProperty, new Thickness(12, 10)),
                new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(0)),
                new Setter(TemplatedControl.BorderBrushProperty, Brushes.Transparent)
            }
        });

        // Distinct selected and hover states are applied through lightweight
        // classes so the native TabControl keeps ownership of page navigation.
        navigation.Styles.Add(new Style(selector => selector.OfType<TabItem>().Class("nav-selected"))
        {
            Setters =
            {
                new Setter(TemplatedControl.BackgroundProperty, new SolidColorBrush(Color.Parse("#E7F0FF"))),
                new Setter(TemplatedControl.ForegroundProperty, new SolidColorBrush(Color.Parse("#174EA6"))),
                new Setter(TemplatedControl.FontWeightProperty, FontWeight.Bold),
                new Setter(TemplatedControl.BorderBrushProperty, new SolidColorBrush(Color.Parse("#3B82F6"))),
                new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(3, 0, 0, 0))
            }
        });

        navigation.Styles.Add(new Style(selector => selector.OfType<TabItem>().Class("nav-pointer-over"))
        {
            Setters =
            {
                new Setter(TemplatedControl.BackgroundProperty, new SolidColorBrush(Color.Parse("#F1F5FA"))),
                new Setter(TemplatedControl.ForegroundProperty, new SolidColorBrush(Color.Parse("#243B5A")))
            }
        });

        void RefreshSelectedState()
        {
            foreach (var item in navigation.Items.OfType<TabItem>())
            {
                if (item.IsSelected)
                    item.Classes.Add("nav-selected");
                else
                    item.Classes.Remove("nav-selected");
            }
        }

        foreach (var item in navigation.Items.OfType<TabItem>())
        {
            item.PointerEntered += (_, _) => item.Classes.Add("nav-pointer-over");
            item.PointerExited += (_, _) => item.Classes.Remove("nav-pointer-over");
        }

        navigation.SelectionChanged += (_, _) => RefreshSelectedState();
        RefreshSelectedState();
    }

    private static TabItem CreateNavigationTab(string glyph, string title, Control content, bool scrollContent = true)
    {
        var subtitle = title switch
        {
            "Publishing activity" => "Review recent publishing results",
            "Connect & verify website" => "Choose and verify the publish destination",
            "Sign-in & visitor options" => "Control how visitors access exams",
            "Advertising & ownership" => "Manage ownership and ad settings",
            "Provider catalogue" => "Manage available exam providers",
            "Published exams" => "Browse and maintain published exams",
            "Shared job data" => "Manage shared website data",
            _ => "Open this area"
        };
        return new TabItem
        {
            Width = 258,
            Header = CreateNavigationHeader(glyph, title, subtitle),
            Content = scrollContent ? TabScroll(content) : content
        };
    }

    private static Control CreateNavigationHeader(string glyph, string title, string subtitle)
    {
        var icon = new Border
        {
            Width = 34,
            Height = 34,
            CornerRadius = new CornerRadius(10),
            Background = new SolidColorBrush(Color.Parse("#EAF1FB")),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = glyph,
                FontFamily = new FontFamily("Segoe MDL2 Assets"),
                FontSize = 16,
                Foreground = new SolidColorBrush(Color.Parse("#315B91")),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        var labels = new StackPanel
        {
            Spacing = 3,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock
                {
                    Text = title,
                    FontFamily = new FontFamily("Segoe UI Variable"),
                    FontSize = 13,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = new SolidColorBrush(Color.Parse("#23344D")),
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap
                },
                new TextBlock
                {
                    Text = subtitle,
                    FontFamily = new FontFamily("Segoe UI Variable"),
                    FontSize = 10.5,
                    Foreground = new SolidColorBrush(Color.Parse("#718096")),
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap
                }
            }
        };
        var header = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("34,*"),
            ColumnSpacing = 10,
            MinHeight = 48,
            Children = { icon, labels }
        };
        Grid.SetColumn(labels, 1);
        return header;
    }

    private static Control CreateTabHeader(string glyph, string title)
    {
        var header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9, VerticalAlignment = VerticalAlignment.Center };
        header.Children.Add(new Border
        {
            Width = 30,
            Height = 30,
            CornerRadius = new CornerRadius(9),
            Background = new SolidColorBrush(Color.Parse("#EAF1FB")),
            Child = new TextBlock
            {
                Text = glyph,
                FontFamily = new FontFamily("Segoe MDL2 Assets"),
                FontSize = 15,
                Foreground = new SolidColorBrush(Color.Parse("#315B91")),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        });
        header.Children.Add(new TextBlock
        {
            Text = title,
            FontFamily = new FontFamily("Segoe UI Variable"),
            FontSize = 13.5,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.Parse("#23344D")),
            VerticalAlignment = VerticalAlignment.Center
        });
        return header;
    }

    private static ScrollViewer TabScroll(Control content) => new()
    {
        Content = content,
        VerticalScrollBarVisibility = ScrollBarVisibility.Visible,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        IsEnabled = true,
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

    private async Task ManageAllowedGitHubRepositoriesAsync()
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_token.Text))
            {
                SetStatus("Enter your GitHub token and connect before choosing permitted repositories.", warning: true);
                return;
            }

            var allRepositories = await _repositoryCatalog.ListRepositoriesAsync(_token.Text);
            var checks = allRepositories.OrderBy(x => x.FullName, StringComparer.OrdinalIgnoreCase)
                .Select(x => new CheckBox
                {
                    Content = x.FullName,
                    IsChecked = _allowedGitHubRepositories.Count == 0
                        ? string.Equals(x.FullName, _savedRepositoryFullName, StringComparison.OrdinalIgnoreCase)
                        : _allowedGitHubRepositories.Contains(x.FullName),
                    Margin = new Thickness(4, 5)
                }).ToList();

            var list = new StackPanel { Spacing = 2 };
            foreach (var check in checks) list.Children.Add(check);
            var cancel = new Button { Content = "Cancel", MinWidth = 90 };
            var save = new Button { Content = "Save selection", MinWidth = 120 };
            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8 };
            actions.Children.Add(cancel);
            actions.Children.Add(save);
            var content = new StackPanel { Margin = new Thickness(18), Spacing = 12 };
            content.Children.Add(new TextBlock { Text = "Select only repositories included in your fine-grained GitHub token.", FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
            content.Children.Add(new TextBlock { Text = "GitHub may return public repositories even when your token was not granted access to them. This selection controls which repositories Creator offers for publishing.", Opacity = 0.75, TextWrapping = TextWrapping.Wrap });
            content.Children.Add(new Border { Child = new ScrollViewer { Content = list }, Height = 430 });
            content.Children.Add(actions);
            var dialog = new Window
            {
                Title = "Permitted publishing repositories",
                Width = 540,
                Height = 620,
                MinWidth = 420,
                MinHeight = 440,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Content = content
            };
            var accepted = false;
            cancel.Click += (_, _) => dialog.Close();
            save.Click += (_, _) => { accepted = true; dialog.Close(); };
            await dialog.ShowDialog(this);
            if (!accepted) return;

            var selectedRepositories = checks.Where(x => x.IsChecked == true && x.Content is string)
                .Select(x => (string)x.Content!).ToArray();
            if (selectedRepositories.Length == 0)
            {
                SetStatus("Select at least one permitted repository. The existing selection was left unchanged.", warning: true);
                return;
            }

            _allowedGitHubRepositories.Clear();
            foreach (var name in selectedRepositories) _allowedGitHubRepositories.Add(name);
            _repositoryOptions = allRepositories.Where(x => _allowedGitHubRepositories.Contains(x.FullName)).ToArray();
            _repo.ItemsSource = _repositoryOptions.Select(x => x.FullName).ToList();
            _settingRepositorySelection = true;
            if (_repositoryOptions.Any(x => string.Equals(x.FullName, _savedRepositoryFullName, StringComparison.OrdinalIgnoreCase)))
                _repo.SelectedItem = _savedRepositoryFullName;
            else
            {
                _repo.SelectedItem = null;
                _branch.ItemsSource = Array.Empty<string>();
                _branch.SelectedItem = null;
                _owner.Text = "";
            }
            _settingRepositorySelection = false;
            _store.Save(Read());
            RefreshWorkflowAccess();
            SetStatus($"Creator is limited to {_allowedGitHubRepositories.Count} permitted repository/repositories.");
        }
        catch (Exception ex)
        {
            SetStatus($"Could not update permitted repositories: {ex.Message}", warning: true);
        }
    }

    private async Task RestoreAndVerifySavedGitHubTargetAsync()
    {
        var saved = Read();
        if (!string.Equals(saved.DeploymentProvider, "GitHub", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(saved.Token)
            || string.IsNullOrWhiteSpace(saved.Owner)
            || string.IsNullOrWhiteSpace(saved.Repo)
            || string.IsNullOrWhiteSpace(saved.Branch))
        {
            RefreshWorkflowAccess();
            return;
        }

        try
        {
            SetStatus("Restoring the saved GitHub repository and checking its access…", info: true, autoDismiss: false);
            var repositories = await _repositoryCatalog.ListRepositoriesAsync(saved.Token);
            _repositoryOptions = _allowedGitHubRepositories.Count == 0
                ? repositories
                : repositories.Where(x => _allowedGitHubRepositories.Contains(x.FullName)).ToArray();
            _repo.ItemsSource = _repositoryOptions.Select(x => x.FullName).ToList();

            var fullName = $"{saved.Owner}/{saved.Repo}";
            if (!_repositoryOptions.Any(x => string.Equals(x.FullName, fullName, StringComparison.OrdinalIgnoreCase)))
            {
                _verifiedTargetFingerprint = null;
                RefreshWorkflowAccess();
                SetStatus($"The saved repository {fullName} is not available to this token or is not in the permitted repository list. Reconnect and select it again.", warning: true);
                return;
            }

            _settingRepositorySelection = true;
            _repo.SelectedItem = fullName;
            _settingRepositorySelection = false;
            await OnGitHubRepositorySelectedAsync();

            var restored = Read();
            if (!restored.IsComplete)
            {
                _verifiedTargetFingerprint = null;
                RefreshWorkflowAccess();
                SetStatus("The saved repository was restored, but its branch or publishing folder is incomplete. Review the connection settings.", warning: true);
                return;
            }

            var result = await _publisher.TestConnectionAsync(restored);
            _verifiedTargetFingerprint = result.Success ? GetTargetFingerprint(restored) : null;
            RefreshWorkflowAccess();
            SetStatus(result.Message, warning: !result.Success);
        }
        catch (Exception ex)
        {
            _verifiedTargetFingerprint = null;
            RefreshWorkflowAccess();
            SetStatus($"Could not restore and verify the saved GitHub target: {ex.Message}. Open Connect & verify website and reconnect.", warning: true);
        }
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

    private string SavedRepositoryName()
    {
        if (!string.IsNullOrWhiteSpace(_savedRepositoryFullName))
        {
            var parts = _savedRepositoryFullName.Split('/', 2);
            if (parts.Length == 2)
            {
                if (string.IsNullOrWhiteSpace(_owner.Text)) _owner.Text = parts[0];
                return parts[1];
            }
        }
        return _store.Load().Repo;
    }

    private Control CreatePrerequisiteSection(Control section, string overrideText, string explanation)
    {
        var overrideButton = new Button { Content = overrideText, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 8) };
        overrideButton.Click += (_, _) =>
        {
            _manuallyEnabledSections.Add(section);
            section.IsEnabled = true;
            overrideButton.IsVisible = false;
            SetStatus("This section is open for independent preparation. Publishing still requires a verified website connection.", info: true);
        };
        _prerequisiteSections.Add((section, overrideButton));
        // Use a bounded Grid rather than a StackPanel. A StackPanel measures its
        // child vertically with infinite space, which prevents nested pane
        // ScrollViewers (Provider Catalogue) from receiving a viewport height.
        var wrapper = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,*"),
            RowSpacing = 6,
            VerticalAlignment = VerticalAlignment.Stretch
        };
        wrapper.Children.Add(new TextBlock { Text = explanation, TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontSize = 12, Opacity = 0.8 });
        Grid.SetRow(overrideButton, 1);
        wrapper.Children.Add(overrideButton);
        Grid.SetRow(section, 2);
        section.VerticalAlignment = VerticalAlignment.Stretch;
        wrapper.Children.Add(section);
        return wrapper;
    }

    private GitHubPublishSettings Read() => new()
    {
        DeploymentProvider = string.Equals(_deploymentProvider.SelectedItem?.ToString(), "Azure DevOps", StringComparison.OrdinalIgnoreCase) ? "AzureDevOps" : "GitHub",
        AzureOrganization = _azureOrganization.Text?.Trim() ?? "", AzureProject = _azureProject.Text?.Trim() ?? "", AzureRepository = _azureRepository.Text?.Trim() ?? "",
        Owner = _owner.Text?.Trim() ?? "", Repo = SelectedGitHubRepositoryName() is { Length: > 0 } selectedRepository ? selectedRepository : SavedRepositoryName(), Branch = string.Equals(_deploymentProvider.SelectedItem?.ToString(), "Azure DevOps", StringComparison.OrdinalIgnoreCase) ? _azureBranch.Text?.Trim() ?? "" : _branch.SelectedItem as string ?? _store.Load().Branch,
        Path = _path.Text?.Trim() ?? "", Token = (string.Equals(_deploymentProvider.SelectedItem?.ToString(), "Azure DevOps", StringComparison.OrdinalIgnoreCase) ? _azureToken.Text : _token.Text)?.Trim() ?? "",
        GoogleClientId = _googleClientId.Text?.Trim() ?? "",
        AllowedGitHubRepositories = _allowedGitHubRepositories.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(),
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

    private static Control CreateHistoryMetric(string label, TextBlock value, string background, string foreground) =>
        new Border
        {
            Background = new SolidColorBrush(Color.Parse(background)),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(15, 12),
            Child = new StackPanel
            {
                Spacing = 4,
                Children =
                {
                    new TextBlock { Text = label, FontSize = 9, FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Color.Parse(foreground)) },
                    value
                }
            }
        };

    private static Control BuildHistoryCard(DeploymentHistoryEntry entry)
    {
        var good = entry.Success && !entry.Partial;
        var status = entry.Partial ? "PARTIAL" : good ? "SUCCESS" : "FAILED";
        var accent = entry.Partial ? "#B45309" : good ? "#16804A" : "#B42318";
        var statusBadge = new Border
        {
            Background = new SolidColorBrush(Color.Parse(entry.Partial ? "#FFF3E8" : good ? "#EAF8F0" : "#FDECEC")),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(6, 3),
            Child = new TextBlock { Text = status, FontSize = 8, FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Color.Parse(accent)) }
        };
        Grid.SetColumn(statusBadge, 1);
        var heading = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            Children =
            {
                new TextBlock { Text = entry.Action, FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(Color.Parse("#26364B")), TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                statusBadge
            }
        };
        return new Border
        {
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(11, 10),
            Margin = new Thickness(0, 2),
            Background = new SolidColorBrush(Color.Parse("#F8FAFD")),
            BorderBrush = new SolidColorBrush(Color.Parse("#E8EDF4")),
            BorderThickness = new Thickness(1),
            Child = new StackPanel
            {
                Spacing = 5,
                Children =
                {
                    heading,
                    new TextBlock { Text = $"{entry.Provider}  ·  {entry.Target}", FontSize = 10, Foreground = new SolidColorBrush(Color.Parse("#52647A")), TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                    new TextBlock { Text = entry.OccurredUtc.ToLocalTime().ToString("dd MMM yyyy  ·  hh:mm tt"), FontSize = 9, Foreground = new SolidColorBrush(Color.Parse("#8996A8")) }
                }
            }
        };
    }

    private void RefreshDeploymentHistory()
    {
        var entries = _historyStore.Load();
        _deploymentHistoryList.ItemsSource = entries;
        _historyTotal.Text = entries.Count.ToString();
        _historySuccessful.Text = entries.Count(entry => entry.Success && !entry.Partial).ToString();
        _historyFailed.Text = entries.Count(entry => !entry.Success || entry.Partial).ToString();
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

    private async Task ChooseExamFileAsync()
    {
        try
        {
            var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
            if (storage is null)
            {
                SetStatus("The file picker is unavailable in this window.", warning: true);
                return;
            }

            var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Choose an exam to publish",
                AllowMultiple = false,
                FileTypeFilter =
                [
                    new FilePickerFileType("Open Exam files") { Patterns = ["*.oef"] }
                ]
            });

            if (files.Count == 0) return;
            var path = files[0].TryGetLocalPath();
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                SetStatus("Choose a local .oef exam file.", warning: true);
                return;
            }

            _file = path;
            if (_examSelectionLabel is not null) _examSelectionLabel.Text = $"Exam: {Path.GetFileName(path)}";
            RefreshWorkflowAccess();
            SetStatus($"Ready to publish: {Path.GetFileName(path)}", info: true);
        }
        catch (Exception ex)
        {
            SetStatus($"Could not open the exam file: {ex.Message}", warning: true);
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
            SetStatus(result.Success && !result.IsPartial ? $"✓ Exam published successfully.\n{result.Message}" + (result.Url is null ? "" : $"\n{result.Url}") : result.Message + (result.Url is null ? "" : $"\n{result.Url}"), warning: !result.Success || result.IsPartial, autoDismiss: !result.Success || result.IsPartial);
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

    private static string GetWebsiteSettingsFingerprint(DeploymentSettings settings) => string.Join("\n",
        settings.GoogleClientId.Trim(),
        settings.ShowCorrectionOptionsPanel,
        settings.ShowJobMatchImprovementsPanel,
        settings.AdvertisingEnabled,
        settings.AdvertisingSiteApproved,
        settings.AdvertisingVerificationMode,
        settings.AdvertisingPublisherId.Trim(),
        settings.AdvertisingDashboardSlot.Trim(),
        settings.AdvertisingLearningSlot.Trim(),
        settings.AdvertisingPracticeSlot.Trim());

    private void MarkSignInVisitorSettingsPublished(DeploymentSettings settings)
    {
        if (_publishedWebsiteSettingsBaseline is not null)
        {
            _publishedWebsiteSettingsBaseline.GoogleClientId = settings.GoogleClientId;
            _publishedWebsiteSettingsBaseline.ShowCorrectionOptionsPanel = settings.ShowCorrectionOptionsPanel;
            _publishedWebsiteSettingsBaseline.ShowJobMatchImprovementsPanel = settings.ShowJobMatchImprovementsPanel;
        }
        var current = _deployedWebsiteSettingsFingerprint.Split('\n');
        var next = GetWebsiteSettingsFingerprint(settings).Split('\n');
        for (var i = 0; i < Math.Min(3, next.Length); i++) current[i] = next[i];
        _deployedWebsiteSettingsFingerprint = string.Join("\n", current);
    }

    private void MarkAdvertisingSettingsPublished(DeploymentSettings settings)
    {
        if (_publishedWebsiteSettingsBaseline is not null)
        {
            _publishedWebsiteSettingsBaseline.AdvertisingEnabled = settings.AdvertisingEnabled;
            _publishedWebsiteSettingsBaseline.AdvertisingSiteApproved = settings.AdvertisingSiteApproved;
            _publishedWebsiteSettingsBaseline.AdvertisingVerificationMode = settings.AdvertisingVerificationMode;
            _publishedWebsiteSettingsBaseline.AdvertisingPublisherId = settings.AdvertisingPublisherId;
            _publishedWebsiteSettingsBaseline.AdvertisingDashboardSlot = settings.AdvertisingDashboardSlot;
            _publishedWebsiteSettingsBaseline.AdvertisingLearningSlot = settings.AdvertisingLearningSlot;
            _publishedWebsiteSettingsBaseline.AdvertisingPracticeSlot = settings.AdvertisingPracticeSlot;
        }
        var current = _deployedWebsiteSettingsFingerprint.Split('\n');
        var next = GetWebsiteSettingsFingerprint(settings).Split('\n');
        for (var i = 3; i < Math.Min(current.Length, next.Length); i++) current[i] = next[i];
        _deployedWebsiteSettingsFingerprint = string.Join("\n", current);
    }

    private int CountWebsiteSettingChanges(DeploymentSettings current)
    {
        var baseline = _publishedWebsiteSettingsBaseline;
        if (baseline is null) return 0;
        var count = 0;
        if (!string.Equals(current.GoogleClientId, baseline.GoogleClientId, StringComparison.Ordinal)) count++;
        if (current.ShowCorrectionOptionsPanel != baseline.ShowCorrectionOptionsPanel) count++;
        if (current.ShowJobMatchImprovementsPanel != baseline.ShowJobMatchImprovementsPanel) count++;
        if (current.AdvertisingEnabled != baseline.AdvertisingEnabled) count++;
        if (current.AdvertisingSiteApproved != baseline.AdvertisingSiteApproved) count++;
        if (current.AdvertisingVerificationMode != baseline.AdvertisingVerificationMode) count++;
        if (!string.Equals(current.AdvertisingPublisherId, baseline.AdvertisingPublisherId, StringComparison.Ordinal)) count++;
        if (!string.Equals(current.AdvertisingDashboardSlot, baseline.AdvertisingDashboardSlot, StringComparison.Ordinal)) count++;
        if (!string.Equals(current.AdvertisingLearningSlot, baseline.AdvertisingLearningSlot, StringComparison.Ordinal)) count++;
        if (!string.Equals(current.AdvertisingPracticeSlot, baseline.AdvertisingPracticeSlot, StringComparison.Ordinal)) count++;
        return count;
    }

    private void ResetWebsiteChanges()
    {
        var baseline = _publishedWebsiteSettingsBaseline;
        if (baseline is null) return;
        _googleClientId.Text = baseline.GoogleClientId;
        _showCorrectionOptions.IsChecked = baseline.ShowCorrectionOptionsPanel;
        _showJobMatchImprovements.IsChecked = baseline.ShowJobMatchImprovementsPanel;
        _adsEnabled.IsChecked = baseline.AdvertisingEnabled;
        _adsApproved.IsChecked = baseline.AdvertisingSiteApproved;
        _adsVerification.IsChecked = baseline.AdvertisingVerificationMode;
        _adsPublisher.Text = baseline.AdvertisingPublisherId;
        _adsDashboard.Text = baseline.AdvertisingDashboardSlot;
        _adsLearning.Text = baseline.AdvertisingLearningSlot;
        _adsPractice.Text = baseline.AdvertisingPracticeSlot;
        RefreshWorkflowAccess();
        SetStatus("Unpublished website changes have been reset to the last published values.", info: true);
    }

    private async Task PublishWebsiteChangesAsync()
    {
        var current = Read();
        if (!current.IsDeploymentComplete || !string.Equals(_verifiedTargetFingerprint, GetTargetFingerprint(current), StringComparison.Ordinal))
        {
            SetStatus("Connect and verify the website publishing destination before deploying changes.", warning: true);
            return;
        }

        var baseline = _deployedWebsiteSettingsFingerprint;
        var currentFingerprint = GetWebsiteSettingsFingerprint(current);
        if (string.Equals(baseline, currentFingerprint, StringComparison.Ordinal))
        {
            RefreshWorkflowAccess();
            SetStatus("There are no website changes to publish.", info: true);
            return;
        }

        var signInAndVisitorChanged = !string.Equals(
            string.Join("\n", baseline.Split('\n').Take(3)),
            string.Join("\n", currentFingerprint.Split('\n').Take(3)), StringComparison.Ordinal);
        var advertisingChanged = !string.Equals(
            string.Join("\n", baseline.Split('\n').Skip(3)),
            string.Join("\n", currentFingerprint.Split('\n').Skip(3)), StringComparison.Ordinal);

        if (signInAndVisitorChanged)
        {
            await PublishSignInSettingsAsync();
        }
        if (advertisingChanged)
        {
            await PublishAdvertisingSettingsAsync();
            // Each publisher records its result; only mark advertising clean when the operation succeeded.
            // The final fingerprint is updated by the successful publishing method below.
        }
        RefreshWorkflowAccess();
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
            if (result.Success) MarkSignInVisitorSettingsPublished(settings);
            RefreshWorkflowAccess();
            SetStatus(result.Success ? $"✓ Website sign-in and visitor settings published successfully.\n{result.Message}" + (result.Url is null ? "" : $"\n{result.Url}") : result.Message + (result.Url is null ? "" : $"\n{result.Url}"), warning: !result.Success, autoDismiss: !result.Success);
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
        _publish.IsEnabled = false;
        SetStatus("Publishing advertising settings…", info: true, autoDismiss: false);
        try
        {
            var settings = Read();
            var result = await _publisher.PublishAdvertisingSettingsAsync(settings);
            RecordDeployment(settings, "Publish advertising settings", result);
            if (result.Success) MarkAdvertisingSettingsPublished(settings);
            RefreshWorkflowAccess();
            SetStatus(result.Success ? $"✓ Advertising settings published successfully.\n{result.Message}" + (result.Url is null ? "" : $"\n{result.Url}") : result.Message + (result.Url is null ? "" : $"\n{result.Url}"), warning: !result.Success, autoDismiss: !result.Success);
        }
        catch (OperationCanceledException)
        {
            RecordDeployment(Read(), "Publish advertising settings", new DeploymentResult(false, "Publishing was cancelled; verify the remote repository before retrying."));
            SetStatus("Advertising settings publishing was cancelled. Verify the repository before retrying.", warning: true);
        }
        catch (Exception ex)
        {
            RecordDeployment(Read(), "Publish advertising settings", new DeploymentResult(false, ex.Message));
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
            var isEmpty = result.Success && result.Exams.Count == 0;
            _publishedEmpty.IsVisible = isEmpty;
            _publishedList.IsVisible = !isEmpty;
            if (isEmpty)
            {
                _statusToast.IsVisible = false;
                _status.Text = "";
            }
            else
            {
                SetStatus(result.Message, warning: !result.Success);
            }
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
