using System.Security.Cryptography;

namespace ShowUp.Core.Tracking;

public static class EnrollmentIds
{
    /// <summary>
    /// The id <i>Start again</i> gives a struck-out program's new enrollment. Derived from the failed one, so two devices that
    /// both start it again write one row, not two programs.
    /// </summary>
    public static Guid RestartOf(Guid failedEnrollmentId)
    {
        Span<byte> input = stackalloc byte[16 + 8];
        failedEnrollmentId.TryWriteBytes(input);
        "restart\0"u8.CopyTo(input[16..]);
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(input, hash);

        // RFC 9562 version 8 (custom) with the RFC variant bits.
        hash[7] = (byte)((hash[7] & 0x0F) | 0x80);
        hash[8] = (byte)((hash[8] & 0x3F) | 0x80);
        return new Guid(hash[..16]);
    }
}
