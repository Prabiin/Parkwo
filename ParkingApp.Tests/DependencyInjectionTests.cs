using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using ParkingApp.Application.Auth.Interfaces;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain.Common.Enums;
using ParkingApp.Infrastructure;
using ParkingApp.Infrastructure.Auth;
using ParkingApp.Infrastructure.Sms;

namespace ParkingApp.Tests;

/// <summary>
/// Guards on <c>AddInfrastructure</c>. Handlers and validators are discovered
/// by scanning the Application assembly, so this locks down that the scan
/// actually registers every implementation. If the scan misses one (for
/// example because it is non-public or lives outside the expected assembly) the
/// app still boots, but the endpoint dies at runtime with "No service for type
/// 'IRequestResultHandler`2[...]' has been registered" (a 500). The same file
/// picks infrastructure implementations by configuration, so the selection is
/// locked here too rather than only inspected by eye. If a test fails, fix the
/// discovered type or the scan in <c>DependencyInjection</c>.
/// </summary>
public class DependencyInjectionTests
{
    [Fact]
    public void Every_handler_and_validator_in_the_application_is_registered()
    {
        var services = BuildServices();

        var registered = services.Select(d => d.ServiceType).ToHashSet();

        var missing = typeof(IRequestResultHandler<,>).Assembly
            .GetTypes()
            .Where(t => t is { IsAbstract: false, IsInterface: false })
            .SelectMany(t => t.GetInterfaces())
            .Where(IsHandlerOrValidator)
            .Where(type => !registered.Contains(type))
            .Select(type => type.FullName!)
            .OrderBy(name => name)
            .ToList();

        Assert.Empty(missing);
    }

    [Fact]
    public void A_configured_email_section_selects_the_smtp_sender()
    {
        var services = BuildServices(new Dictionary<string, string?>
        {
            ["Email:Provider"] = "Smtp",
            ["Email:Host"] = "smtp.example.com",
            ["Email:From"] = "noreply@example.com"
        });

        // Resolved rather than only inspected: this also proves the settings
        // instance was registered alongside it, which is a second registration
        // that can be forgotten exactly like a missing handler was.
        using var provider = services.BuildServiceProvider();

        Assert.IsType<SmtpEmailSender>(provider.GetRequiredService<IEmailSender>());
    }

    [Fact]
    public void A_bare_smtp_host_still_selects_the_smtp_sender()
    {
        // The gate used to key off Email:Host alone, so an existing deployment
        // that predates Email:Provider must keep sending rather than being
        // silently demoted to logging.
        var services = BuildServices(new Dictionary<string, string?>
        {
            ["Email:Host"] = "smtp.example.com",
            ["Email:From"] = "noreply@example.com"
        });

        using var provider = services.BuildServiceProvider();

        Assert.IsType<SmtpEmailSender>(provider.GetRequiredService<IEmailSender>());
    }

    [Fact]
    public void A_resend_provider_selects_the_resend_sender()
    {
        // The point of this transport: an HTTP API on 443, for a host that
        // blocks outbound SMTP (Render drops 25/465/587).
        var services = BuildServices(new Dictionary<string, string?>
        {
            ["Email:Provider"] = "resend",
            ["Email:ApiKey"] = "re_test_key",
            ["Email:From"] = "noreply@example.com"
        });

        using var provider = services.BuildServiceProvider();

        Assert.IsType<ResendEmailSender>(provider.GetRequiredService<IEmailSender>());
    }

    [Fact]
    public void A_resend_provider_without_an_api_key_fails_at_startup()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => BuildServices(new Dictionary<string, string?>
            {
                ["Email:Provider"] = "Resend",
                ["Email:From"] = "noreply@example.com"
            }));

        Assert.Contains("Email:ApiKey", exception.Message);
    }

    [Fact]
    public void An_unrecognised_email_provider_fails_at_startup()
    {
        // A typo would otherwise fall through and look like "not configured",
        // which is the one outcome that must not be reachable by accident.
        var exception = Assert.Throws<InvalidOperationException>(
            () => BuildServices(new Dictionary<string, string?>
            {
                ["Email:Provider"] = "Sendgrid",
                ["Email:From"] = "noreply@example.com"
            }));

        Assert.Contains("not recognised", exception.Message);
    }

    [Fact]
    public void No_email_configuration_falls_back_to_the_console_sender()
    {
        var services = BuildServices();

        using var provider = services.BuildServiceProvider();

        Assert.IsType<ConsoleEmailSender>(provider.GetRequiredService<IEmailSender>());
    }

    [Fact]
    public void A_from_address_without_a_provider_fails_at_startup()
    {
        // Half-finished rather than deliberately log-only: the operator meant
        // to configure delivery and stopped one setting short.
        var exception = Assert.Throws<InvalidOperationException>(
            () => BuildServices(new Dictionary<string, string?>
            {
                ["Email:From"] = "noreply@example.com"
            }));

        Assert.Contains("Email:Provider", exception.Message);
    }

    [Fact]
    public void Production_requires_live_sms_credentials_before_the_app_starts()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => BuildServices(environmentName: Environments.Production));

        Assert.Contains("Sms__NestSms__ApiKey", exception.Message);
        Assert.Contains("Sms__NestSms__TemplateId", exception.Message);
    }

    [Fact]
    public void Production_selects_the_nest_sms_otp_sender()
    {
        var services = BuildServices(new Dictionary<string, string?>
        {
            ["Sms:NestSms:ApiKey"] = "nsms_liv_test-key",
            ["Sms:NestSms:TemplateId"] = "550e8400-e29b-41d4-a716-446655440000"
        }, Environments.Production);

        using var provider = services.BuildServiceProvider();

        Assert.IsType<NestSmsOtpSender>(provider.GetRequiredService<IOtpSender>());
    }

    [Fact]
    public void Development_keeps_the_console_sender_and_never_needs_live_sms_credentials()
    {
        var services = BuildServices();

        using var provider = services.BuildServiceProvider();

        Assert.IsType<ConsoleOtpSender>(provider.GetRequiredService<IOtpSender>());
    }

    [Fact]
    public void Khalti_and_fonepay_register_side_by_side_on_separate_http_clients()
    {
        var services = BuildServices(new Dictionary<string, string?>
        {
            ["Khalti:SecretKey"] = "test_secret",
            ["Khalti:BaseUrl"] = "https://dev.khalti.com/api/v2/",
            ["Fonepay:MerchantCode"] = "NBQM",
            ["Fonepay:Username"] = "user",
            ["Fonepay:Password"] = "secret",
            ["Fonepay:SecretKey"] = "a7e3512f5032480a83137793cb2021dc"
        });

        using var provider = services.BuildServiceProvider();
        var factory = provider.GetRequiredService<IHttpClientFactory>();

        var gateways = provider.GetServices<ParkingApp.Application.Common.Interfaces.IPaymentGateway>()
            .Select(g => g.Gateway)
            .ToList();

        Assert.Equal([PaymentGatewayEnum.Khalti, PaymentGatewayEnum.Fonepay], gateways);
        // Each gateway keeps its own base address: a shared client name would
        // point Khalti at Fonepay (or the other way round).
        Assert.Equal("https://dev.khalti.com/api/v2/", factory.CreateClient("IPaymentGateway").BaseAddress?.ToString());
        Assert.Equal(ParkingApp.Application.Configuration.FonepaySettings.DevBaseUrl, factory.CreateClient("Fonepay").BaseAddress?.ToString());
    }

    [Fact]
    public void Fonepay_is_not_offered_until_it_is_fully_configured()
    {
        var services = BuildServices(new Dictionary<string, string?>
        {
            ["Fonepay:Username"] = "user",
            ["Fonepay:Password"] = "secret",
            ["Fonepay:MerchantCode"] = "NBQM"
            // no secret key: requests could not be signed
        });

        using var provider = services.BuildServiceProvider();

        Assert.DoesNotContain(
            provider.GetServices<ParkingApp.Application.Common.Interfaces.IPaymentGateway>(),
            g => g.Gateway == PaymentGatewayEnum.Fonepay);
    }

    [Fact]
    public void Fonepay_checkout_is_registered_for_riders_with_its_own_client()
    {
        using var key = System.Security.Cryptography.RSA.Create(2048);
        var services = BuildServices(new Dictionary<string, string?>
        {
            ["FonepayCheckout:Username"] = "user",
            ["FonepayCheckout:Password"] = "secret",
            ["FonepayCheckout:TerminalId"] = "4271420000001762",
            ["FonepayCheckout:PrivateKey"] = Convert.ToBase64String(key.ExportPkcs8PrivateKey())
        });

        using var provider = services.BuildServiceProvider();

        Assert.Contains(
            provider.GetServices<ParkingApp.Application.Common.Interfaces.IPaymentGateway>(),
            g => g.Gateway == PaymentGatewayEnum.FonepayCheckout);
        Assert.NotNull(provider.GetService<ParkingApp.Application.Common.Interfaces.IFonepayCheckoutBanks>());
        Assert.Equal(
            ParkingApp.Application.Configuration.FonepayCheckoutSettings.DevBaseUrl,
            provider.GetRequiredService<IHttpClientFactory>().CreateClient("FonepayCheckout").BaseAddress?.ToString());
    }

    [Fact]
    public void A_fonepay_checkout_key_that_cannot_sign_stops_the_boot()
        => Assert.Throws<InvalidOperationException>(() => BuildServices(new Dictionary<string, string?>
        {
            ["FonepayCheckout:Username"] = "user",
            ["FonepayCheckout:Password"] = "secret",
            ["FonepayCheckout:TerminalId"] = "4271420000001762",
            ["FonepayCheckout:PrivateKey"] = "not-a-key"
        }));

    private static ServiceCollection BuildServices(
        Dictionary<string, string?>? overrides = null,
        string environmentName = "Development")
    {
        var values = new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] =
                "Host=localhost;Database=parkingapp;Username=test;Password=test",
            ["Jwt:Secret"] = "test-secret-test-secret-test-secret-test-secret",
            ["Jwt:Issuer"] = "ParkingApp.Tests",
            ["Jwt:Audience"] = "ParkingApp.Tests",
            ["Minio:Endpoint"] = "localhost:9000",
            ["Minio:AccessKey"] = "test",
            ["Minio:SecretKey"] = "test",
            ["Minio:PublicBaseUrl"] = "http://localhost:9000/parkingapp"
        };

        if (overrides is not null)
        {
            foreach (var (key, value) in overrides)
            {
                values[key] = value;
            }
        }

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();

        var services = new ServiceCollection();

        // The host (WebApplicationBuilder) provides logging; AddInfrastructure
        // does not, so the test host has to, or nothing that takes ILogger<T>
        // could be resolved here.
        services.AddLogging();
        services.AddInfrastructure(configuration, new TestHostEnvironment { EnvironmentName = environmentName });

        return services;
    }

    private static bool IsHandlerOrValidator(Type type)
        => type.IsGenericType
           && (type.GetGenericTypeDefinition() == typeof(IRequestResultHandler<,>)
               || type.GetGenericTypeDefinition() == typeof(IValidator<>));

    private sealed class TestHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "ParkingApp.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
