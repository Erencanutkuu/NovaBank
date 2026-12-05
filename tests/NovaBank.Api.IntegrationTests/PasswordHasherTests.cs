using System.Buffers.Binary;
using Microsoft.AspNetCore.Identity;
using NovaBank.Infrastructure.Security;

namespace NovaBank.Api.IntegrationTests;

public sealed class PasswordHasherTests
{
    [Fact]
    public void Hash_Uses210ThousandPbkdf2Iterations()
    {
        var hasher = new PasswordHasher();

        var hash = hasher.Hash("dogru-bir-sifre");
        var decoded = Convert.FromBase64String(hash);

        // ASP.NET Identity v3 format: [0]=0x01, [1..4]=PRF, [5..8]=iteration count (big-endian).
        Assert.Equal(0x01, decoded[0]);
        var iterations = BinaryPrimitives.ReadUInt32BigEndian(decoded.AsSpan(5, 4));
        Assert.Equal(210_000u, iterations);
        Assert.True(hasher.Verify(hash, "dogru-bir-sifre"));
        Assert.False(hasher.Verify(hash, "yanlis-bir-sifre"));
    }

    [Fact]
    public void Verify_StillAcceptsLegacy100ThousandIterationHash()
    {
        var legacy = new PasswordHasher<object>();
        var legacyHash = legacy.HashPassword(new object(), "eski-bir-sifre");

        var hasher = new PasswordHasher();

        Assert.True(hasher.Verify(legacyHash, "eski-bir-sifre"));
    }
}
