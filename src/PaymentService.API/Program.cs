using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using PaymentService.API.Exceptions;
using PaymentService.API.Extensions;
using PaymentService.API.Filters;
using PaymentService.Application.Observability;
using PaymentService.Application.DTOs;
using PaymentService.Infrastructure.DependencyInjection;
using PaymentService.Infrastructure.Persistence;
using Serilog;
using Serilog.Enrichers.Span;
using Serilog.Events;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "Payment Service API",
        Version = "v1"
    });
});
builder.Services.AddPaymentInfrastructure(builder.Configuration);
builder.Services.AddCors(options =>
{
    options.AddPolicy("payment-cors-policy", policy =>
    {
        policy.AllowAnyOrigin();
        policy.AllowAnyMethod();
        policy.AllowAnyHeader();
    });
});

builder.Services.AddScoped<IdempotencyKeyFilter>();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddRateLimitConfigs();
builder.Services.AddRequestSignatureAuthentication(builder.Configuration);
builder.Services.AddValidatorsFromAssemblyContaining<CreatePaymentRequestValidator>();

builder.Services.AddApiVersioning(options =>
{
    options.DefaultApiVersion = new ApiVersion(1, 0);
    options.AssumeDefaultVersionWhenUnspecified = true;
    options.ReportApiVersions = true;
}).AddMvc();

builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
    o.KnownIPNetworks.Add(new System.Net.IPNetwork(System.Net.IPAddress.Parse("172.18.0.0"), 16)); 
});

builder.Services.AddProblemDetails();

builder.Services.AddOpenTelemetry()
    .ConfigureResource(r => r.AddService("payment-service"))
    .WithTracing(t => t
        .AddAspNetCoreInstrumentation(o => o.Filter = ctx =>
            !ctx.Request.Path.StartsWithSegments("/health") && !ctx.Request.Path.StartsWithSegments("/ready"))
        .AddHttpClientInstrumentation()                 // تماس با بانک‌ها
        .AddSqlClientInstrumentation(o => o.RecordException = true)  
        .AddSource(PaymentTelemetry.Name)
        .AddOtlpExporter())
    .WithMetrics(m => m
        .AddAspNetCoreInstrumentation()                // متریک ها
        .AddHttpClientInstrumentation()
        .AddRuntimeInstrumentation()                    
        .AddMeter(PaymentTelemetry.Name)               // متریک های بیزینس
        .AddOtlpExporter());

builder.Services.AddHealthChecks()
    .AddCheck("self", () => HealthCheckResult.Healthy(), tags: new[] { "live" })
    .AddDbContextCheck<PaymentDbContext>("sqlserver", tags: new[] { "ready" })
    .AddCheck<RabbitMqHealthCheck>("rabbitmq", tags: new[] { "ready" });

builder.Host.UseSerilog((ctx, sp, cfg) => cfg
    .ReadFrom.Configuration(ctx.Configuration)
    .ReadFrom.Services(sp)
    .Enrich.FromLogContext()
    .Enrich.WithSpan()
    .Enrich.WithMachineName()
    .Enrich.WithProperty("Service", "payment-service")
    .WriteTo.Console(new Serilog.Formatting.Compact.RenderedCompactJsonFormatter()));    

builder.Services.Configure<HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromSeconds(30));

var app = builder.Build();
if (builder.Configuration.GetValue<bool>("PaymentGateways:Mellat:DisableSslValidationForLocalTestingOnly"))
{
    app.Logger.LogWarning(
        "⚠️ اعتبارسنجی SSL برای درگاه ملت غیرفعال است. این تنظیم فقط برای تست لوکال است و هرگز نباید در Production فعال باشد.");
}


//using (var scope = app.Services.CreateScope())
//{
//    var dbContext = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
//    dbContext.Database.Migrate();
//}

//if (app.Environment.IsDevelopment())
//{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Payment Service API v1");
    });
//}

app.UseExceptionHandler();

app.UseSerilogRequestLogging(o => o.GetLevel = (ctx, _, ex) =>
    ex != null || ctx.Response.StatusCode >= 500 ? LogEventLevel.Error
    : ctx.Request.Path.StartsWithSegments("/health") || ctx.Request.Path.StartsWithSegments("/ready")
        ? LogEventLevel.Verbose : LogEventLevel.Information);

app.UseStatusCodePages();

app.UseCors("payment-cors-policy");
app.UseHttpsRedirection();

app.UseForwardedHeaders();   
app.UseRouting();
app.Use(async (ctx, next) =>
{
    if (ctx.Request.Method == "POST" && ctx.Request.Path.StartsWithSegments("/api/v1/payments"))
    {
        ctx.Request.EnableBuffering();
        using var reader = new StreamReader(ctx.Request.Body, leaveOpen: true);
        var body = await reader.ReadToEndAsync();
        ctx.Request.Body.Position = 0;

        app.Logger.LogWarning("REQ-DEBUG {Method} {Path} idem={Idem} body={Body}",
            ctx.Request.Method, ctx.Request.Path,
            ctx.Request.Headers["Idempotency-Key"].ToString(), body);
    }
    await next();
});

app.UseAuthentication();
app.UseRateLimiter();       
app.UseAuthorization();
app.MapControllers();

app.MapHealthChecks("/health", new HealthCheckOptions
{
    Predicate = r => r.Tags.Contains("live")
}).AllowAnonymous().DisableRateLimiting();

app.MapHealthChecks("/ready", new HealthCheckOptions
{
    Predicate = r => r.Tags.Contains("ready")
}).AllowAnonymous().DisableRateLimiting();


app.Run();
