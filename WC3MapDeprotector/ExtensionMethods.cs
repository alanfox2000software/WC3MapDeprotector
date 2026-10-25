using System.Security.Cryptography;

namespace WC3MapDeprotector;

public static class ExtensionMethods
{
    public static string CalculateMD5(this Stream stream)
    {
        using var md5 = MD5.Create();
        return Convert.ToHexString(md5.ComputeHash(stream));
    }

    public static string CalculateMD5(this byte[] byteArray)
    {
        return Convert.ToHexString(MD5.HashData(byteArray));
    }

    public static string TrimStart(this string text, string trim)
    {
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(trim))
        {
            return text;
        }

        if (text.StartsWith(trim))
        {
            return text[trim.Length..];
        }

        return text;
    }

    public static string TrimEnd(this string text, string trim)
    {
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(trim))
        {
            return text;
        }

        if (text.EndsWith(trim))
        {
            return text[..^trim.Length];
        }

        return text;
    }
}