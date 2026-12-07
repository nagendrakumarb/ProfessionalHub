using System.Security.Cryptography;
using System.Text.Json;

namespace OpenExamSuite.Creator.Services;

/// <summary>Owner-side configuration signing. The private key is protected by Windows DPAPI
/// for the current Windows user and is never written to the application/repository folder.</summary>
public sealed class ConfigurationSigningService
{
    private static readonly byte[] Entropy = "OpenExamSuite.ConfigurationSigning.v1"u8.ToArray();
    private readonly string _keyDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "OpenExamSuite", "Creator", "Signing");
    private string PrivateKeyPath => Path.Combine(_keyDirectory, "configuration-private.dpapi");
    private string PublicKeyPath => Path.Combine(_keyDirectory, "configuration-public.pem");

    public bool HasKey => File.Exists(PrivateKeyPath) && File.Exists(PublicKeyPath);
    public string KeyLocation => _keyDirectory;

    public void CreateOrRotateKey()
    {
        Directory.CreateDirectory(_keyDirectory);
        using var rsa = RSA.Create(3072);
        var privateBytes = rsa.ExportPkcs8PrivateKey();
        var protectedBytes = ProtectedData.Protect(privateBytes, Entropy, DataProtectionScope.CurrentUser);
        var publicPem = rsa.ExportSubjectPublicKeyInfoPem();
        var privateTemp = PrivateKeyPath + ".new";
        var publicTemp = PublicKeyPath + ".new";
        try
        {
            File.WriteAllBytes(privateTemp, protectedBytes);
            File.WriteAllText(publicTemp, publicPem);
            File.Move(privateTemp, PrivateKeyPath, true);
            File.Move(publicTemp, PublicKeyPath, true);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(privateBytes);
            if (File.Exists(privateTemp)) File.Delete(privateTemp);
            if (File.Exists(publicTemp)) File.Delete(publicTemp);
        }
    }

    public void ExportPublicKey(string destinationPath)
    {
        EnsureKey();
        File.Copy(PublicKeyPath, destinationPath, true);
    }

    public string ExportPublicKeyPem()
    {
        EnsureKey();
        return File.ReadAllText(PublicKeyPath);
    }

    public byte[] SignConfigurationBytes(byte[] payload)
    {
        EnsureKey();
        using var rsa = LoadPrivateKey();
        var signature = rsa.SignData(payload, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
        var envelope = new
        {
            format = "OpenExamSuite.SignedConfiguration",
            version = 1,
            algorithm = "RSA-PSS-SHA256",
            payload = Convert.ToBase64String(payload),
            signature = Convert.ToBase64String(signature)
        };
        return JsonSerializer.SerializeToUtf8Bytes(envelope, new JsonSerializerOptions { WriteIndented = true });
    }

    public void SignConfiguration(string inputPath, string outputPath)
    {
        EnsureKey();
        var payload = File.ReadAllBytes(inputPath);
        File.WriteAllBytes(outputPath, SignConfigurationBytes(payload));
    }

    private RSA LoadPrivateKey()
    {
        var protectedBytes = File.ReadAllBytes(PrivateKeyPath);
        var privateBytes = ProtectedData.Unprotect(protectedBytes, Entropy, DataProtectionScope.CurrentUser);
        try
        {
            var rsa = RSA.Create();
            rsa.ImportPkcs8PrivateKey(privateBytes, out _);
            return rsa;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(privateBytes);
        }
    }

    private void EnsureKey()
    {
        if (!HasKey)
            throw new InvalidOperationException("Signing key is not initialized. Create the owner key first.");
    }
}
