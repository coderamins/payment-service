using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace PaymentService.Application.Observability;

public static class PaymentTelemetry
{
    public const string Name = "PaymentService";

    public static readonly ActivitySource Source = new(Name);
    private static readonly Meter Meter = new(Name);

    public static readonly Counter<long> Created = Meter.CreateCounter<long>("payment.created");
    public static readonly Counter<long> Callbacks = Meter.CreateCounter<long>("payment.callbacks");
    public static readonly Counter<long> Verified = Meter.CreateCounter<long>("payment.verified");
    public static readonly Counter<long> Settled = Meter.CreateCounter<long>("payment.settled");
    public static readonly Counter<long> Failed = Meter.CreateCounter<long>("payment.failed");
    public static readonly Counter<long> Reversed = Meter.CreateCounter<long>("payment.reversed");
    public static readonly Counter<long> SettledAmountRials = Meter.CreateCounter<long>("payment.settled.amount", unit: "IRR");
    public static readonly Histogram<double> GatewayDuration =
        Meter.CreateHistogram<double>("payments.gateway.duration", unit: "ms");

    public static TagList Tags(string provider) => new() { { "provider", provider } };

}
