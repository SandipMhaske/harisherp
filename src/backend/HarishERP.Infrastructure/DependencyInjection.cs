using HarishERP.Infrastructure.Identity;
using HarishERP.Infrastructure.Notifications;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.ReferenceData;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using HarishERP.Application.Abstractions;
using HarishERP.Application.DTOs;

namespace HarishERP.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.AddSingleton<TenantContext>();
        services.AddSingleton<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());

        services.AddDbContext<AppDbContext>((sp, options) =>
            options.UseSqlServer(sp.GetRequiredService<TenantContext>().ConnectionString));
        services.AddScoped<IReferenceImportService, ReferenceImportService>();

        services.Configure<NotificationOptions>(configuration.GetSection("Notifications"));
        services.AddSingleton<IWebPushSender, LibWebPushSender>();
        services.Configure<NtfyOptions>(configuration.GetSection("Ntfy"));
        services.AddHttpClient<INtfySender, NtfySender>();
        services.Configure<AttachmentOptions>(configuration.GetSection("Attachments"));
        services.Configure<EmailOptions>(configuration.GetSection("Email"));
        services.AddSingleton<IEmailSender, SmtpEmailSender>();
        services.Configure<SmsOptions>(configuration.GetSection("Sms"));
        services.AddHttpClient("sms");
        services.AddSingleton<ISmsSender, HttpSmsSender>();

        services.AddIdentity<ApplicationUser, IdentityRole>(options =>
        {
            options.Password.RequireDigit = true;
            options.Password.RequireLowercase = true;
            options.Password.RequireUppercase = false;
            options.Password.RequireNonAlphanumeric = false;
            options.Password.RequiredLength = 8;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.User.RequireUniqueEmail = true;
        })
        .AddEntityFrameworkStores<AppDbContext>()
        .AddDefaultTokenProviders();

        return services;
    }
}