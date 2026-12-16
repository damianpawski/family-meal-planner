namespace MealPlanner.Server.Email;

internal static class EmailSetup
{
    /// <summary>The app's name, as the installed app shows it, on the emails' From line.</summary>
    public const string SenderName = "Meal Planner";

    public static IServiceCollection AddEmail(this IServiceCollection services)
    {
        services.AddOptions<EmailSettings>()
            .BindConfiguration(EmailSettings.SectionName)
            .ValidateDataAnnotations()
            .Validate(
                EmailSettings.HasUsableCredentials,
                "Email:UserName and Email:Password go together, and need Email:Security to be StartTls or SslOnConnect.")
            // A wrong setting stops the server as it starts, not at the first invite.
            .ValidateOnStart();
        services.AddSingleton<IEmailSender, SmtpEmailSender>();

        services.AddOptions<PublicSite>()
            .Configure<IConfiguration>((site, configuration) => site.BaseUrl = PublicSite.Parse(configuration[PublicSite.SettingName]))
            .ValidateOnStart();
        services.AddSingleton<InviteEmails>();
        services.AddSingleton<InviteDelivery>();
        return services;
    }
}
