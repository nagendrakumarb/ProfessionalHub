using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using OpenExamSuite.Creator.Services;

namespace OpenExamSuite.Creator.Views;

public partial class ConfigurationSigningView : UserControl
{
    private readonly ConfigurationSigningService _signer = new();

    public event EventHandler? OwnerKeyStateChanged;
    private Popup? _activeHelpPopup;

    public ConfigurationSigningView(bool showKeyTools = true)
    {
        InitializeComponent();
        OwnerPanel.IsVisible = showKeyTools;
        SigningPanel.IsVisible = !showKeyTools;
        RefreshKeyStatus();
    }


    private void OwnerHelp_Click(object? sender, RoutedEventArgs e) =>
        ShowHelp(sender, "Owner signing key", "Create one owner key for this Windows account. Export the public key and configure the website to use it when verifying signed settings. Keep the private key private; it is not uploaded or included in published files.");

    private void KeyProtectionHelp_Click(object? sender, RoutedEventArgs e) =>
        ShowHelp(sender, "Private key protection", "The private key is protected with Windows DPAPI for the current Windows user and remains on this computer. The public key is safe to distribute. If you move Creator to another Windows account or computer, create and configure a new owner key.");

    private void SigningHelp_Click(object? sender, RoutedEventArgs e) =>
        ShowHelp(sender, "Sign website configuration", "Select the readable appsettings.json file and choose where to save appsettings.signed.json. The settings remain readable; the digital signature lets the website verify that the file was signed by your owner key. Publish the signed file together with the matching public key.");

    private void ShowHelp(object? sender, string title, string message)
    {
        if (sender is not Button anchor) return;
        if (_activeHelpPopup is not null)
            _activeHelpPopup.IsOpen = false;

        var popup = new Popup
        {
            PlacementTarget = anchor,
            Placement = PlacementMode.Bottom,
            VerticalOffset = 7,
            IsLightDismissEnabled = true,
            Child = new Border
            {
                MaxWidth = 330,
                Padding = new Avalonia.Thickness(14, 11),
                CornerRadius = new Avalonia.CornerRadius(10),
                BorderThickness = new Avalonia.Thickness(1),
                BorderBrush = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#C8D9F5")),
                Background = Avalonia.Media.Brushes.White,
                BoxShadow = new Avalonia.Media.BoxShadows(new Avalonia.Media.BoxShadow { Blur = 18, Spread = 1, Color = Avalonia.Media.Color.Parse("#260B2447") }),
                Child = new StackPanel
                {
                    Spacing = 5,
                    Children =
                    {
                        new TextBlock { Text = title, FontWeight = Avalonia.Media.FontWeight.SemiBold, Foreground = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#173B70")) },
                        new TextBlock { Text = message, TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontSize = 12, LineHeight = 18, MaxWidth = 300 }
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

    private void RefreshKeyStatus()
    {
        KeyStatus.Text = _signer.HasKey ? "Owner signing key is ready." : "Owner signing key not initialized.";
        CreateKeyButton.Content = _signer.HasKey ? "Owner key already created" : "Create owner key";
        CreateKeyButton.IsEnabled = !_signer.HasKey;
    }

    private void CreateKey_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            _signer.CreateOrRotateKey();
            RefreshKeyStatus();
            OwnerKeyStateChanged?.Invoke(this, EventArgs.Empty);
            StatusText.Text = "Private key created and protected for this Windows account.";
        }
        catch (Exception ex) { StatusText.Text = ex.Message; }
    }

    private async void BrowseInput_Click(object? sender, RoutedEventArgs e)
    {
        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage is null) return;
        var files = await storage.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
        {
            Title = "Select readable appsettings.json", AllowMultiple = false,
            FileTypeFilter = [new Avalonia.Platform.Storage.FilePickerFileType("JSON") { Patterns = ["*.json"] }]
        });
        if (files.Count > 0) InputPath.Text = GetLocalPath(files[0]);
        if (string.IsNullOrWhiteSpace(OutputPath.Text) && !string.IsNullOrWhiteSpace(InputPath.Text))
            OutputPath.Text = Path.Combine(Path.GetDirectoryName(InputPath.Text)!, "appsettings.signed.json");
    }

    private async void BrowseOutput_Click(object? sender, RoutedEventArgs e)
    {
        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage is null) return;
        var file = await storage.SaveFilePickerAsync(new Avalonia.Platform.Storage.FilePickerSaveOptions
        {
            Title = "Save signed configuration", SuggestedFileName = "appsettings.signed.json",
            FileTypeChoices = [new Avalonia.Platform.Storage.FilePickerFileType("JSON") { Patterns = ["*.json"] }]
        });
        if (file != null) OutputPath.Text = GetLocalPath(file);
    }

    private async void ExportPublicKey_Click(object? sender, RoutedEventArgs e)
    {
        if (!_signer.HasKey) { StatusText.Text = "Create the owner key first."; return; }
        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage is null) return;
        var file = await storage.SaveFilePickerAsync(new Avalonia.Platform.Storage.FilePickerSaveOptions
        {
            Title = "Export public verification key", SuggestedFileName = "configuration-public.pem",
            FileTypeChoices = [new Avalonia.Platform.Storage.FilePickerFileType("PEM") { Patterns = ["*.pem"] }]
        });
        if (file == null) return;
        try { _signer.ExportPublicKey(GetLocalPath(file)); StatusText.Text = "Public key exported. It is safe to publish."; }
        catch (Exception ex) { StatusText.Text = ex.Message; }
    }

    private static string GetLocalPath(IStorageFile file)
    {
        if (!file.Path.IsFile)
            throw new InvalidOperationException("The selected location is not a local file path.");
        return file.Path.LocalPath;
    }

    private void Sign_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (!_signer.HasKey) throw new InvalidOperationException("Create the owner key first.");
            if (string.IsNullOrWhiteSpace(InputPath.Text) || string.IsNullOrWhiteSpace(OutputPath.Text))
                throw new InvalidOperationException("Select both the input and output files.");
            _signer.SignConfiguration(InputPath.Text, OutputPath.Text);
            StatusText.Text = "Configuration signed successfully. Publish the signed file and the matching public key.";
        }
        catch (Exception ex) { StatusText.Text = ex.Message; }
    }
}