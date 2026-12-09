using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using PaymentService.API.Authentication;
using PaymentService.API.Options;
using System.Security.Cryptography;

namespace PaymentService.API.Extensions;

public static class RequestSignatureExtensions
{
    public static IServiceCollection AddRequestSignatureAuthentication(
        this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(ApiClientOptions.SectionName);
        services.Configure<ApiClientOptions>(section);

        // اگر کلید عمومی یکی خراب باشد، سرویس همان لحظه‌ی استارت خطا می‌دهد
        foreach (var c in section.Get<ApiClientOptions>()?.Clients ?? new())
        {
            try
            {
                using var ecdsa = ECDsa.Create();
                ecdsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(c.PublicKey), out _);
            }
            catch (Exception ex) when (ex is CryptographicException or FormatException)
            {
                throw new InvalidOperationException(
                    $"کلید عمومی مصرف‌کننده‌ی '{c.ClientId}' معتبر نیست (باید Base64 از SubjectPublicKeyInfo باشد)", ex);
            }
        }

        services.AddAuthentication(SignatureAuthenticationHandler.Scheme)
            .AddScheme<AuthenticationSchemeOptions, SignatureAuthenticationHandler>(
                SignatureAuthenticationHandler.Scheme, null);

        services.AddAuthorization(o => o.FallbackPolicy = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser().Build());

        return services;
    }
}