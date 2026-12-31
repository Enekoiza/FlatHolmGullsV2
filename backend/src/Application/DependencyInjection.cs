namespace Application;

using System.Reflection;
using Application.Common.Behaviours;
using Application.Features.Account;
using Application.Features.Auth;
using Application.Features.Sightings;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = Assembly.GetExecutingAssembly();

        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(assembly));
        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehaviour<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(AuditBehaviour<,>));
        services.AddScoped<SightingRecorder>();
        services.AddScoped<PasswordLinkSender>();
        services.AddScoped<SessionIssuer>();
        services.AddScoped<AccountDeleter>();

        return services;
    }
}
