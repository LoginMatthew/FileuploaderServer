using System.Security.Cryptography;

namespace FileUploaderServer.Services;

public static class HashingPassword
{
    private const int KeySize = 64;
    private const int Iterations = 350_000;

    public static string Hash(string password, out string salt)
    {
        var saltBytes = RandomNumberGenerator.GetBytes(KeySize);
        salt = Convert.ToHexString(saltBytes);

        return Convert.ToHexString(DeriveKey(password, saltBytes));
    }

    public static bool Verify(string password, string hash, string salt)
    {
        try
        {
            return CryptographicOperations.FixedTimeEquals(
                DeriveKey(password, Convert.FromHexString(salt)), Convert.FromHexString(hash));
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static byte[] DeriveKey(string password, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA512, KeySize);
}
