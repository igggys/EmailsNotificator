using EmailsNotificator.Application.Emails;
using EmailsNotificator.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EmailsNotificator.Application;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddApplication(IConfiguration configuration)
        {
            services.AddOptions<EmailDeliveryOptions>()
                .Bind(configuration.GetSection(EmailDeliveryOptions.SectionName))
                .ValidateDataAnnotations()
                .ValidateOnStart();

            services.TryAddSingleton(TimeProvider.System);
            services.AddScoped<QueueEmailHandler>();
            services.AddScoped<DeliverEmailHandler>();
            return services;
        }
    }
}
