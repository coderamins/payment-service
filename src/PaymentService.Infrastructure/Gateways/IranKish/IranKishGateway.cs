using Microsoft.Extensions.Logging;
using PaymentService.Application.Abstractions;
using PaymentService.Domain.Entities;
using PaymentService.Domain.Enums;
using PaymentService.Infrastructure.Gateways.Helpers;

namespace PaymentService.Infrastructure.Gateways.IranKish;

public class IranKishGateway : IPaymentGateway
{
    private readonly IranKishApiClient _apiClient;
    private readonly IranKishOptions _options;
    private readonly ILogger<IranKishGateway> _logger;

    public GatewayProvider Provider => GatewayProvider.IranKish;

    public IranKishGateway(IranKishApiClient apiClient, IranKishOptions options, ILogger<IranKishGateway> logger)
    {
        _apiClient = apiClient;
        _options = options;
        _logger = logger;
    }

    public async Task<GatewayRequestResult> RequestPaymentAsync(PaymentTransaction transaction, string callbackUrl,
        string? payerNationalCode = null, CancellationToken cancellationToken = default)
    {
        var result = await _apiClient.RequestTokenAsync(
            transaction.PaymentTransactionId.ToString(),(long)transaction.AmountInRials, callbackUrl, cancellationToken);

        if (!result.Success || string.IsNullOrWhiteSpace(result.Token))
        {
            _logger.LogWarning("دریافت توکن ایران‌کیش برای سفارش {OrderId} ناموفق بود", transaction.OrderId);
            return new GatewayRequestResult(false, null, null, result.Error);
        }

        return new GatewayRequestResult(true, result.Token, _options.BaseUrl.TrimEnd('/') + "/iuiv3/IPG/Index/", null,
            RedirectMethod: "POST",
            RedirectFormFields: new Dictionary<string, string> { ["tokenIdentity"] = result.Token });
    }

    public GatewayCallbackParseResult ParseCallback(IDictionary<string, string> rawParameters)
    {
        var token = GatewayParameterHelper.GetParameter(rawParameters, "token") ??
                    GatewayParameterHelper.GetParameter(rawParameters, "tokenIdentity");
        var rrn = GatewayParameterHelper.GetParameter(rawParameters, "retrievalReferenceNumber");
        var stan = GatewayParameterHelper.GetParameter(rawParameters, "systemTraceAuditNumber");

        // RRN و STAN فقط در callback می‌آیند و برای Confirm لازم‌اند؛
        // فرمت آن‌ها قبل از ذخیره اعتبارسنجی می‌شود (فقط رقم، طول محدود)
        var success = !string.IsNullOrWhiteSpace(token) && IsDigits(rrn, 20) && IsDigits(stan, 12);

        // توکن اینجا ذخیره نمی‌شود (در GatewayRefId هست)؛ فقط «rrn:stan» تا Settle نگه داشته می‌شود
        var reference = success ? $"{rrn}:{stan}" : null;

        return new GatewayCallbackParseResult(
            success,
            success ? "0" : "unknown",
            reference,
            null,
            success ? null : "اطلاعات بازگشتی ایران‌کیش ناقص است",
            null,
            token ?? string.Empty);
    }

    // تأیید خرید همان اقدام نهایی است و در SettleAsync انجام می‌شود.
    public Task<GatewayOperationResult> VerifyAsync(PaymentTransaction transaction, CancellationToken cancellationToken = default)
        => Task.FromResult(new GatewayOperationResult(true, "0", null));

    public async Task<GatewayOperationResult> SettleAsync(PaymentTransaction transaction, CancellationToken cancellationToken = default)
    {
        var parts = (transaction.GatewaySaleReferenceId ?? string.Empty).Split(':');
        if (parts.Length != 2 || !IsDigits(parts[0], 20) || !IsDigits(parts[1], 12)
            || string.IsNullOrWhiteSpace(transaction.GatewayRefId))
            return new GatewayOperationResult(false, null, "اطلاعات تأیید ایران‌کیش نامعتبر یا ناقص است");

        var ok = await _apiClient.ConfirmAsync(
            transaction.GatewayRefId, parts[0], parts[1],
            transaction.PaymentTransactionId.ToString(), transaction.AmountInRials, cancellationToken);

        // بعد از موفقیت، شناسه‌ی مرجع تراکنش همان RRN می‌شود (نه «rrn:stan»)
        return ok
            ? new GatewayOperationResult(true, "0", null, SaleReferenceId: parts[0])
            : new GatewayOperationResult(false, null, "تأیید خرید ایران‌کیش ناموفق بود");
    }

    // TODO: با مستند/پشتیبانی ایران‌کیش روشن شود: API برگشت وجه یا برگشت خودکار تراکنش تأییدنشده
    public Task<GatewayOperationResult> ReverseAsync(PaymentTransaction transaction, CancellationToken cancellationToken = default)
        => Task.FromResult(new GatewayOperationResult(false, null, "عملیات برگشت وجه ایران‌کیش در نمونه ارائه‌شده پشتیبانی نشده است"));

    private static bool IsDigits(string? s, int maxLength) =>
        !string.IsNullOrEmpty(s) && s.Length <= maxLength && s.All(char.IsAsciiDigit);
}
