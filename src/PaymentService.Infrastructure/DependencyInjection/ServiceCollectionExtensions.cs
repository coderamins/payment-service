using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PaymentService.Application.Abstractions;
using PaymentService.Application.Common.Options;
using PaymentService.Application.Services;
using PaymentService.Infrastructure.Gateways;
using PaymentService.Infrastructure.Gateways.AsanPardakht;
using PaymentService.Infrastructure.Gateways.Health;
using PaymentService.Infrastructure.Gateways.IranKish;
using PaymentService.Infrastructure.Gateways.Mellat;
using PaymentService.Infrastructure.Gateways.Melli;
using PaymentService.Infrastructure.Gateways.PardakhtNovin;
using PaymentService.Infrastructure.Gateways.Parsian;
using PaymentService.Infrastructure.Gateways.Pasargad;
using PaymentService.Infrastructure.Gateways.Saman;
using PaymentService.Infrastructure.Gateways.Shaparak;
using PaymentService.Infrastructure.Messaging;
using PaymentService.Infrastructure.Persistence;

namespace PaymentService.Infrastructure.DependencyInjection;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddPaymentInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<PaymentDbContext>(options =>
            options.UseSqlServer(configuration.GetConnectionString("PaymentDb")));

        services.AddScoped<IPaymentTransactionRepository, PaymentTransactionRepository>();
        services.AddScoped<IIdempotencyStore, EfIdempotencyStore>();
        services.AddScoped<IOutboxWriter, EfOutboxWriter>();

        // --- تنظیمات ساخت آدرس Callback بانک (مقدار اشتباه همان ابتدای اجرا خطا می‌دهد) ---
        var callbackOptions = configuration
            .GetSection(PaymentCallbackOptions.SectionName)
            .Get<PaymentCallbackOptions>() ?? new PaymentCallbackOptions();

        if (!Uri.TryCreate(callbackOptions.PublicBaseUrl, UriKind.Absolute, out _))
            throw new InvalidOperationException(
                $"تنظیم '{PaymentCallbackOptions.SectionName}:{nameof(PaymentCallbackOptions.PublicBaseUrl)}' " +
                "باید یک آدرس مطلق معتبر باشد (مثلاً https://api.example.com)");

        if (callbackOptions.AllowedReturnHosts is null || callbackOptions.AllowedReturnHosts.Length == 0)
            throw new InvalidOperationException(
                $"تنظیم '{PaymentCallbackOptions.SectionName}:{nameof(PaymentCallbackOptions.AllowedReturnHosts)}' " +
                "باید حداقل یک دامنه داشته باشد (برای جلوگیری از Open Redirect)");

        services.AddSingleton(callbackOptions);

        services.AddScoped<PaymentOrchestrationService>();

        services.AddScoped<IPaymentGatewayFactory, PaymentGatewayFactory>();


        // ===================== درگاه‌ها (هر کدام در فایل خودش) =====================
        services.AddMellatGateway(configuration);
        services.AddAsanPardakhtGateway(configuration);
        services.AddParsianGateway(configuration);
        services.AddSamanGateway(configuration);
        services.AddPardakhtNovinGateway(configuration);
        services.AddMelliGateway(configuration);
        services.AddPasargadGateway(configuration);
        services.AddIranKishGateway(configuration);

        services.AddGatewayHealth(configuration);

        // ثبت ورکرها (reconciliation و ...)
        services.AddPaymentServiceWorkers();

        // تنظیمات شاپرک (مشترک؛ آسان‌پرداخت از آن استفاده می‌کند)
        services.Configure<ShaparakOptions>(configuration.GetSection(ShaparakOptions.SectionName));
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<ShaparakOptions>>().Value);
        
        // ===================================================================
        // RabbitMQ Publisher
        // ===================================================================
        services.Configure<RabbitMqOptions>(configuration.GetSection(RabbitMqOptions.SectionName));
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<RabbitMqOptions>>().Value);
        services.AddSingleton<IMessagePublisher, RabbitMqMessagePublisher>();

        // --- Worker پردازش Outbox ---
        services.AddHostedService<OutboxProcessorBackgroundService>();

        return services;
    }
}