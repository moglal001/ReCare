using System.Security.Cryptography;

namespace UsedMedicalDevicesMarketplace.Services;

/// <summary>
/// PBKDF2-SHA256 password hashing. Stored format:
/// PBKDF2-SHA256$10000$&lt;base64 salt&gt;$&lt;base64 hash&gt;
/// Demo accounts (seed + SQL script) all share the fixed hash below for
/// password "Demo@1234" so both seeding paths produce identical logins.
/// NEVER store or accept card data here — payments are simulated (see MockPaymentService).
/// </summary>
public static class PasswordHasher
{
    public const string DemoPassword = "Demo@1234";

    // PBKDF2-SHA256, 10000 iterations, salt "DemoSalt-UsedMedDevices-2026!", password "Demo@1234".
    public const string DemoPasswordHash =
        "PBKDF2-SHA256$10000$RGVtb1NhbHQtVXNlZE1lZERldmljZXMtMjAyNiE=$QDU80ErvKE6KIs03Dz276QxGogtneZAUptAL5OnrF98=";

    private const int Iterations = 10000;
    private const int SaltSize = 32;
    private const int HashSize = 32;

    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);
        return $"PBKDF2-SHA256${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public static bool Verify(string password, string stored)
    {
        try
        {
            var parts = stored.Split('$');
            if (parts.Length != 4 || parts[0] != "PBKDF2-SHA256") return false;
            var iterations = int.Parse(parts[1]);
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch
        {
            return false;
        }
    }
}
