using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using OpenExamSuite.Creator.Services;

namespace OpenExamSuite.Creator.Views;

public partial class ConfigurationSigningView : UserControl
{
    private readonly ConfigurationSigningService _signer = new();

    public ConfigurationSigningView(bool showKeyTools = true)
    {
        InitializeComponent();
        OwnerPanel.IsVisible = showKeyTools;
        SigningPanel.IsVisible = !showKeyTools;
        RefreshKeyStatus();
    }

    private void RefreshKeyStatus()
    {
        KeyStatus.Text = _signer.HasKey ? "Owner signing key is ready." : "Owner signing key not initialized.";
        KeyPath.Text = $"Protected private-key location: {_signer.KeyLocation}";
        CreateKeyButton.Content = _signer.HasKey ? "Owner key already created" : "Create owner key";
        CreateKeyButton.IsEnabled = !_signer.HasKey;
    }

    private void CreateKey_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            _signer.CreateOrRotateKey();
            RefreshKeyStatus();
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