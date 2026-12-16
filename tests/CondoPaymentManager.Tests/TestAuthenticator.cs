using System;
using System.Security.Cryptography;

// RFC 6238 test client shared with the isolated Compose smoke test.
public static class TestAuthenticator
{
    public static string Code(string secret, int offset)
    {
        var key = new byte[secret.Length * 5 / 8];
        int bits = 0, buffer = 0, index = 0;
        foreach (var character in secret)
        {
            var value = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567".IndexOf(character);
            if (value < 0) throw new FormatException("Invalid Base32 character.");
            buffer = (buffer << 5) | value;
            bits += 5;
            if (bits >= 8)
            {
                bits -= 8;
                key[index++] = (byte)(buffer >> bits);
            }
        }

        var counter = BitConverter.GetBytes(DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30 + offset);
        if (BitConverter.IsLittleEndian) Array.Reverse(counter);
        using (var hmac = new HMACSHA1(key))
        {
            var digest = hmac.ComputeHash(counter);
            var position = digest[19] & 15;
            var number = (digest[position] & 127) << 24 | digest[position + 1] << 16 |
                digest[position + 2] << 8 | digest[position + 3];
            return (number % 1000000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
