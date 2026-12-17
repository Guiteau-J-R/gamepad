using GamePad.Core.Pairing;
using GamePad.Tests.Protocol;

namespace GamePad.Tests.Pairing;

public class PairingTests
{
    private static readonly System.Text.Json.JsonElement V = VectorFile.Get("pairing");

    [Fact]
    public void Key_and_proofs_match_vector()
    {
        var code = PairingCode.Normalize(V.GetProperty("code_display").GetString());
        Assert.Equal(V.GetProperty("code_normalized").GetString(), code);

        var key = PairingProof.DeriveKey(code!, V.Hex("nonce_pc"));
        Assert.Equal(V.Hex("key"), key);

        var deviceId = V.GetProperty("device_id").GetString()!;
        Assert.Equal(V.Hex("proof_phone"),
            PairingProof.Compute(key, PairingRole.Phone, V.Hex("fp"), V.Hex("nonce_phone"), V.Hex("nonce_pc"), deviceId));
        Assert.Equal(V.Hex("proof_pc"),
            PairingProof.Compute(key, PairingRole.Pc, V.Hex("fp"), V.Hex("nonce_phone"), V.Hex("nonce_pc"), deviceId));
    }

    [Fact]
    public void Proof_depends_on_the_observed_fingerprint()
    {
        var key = V.Hex("key");
        var otherFp = V.Hex("fp");
        otherFp[0] ^= 1;
        var proof = PairingProof.Compute(key, PairingRole.Phone, otherFp, V.Hex("nonce_phone"), V.Hex("nonce_pc"), "x");
        Assert.False(PairingProof.Verify(V.Hex("proof_phone"), proof));
    }

    [Theory]
    [InlineData("k7qm-2xpa", "K7QM2XPA")]
    [InlineData(" K7QM 2XPA ", "K7QM2XPA")]
    [InlineData("OIL0-0000", "01100000")]
    [InlineData("K7QM2XP", null)]     // too short
    [InlineData("K7QM2XPU", null)]    // U is not in the alphabet
    [InlineData(null, null)]
    public void Codes_are_normalized(string? input, string? expected)
    {
        Assert.Equal(expected, PairingCode.Normalize(input));
    }

    [Fact]
    public void Generated_codes_are_valid_and_formatted()
    {
        var code = PairingCode.Generate();
        Assert.Equal(code, PairingCode.Normalize(code));
        Assert.Matches("^[0-9A-Z]{4}-[0-9A-Z]{4}$", PairingCode.Format(code));
    }
}
