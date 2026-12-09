using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using PaymentService.API.Options;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;

namespace PaymentService.API.Authentication;

public class SignatureAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string Scheme = "RequestSignature";
    private const int MaxBodyBytes = 64 * 1024;
    private readonly ApiClientOptions _clients;

    public SignatureAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
        UrlEncoder encoder, IOptions<ApiClientOptions> clients)
        : base(options, logger, encoder) => _clients = clients.Value;

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var h = Request.Headers;
        if (!h.TryGetValue("X-Client-Id", out var clientId) ||
            !h.TryGetValue("X-Timestamp", out var ts) ||
            !h.TryGetValue("X-Signature", out var sig))
            return AuthenticateResult.NoResult();

        var client = _clients.Clients.FirstOrDefault(c => c.Enabled && c.ClientId == clientId.ToString());
        if (client is null) return AuthenticateResult.Fail("invalid client");

        if (!long.TryParse(ts, out var unix) ||
            Math.Abs(DateTimeOffset.UtcNow.ToUnixTimeSeconds() - unix) > _clients.AllowedSkewSeconds)
            return AuthenticateResult.Fail("invalid timestamp");

        Request.EnableBuffering();
        using var ms = new MemoryStream();
        await Request.Body.CopyToAsync(ms);
        if (ms.Length > MaxBodyBytes) return AuthenticateResult.Fail("body too large");
        Request.Body.Position = 0;

        var bodyHash = Convert.ToHexString(SHA256.HashData(ms.ToArray())).ToLowerInvariant();
        var canonical = string.Join('\n',
            Request.Method.ToUpperInvariant(), Request.Path.Value, Request.QueryString.Value ?? "",
            ts.ToString(), bodyHash);

        byte[] signature;
        try { signature = Convert.FromBase64String(sig.ToString()); }
        catch (FormatException) { return AuthenticateResult.Fail("invalid signature"); }

        bool valid;
        try
        {
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(client.PublicKey), out _);
            valid = ecdsa.VerifyData(
                Encoding.UTF8.GetBytes(canonical), signature,
                HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            return AuthenticateResult.Fail("invalid signature");
        }

        if (!valid) return AuthenticateResult.Fail("invalid signature");

        var identity = new ClaimsIdentity(
            new[] { new Claim(ClaimTypes.NameIdentifier, client.ClientId) }, Scheme);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme));
    }
}