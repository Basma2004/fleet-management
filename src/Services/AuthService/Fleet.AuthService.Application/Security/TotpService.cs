using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Fleet.AuthService.Application.Security;

public interface ITotpService
{
    string GenerateSecret();
    string BuildOtpAuthUri(string issuer, string email, string base32Secret);
    string ComputeCode(string base32Secret, DateTimeOffset timestamp);
    bool VerifyCode(string base32Secret, string code, DateTimeOffset now);
}

/// <summary>
/// RFC 6238 TOTP (HMAC-SHA1, 6 digits, 30-second step, +/-1 step tolerance).
/// </summary>
public sealed class TotpService : ITotpService
{
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    private const int StepSeconds = 30;
    private const int Digits = 6;

    public string GenerateSecret()
    {
        var bytes = RandomNumberGenerator.GetBytes(20);
        return EncodeBase32(bytes);
    }

    public string BuildOtpAuthUri(string issuer, string email, string base32Secret)
    {
        var escapedIssuer = Uri.EscapeDataString(issuer);
        var escapedLabel = Uri.EscapeDataString($"{issuer}:{email}");
        return $"otpauth://totp/{escapedLabel}?secret={base32Secret}&issuer={escapedIssuer}&algorithm=SHA1&digits={Digits}&period={StepSeconds}";
    }

    public string ComputeCode(string base32Secret, DateTimeOffset timestamp)
    {
        var key = DecodeBase32(base32Secret);
        var counter = timestamp.ToUnixTimeSeconds() / StepSeconds;
        return ComputeHotp(key, counter);
    }

    public bool VerifyCode(string base32Secret, string code, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(base32Secret) || string.IsNullOrWhiteSpace(code))
            return false;

        var normalizedCode = code.Trim().Replace(" ", string.Empty, StringComparison.Ordinal);
        if (normalizedCode.Length != Digits)
            return false;

        byte[] key;
        try
        {
            key = DecodeBase32(base32Secret);
        }
        catch (FormatException)
        {
            return false;
        }

        var currentStep = now.ToUnixTimeSeconds() / StepSeconds;
        var providedBytes = Encoding.ASCII.GetBytes(normalizedCode);

        for (var offset = -1; offset <= 1; offset++)
        {
            var expected = ComputeHotp(key, currentStep + offset);
            var expectedBytes = Encoding.ASCII.GetBytes(expected);
            if (CryptographicOperations.FixedTimeEquals(providedBytes, expectedBytes))
                return true;
        }

        return false;
    }

    [SuppressMessage("Security", "CA5350:Do Not Use Weak Cryptographic Algorithms", Justification = "RFC 6238 TOTP specifies HMAC-SHA1 for authenticator app interoperability.")]
    private static string ComputeHotp(byte[] key, long counter)
    {
        Span<byte> counterBytes = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counterBytes, counter);

        Span<byte> hash = stackalloc byte[20];
        HMACSHA1.HashData(key, counterBytes, hash);

        var offset = hash[19] & 0x0F;
        var binaryCode =
            ((hash[offset] & 0x7F) << 24)
            | (hash[offset + 1] << 16)
            | (hash[offset + 2] << 8)
            | hash[offset + 3];

        var otp = binaryCode % 1_000_000;
        return otp.ToString("D6", CultureInfo.InvariantCulture);
    }

    private static string EncodeBase32(byte[] data)
    {
        var sb = new StringBuilder((data.Length * 8 + 4) / 5);
        var buffer = 0;
        var bitsLeft = 0;

        foreach (var b in data)
        {
            buffer = (buffer << 8) | b;
            bitsLeft += 8;
            while (bitsLeft >= 5)
            {
                bitsLeft -= 5;
                sb.Append(Base32Alphabet[(buffer >> bitsLeft) & 0x1F]);
            }
        }

        if (bitsLeft > 0)
            sb.Append(Base32Alphabet[(buffer << (5 - bitsLeft)) & 0x1F]);

        return sb.ToString();
    }

    private static byte[] DecodeBase32(string base32)
    {
        var clean = base32.Trim().TrimEnd('=').ToUpperInvariant();
        var output = new List<byte>(clean.Length * 5 / 8);
        var buffer = 0;
        var bitsLeft = 0;

        foreach (var c in clean)
        {
            var idx = Base32Alphabet.IndexOf(c, StringComparison.Ordinal);
            if (idx < 0)
                throw new FormatException("Invalid Base32 character.");

            buffer = (buffer << 5) | idx;
            bitsLeft += 5;
            if (bitsLeft >= 8)
            {
                bitsLeft -= 8;
                output.Add((byte)((buffer >> bitsLeft) & 0xFF));
            }
        }

        return [.. output];
    }
}
