using FluentValidation;
using PaymentService.Application.Common;
using PaymentService.Application.Common.Options;
using PaymentService.Domain.Enums;
using PaymentService.Domain.ValueObjects;

namespace PaymentService.Application.DTOs;

/// <summary>
/// درخواست ایجاد یک پرداخت جدید.
/// آدرس Callback بانک دیگر از کلاینت گرفته نمی‌شود؛ خود سرویس بعد از ساخت تراکنش آن را می‌سازد.
/// </summary>
public record CreatePaymentRequest(
    long OrderId,
    Money AmountInRials,
    EPaymentSubscriber PaymentSubscriber,
    GatewayProvider GatewayProvider,
    string ReturnUrl,
    string? PayerNationalCode = null,
    string? Description = null,
    int? TerminalNumber = null,          
    SplitValueType? SplitType = null,    
    IReadOnlyList<PaymentSplit>? Splits = null   
);

public class CreatePaymentRequestValidator : AbstractValidator<CreatePaymentRequest>
{
    public CreatePaymentRequestValidator(PaymentCallbackOptions options)
    {
        RuleFor(x => x.OrderId).GreaterThan(0);   

        RuleFor(x => x.AmountInRials)
            .Must(amount => amount > Money.Zero)
            .WithMessage("مبلغ باید عدد صحیح (ریال) باشد");

        RuleFor(x => x.GatewayProvider).IsInEnum();
        RuleFor(x => x.PaymentSubscriber).IsInEnum();

        //RuleFor(x => x.ReturnUrl)
        //    .NotEmpty().MaximumLength(2048)
        //    .Must(u => ReturnUrlValidator.IsAllowed(u, options))
        //    .WithMessage("دامنه‌ی آدرس بازگشت مجاز نیست");

        RuleFor(x => x.PayerNationalCode)
            .Matches(@"^\d{10}$").When(x => !string.IsNullOrWhiteSpace(x.PayerNationalCode));

        RuleFor(x => x.Description).MaximumLength(256);
        RuleFor(x => x.TerminalNumber).GreaterThan(0).When(x => x.TerminalNumber is not null);

        RuleFor(x => x.Splits).Must(s => s is null || s.Count <= 10)
            .WithMessage("تعداد تسهیم‌ها بیش از حد مجاز است");
    }
}

public enum SplitValueType { Percent = 1, Amount = 2 }
public record PaymentSplit(string Sheba, decimal Value);

public record CreatePaymentResult(
    bool IsSuccess,
    long TransactionId,
    string? RedirectUrl,
    string? ErrorMessage,
    string RedirectMethod = "GET",
    IReadOnlyDictionary<string, string>? RedirectFormFields = null);

/// <summary>داده‌ای که درگاه پس از بازگشت کاربر (Callback) برای ما ارسال می‌کند</summary>
public record GatewayCallbackData(
    Guid CallbackKey,
    IDictionary<string, string> RawParameters
);

/// <summary>نتیجه نهایی پس از Verify + Settle</summary>
public record ConfirmPaymentResult(
    bool IsSuccess,
    long TransactionId,
    string? ReferenceCode,
    string? MaskedCardNumber,
    string? ErrorMessage
);

/// <summary>نتیجه استعلام وضعیت یک تراکنش</summary>
public record PaymentStatusResult(
    
    long TransactionId,
    long OrderId,
    Money AmountInRials,
    PaymentOutcome Status,
    GatewayProvider GatewayProvider,
    string? MaskedCardNumber,
    string? ReferenceCode,
    string? GatewayRefId,
    string? FailureReason,
    string? StatusName,
    string? PaymentProviderName,
    DateTime CreatedAtUtc,
    DateTime? UpdateDateUtc
);


