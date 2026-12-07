using Avalonia.Controls;
using Avalonia.Platform.Storage;
using OpenExamSuite.Creator.Services;

namespace OpenExamSuite.Creator.Views;

public partial class ConfigurationSigningWindow : Window
{
    private readonly ConfigurationSigningService _signer = new();

    public ConfigurationSigningWindow()
    {
        InitializeComponent();
        RefreshKeyStatus();
    }

    private void RefreshKeyStatus()
    {
        KeyStatus.Text = _signer.HasKey ? "Owner signing key is ready." : "Owner signing key not initialized.";
        KeyPath.Text = $"Private key location: {_signer.KeyLocation}";
        CreateKeyButton.Content = _signer.HasKey ? "Rotate owner key" : "Create owner key";
    }

    private async void CreateKey_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_signer.HasKey)
        {
            var confirm = await new Window
            {
                Title = "Confirm key rotation", Width = 420, Height = 170,
                Content = new StackPanel { Margin = new Avalonia.Thickness(18), Spacing = 12,
                    Children = { new TextBlock { Text = "Rotating the key invalidates configurations signed with the previous key. Continue?" },
                        new Button { Content = "Continue", HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right } } }
            }.ShowDialog<bool>(this);
            if (!confirm) return;
        }
        try { _signer.CreateOrRotateKey(); RefreshKeyStatus(); StatusText.Text = "Private key created and protected for this Windows account."; }
        catch (Exception ex) { StatusText.Text = ex.Message; }
    }

    private async void BrowseInput_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Select readable appsettings.json", AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("JSON") { Patterns = ["*.json"] }]
        });
        if (files.Count > 0) InputPath.Text = files[0].TryGetLocalPath() ?? files[0].Path.LocalPath;
        if (string.IsNullOrWhiteSpace(OutputPath.Text) && !string.IsNullOrWhiteSpace(InputPath.Text))
            OutputPath.Text = Path.Combine(Path.GetDirectoryName(InputPath.Text)!, "appsettings.signed.json");
    }

    private async void BrowseOutput_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save signed configuration", SuggestedFileName = "appsettings.signed.json",
            FileTypeChoices = [new FilePickerFileType("JSON") { Patterns = ["*.json"] }]
        });
        if (file != null) OutputPath.Text = file.TryGetLocalPath() ?? file.Path.LocalPath;
    }

    private async void ExportPublicKey_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (!_signer.HasKey) { StatusText.Text = "Create the owner key first."; return; }
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export public verification key", SuggestedFileName = "configuration-public.pem",
            FileTypeChoices = [new FilePickerFileType("PEM") { Patterns = ["*.pem"] }]
        });
        if (file == null) return;
        try { _signer.ExportPublicKey(file.TryGetLocalPath() ?? file.Path.LocalPath); StatusText.Text = "Public key exported. It is safe to publish."; }
        catch (Exception ex) { StatusText.Text = ex.Message; }
    }

    private void Sign_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(InputPath.Text) || string.IsNullOrWhiteSpace(OutputPath.Text))
                throw new InvalidOperationException("Select both the input and output files.");
            _signer.SignConfiguration(InputPath.Text, OutputPath.Text);
            StatusText.Text = "Configuration signed successfully.";
        }
        catch (Exception ex) { StatusText.Text = ex.Message; }
    }

    private void Close_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => Close();
}