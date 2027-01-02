using System.Security.Cryptography;
using System.Text;
using PlexTool.Core;

namespace PlexTool.Platform;

/// <summary>
/// Passwords and tokens on disk, encrypted by Windows (DPAPI): only the same user on the same PC can read them. Everything else is as in
/// <see cref="SettingsFile"/>, so a file that can't be read is kept.
/// </summary>
/// <param name="purpose">Text of the app's own. Another program that asks Windows to decrypt the file needs it too. It never changes.</param>
public sealed class ProtectedFile(string path, string purpose, TimeProvider time) : SettingsFile(path, time)
{
    private readonly byte[] _purpose = Encoding.UTF8.GetBytes(purpose);

    /// <summary>A portable copy moves between PCs and can only read what it wrote on the same one, so each user of each PC gets a file.</summary>
    public static string NameFor(Copy copy, string pc, string user) => copy == Copy.Portable
        ? $"secrets-{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{pc}\\{user}".ToUpperInvariant())))[..8]}.dat"
        : "secrets.dat";

    protected override string Decode(byte[] bytes)
    {
        try
        {
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(bytes, _purpose, DataProtectionScope.CurrentUser));
        }
        catch (CryptographicException)
        {
            throw new IOException("Windows can't decrypt it for this user on this PC.");
        }
    }

    protected override byte[] Encode(string text)
    {
        byte[] plain = Encoding.UTF8.GetBytes(text);
        byte[] encrypted = ProtectedData.Protect(plain, _purpose, DataProtectionScope.CurrentUser);
        CryptographicOperations.ZeroMemory(plain);
        return encrypted;
    }
}
