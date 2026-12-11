namespace VietFilm.Infrastructure;

public sealed class EmailSettings
{
    public string SmtpHost { get; set; } = "smtp.gmail.com";
    public int SmtpPort { get; set; } = 587;
    public bool EnableSsl { get; set; } = true;
    public string SenderEmail { get; set; } = "";
    public string SenderPassword { get; set; } = "";
    public string SenderName { get; set; } = "VietFilm - Điện ảnh Việt";

    public void ApplySmtpOverrides(IConfiguration configuration)
    {
        var email = configuration["SMTP_EMAIL"];
        var password = configuration["SMTP_APP_PASSWORD"];

        if (!string.IsNullOrWhiteSpace(email)) SenderEmail = email;
        if (!string.IsNullOrWhiteSpace(password)) SenderPassword = password;
    }
}
