using PaymentService.Domain.ValueObjects;

namespace PaymentService.Domain.Entities;

public sealed record PaymentSplitShare(string Sheba, Money AmountInRials);
