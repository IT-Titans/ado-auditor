using System.Text.Json;

using AdoExport.Api.Auditing;
using AdoExport.Api.Configuration;
using AdoExport.Api.Controllers.Mappings;
using AdoExport.Api.Controllers.Transformers;
using AdoExport.Api.RateLimiting;
using AdoExport.Api.Reports;
using AdoExport.Api.Reports.DataSources;
using AdoExport.Api.Reports.Models;
using AdoExport.Api.Reports.Templates;
using AdoExport.Api.Repositories;
using AdoExport.Api.Services;
using AdoExport.Api.Services.Caching;
using AdoExport.Api.Services.Notifications;
using AdoExport.Api.Services.UserConsent;
using AdoExport.Api.Telemetry;
using AdoExport.Api.Versioning;
using AdoExport.Auditing;
using AdoExport.Client.AdoApi;
using AdoExport.Client.AdoApi.Http;
using AdoExport.Common.Services;

using FluentValidation;

namespace AdoExport.Api;

internal static class HostingExtensions
{
    public static WebApplicationBuilder ConfigureServices(this WebApplicationBuilder builder)
    {
        builder.Services.AddValidatorsFromAssembly(typeof(Program).Assembly);
        builder.Services.AddSingleton<IAuditMapper, AuditMapper>();
        builder.Services.AddHttpClient();

        builder.Services.AddSingleton<IDateTimeService, DateTimeService>();
        builder.Services.AddSingleton(services => BuildInfo.From(services.GetRequiredService<IConfiguration>()));

        builder
            .AddJsonSerializerOptions()
            .AddApiClient()
            .AddCaches()
            .AddAuditor()
            .AddFeedback()
            .AddErrorReporting()
            .AddMailQueue()
            .AddTelemetry()
            .AddUserConsent()
            .AddPdfReports()
            .AddRateLimiting();

        builder.Services.AddScoped<AuditControllerTransformer>();

        builder.Services.AddDataProtection();

        return builder;
    }

    private static WebApplicationBuilder AddFeedback(this WebApplicationBuilder builder)
    {
        builder
            .Services
            .AddOptionsWithFluentValidation<FeedbackMailConfiguration>(FeedbackMailConfiguration.ConfigurationSectionName)
            .AddOptionsWithFluentValidation<ContactMailConfiguration>(ContactMailConfiguration.ConfigurationSectionName)
            .AddOptionsWithFluentValidation<AzureCommunicationServiceConfiguration>(AzureCommunicationServiceConfiguration.ConfigurationSectionName)
            .AddSingleton<IEmailClient, AzureCommunicationsEmailClient>()
            .AddSingleton<ISendMailService, AzureCommunicationsSendMailService>();

        return builder;
    }

    private static WebApplicationBuilder AddMailQueue(this WebApplicationBuilder builder)
    {
        // One instance, seen as the queue the code puts mails into and as the hosted service
        // that works the queue off and drains it when the host stops.
        builder.Services.AddSingleton<MailQueue>();
        builder.Services.AddSingleton<IMailQueue>(services => services.GetRequiredService<MailQueue>());
        builder.Services.AddHostedService(services => services.GetRequiredService<MailQueue>());

        return builder;
    }

    private static WebApplicationBuilder AddErrorReporting(this WebApplicationBuilder builder)
    {
        builder
            .Services
            .AddOptionsWithFluentValidation<ErrorReportsMailConfiguration>(ErrorReportsMailConfiguration.ConfigurationSectionName);

        return builder;
    }

    private static WebApplicationBuilder AddUserConsent(this WebApplicationBuilder builder)
    {
        builder
            .Services
            .AddOptionsWithFluentValidation<UserConsentMailConfiguration>(UserConsentMailConfiguration.ConfigurationSectionName)
            .AddSingleton<IUserConsentService, UserConsentService>();

        return builder;
    }

    private static WebApplicationBuilder AddApiClient(this WebApplicationBuilder builder)
    {
        builder.Services.AddOptionsWithFluentValidation<AdoApiConfiguration>(AdoApiConfiguration.ConfigurationSectionName);

        // The requests to Azure DevOps go through their own client, so that only they are retried when
        // Azure DevOps throttles. The plain client stays untouched for everything else.
        builder.Services.AddTransient<ThrottlingRetryHandler>();
        builder.Services
            .AddHttpClient(AdoApiClient.HttpClientName)
            .AddHttpMessageHandler<ThrottlingRetryHandler>();

        builder.Services.AddScoped<IAdoApiClient, AdoApiClient>();
        builder.Services.AddScoped<IClientConfigProvider, ClientConfigProvider>();
        builder.Services.AddScoped<IRetrieveAuditDataService, RetrieveAuditDataService>();

        return builder;
    }

    private static WebApplicationBuilder AddAuditor(this WebApplicationBuilder builder)
    {
        builder.Services.AddScoped<IAuditor, Auditor>();
        builder.Services.AddOptionsWithFluentValidation<AuditLogsMailConfiguration>(AuditLogsMailConfiguration.ConfigurationSectionName);

        builder.Services.AddScoped<ScopedAuditKeyBearer>();
        builder.Services.AddScoped<ScopedUserCredentialsBearer>();

        builder.Services.AddScoped<IAuditService, AuditService>();

        builder.Services.AddScoped<INotesOnRulesService, NotesOnRulesService>();
        builder.Services.AddScoped<IAuditSummarizerService, AuditSummarizerService>();

        builder.Services.AddScoped<IAuditRepository, AuditRepository>();
        builder.Services.AddScoped<IUserRepository, UserRepository>();
        builder.Services.AddScoped<ISessionTokenRepository, SessionTokenRepository>();
        builder.Services.AddScoped<IRulesRepository, RulesRepository>();

        builder.Services.AddScoped<IUsersFacade, UsersFacade>();
        builder.Services.AddScoped<IPatsFacade, PatsFacade>();

        return builder;
    }

    private static WebApplicationBuilder AddPdfReports(this WebApplicationBuilder builder)
    {
        ReportLicense.AcceptCommunityLicense();

        builder.Services.AddScoped<IPdfReportService, PdfReportService>();
        builder.Services.AddScoped<IAuditReportDataSource, AuditReportDataSource>();

        builder.Services.AddScoped<Func<AuditPdfModel, AuditPdfReportDocument>>(services =>
        {
            return auditData => new AuditPdfReportDocument(
                services.GetRequiredService<IDateTimeService>(),
                auditData);
        });

        return builder;
    }

    private static WebApplicationBuilder AddCaches(this WebApplicationBuilder builder)
    {
        builder
            .Services
            .AddOptionsWithFluentValidation<CacheConfiguration>(CacheConfiguration.ConfigurationSectionName);

        // Everything cached lives in the memory of this process and nowhere else: the
        // credentials while an audit collects its data, then the collected data and the
        // audit compiled from it until they expire.
        builder.Services.AddSingleton<ICachingService, InMemoryCachingService>();

        builder.Services.AddSingleton<IAuditCache, AuditCache>();
        builder.Services.AddSingleton<IUserDataCache, UserDataCache>();
        builder.Services.AddSingleton<ICreateAuditDataCache, CreateAuditDataCache>();

        return builder;
    }

    private static WebApplicationBuilder AddJsonSerializerOptions(this WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton(_ => new JsonSerializerOptions()
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        });

        return builder;
    }
}