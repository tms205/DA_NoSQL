using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VietFilm.Infrastructure;
using VietFilm.Services;
using Xunit;

namespace VietFilm.Tests;

public sealed class EmailSettingsTests
{
    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData("  ", "\t")]
    public void ApplySmtpOverrides_EmptyValues_PreserveAppSettings(string? email, string? password)
    {
        var settings = new EmailSettings
        {
            SenderEmail = "sender@example.com",
            SenderPassword = "test-app-password"
        };

        settings.ApplySmtpOverrides(CreateConfiguration(email, password));

        Assert.Equal("sender@example.com", settings.SenderEmail);
        Assert.Equal("test-app-password", settings.SenderPassword);
        var service = new EmailService(Options.Create(settings), NullLogger<EmailService>.Instance);
        Assert.True(service.IsConfigured);
    }

    [Theory]
    [InlineData("override@example.com", "override-password", "override@example.com", "override-password")]
    [InlineData("override@example.com", "", "override@example.com", "test-app-password")]
    [InlineData("", "override-password", "sender@example.com", "override-password")]
    public void ApplySmtpOverrides_NonEmptyValues_OverrideAppSettings(
        string email, string password, string expectedEmail, string expectedPassword)
    {
        var settings = new EmailSettings
        {
            SenderEmail = "sender@example.com",
            SenderPassword = "test-app-password"
        };

        settings.ApplySmtpOverrides(CreateConfiguration(email, password));

        Assert.Equal(expectedEmail, settings.SenderEmail);
        Assert.Equal(expectedPassword, settings.SenderPassword);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendOtpEmailAsync_MissingSettings_ExplainsBothConfigurationSources(bool registration)
    {
        var service = new EmailService(Options.Create(new EmailSettings()), NullLogger<EmailService>.Instance);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => registration
            ? service.SendRegisterOtpEmailAsync("recipient@example.com", "123456", "Test")
            : service.SendOtpEmailAsync("recipient@example.com", "123456"));

        Assert.Contains("appsettings.json", error.Message);
        Assert.Contains("SMTP_EMAIL", error.Message);
        Assert.Contains("SMTP_APP_PASSWORD", error.Message);
    }

    private static IConfiguration CreateConfiguration(string? email, string? password) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SMTP_EMAIL"] = email,
            ["SMTP_APP_PASSWORD"] = password
        }).Build();
}
