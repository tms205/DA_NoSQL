using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;
using VietFilm.Infrastructure;

namespace VietFilm.Services;

public sealed class EmailService(IOptions<EmailSettings> options, ILogger<EmailService> logger)
{
    private readonly EmailSettings _settings = options.Value;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_settings.SenderEmail) &&
        !string.IsNullOrWhiteSpace(_settings.SenderPassword);

    public async Task SendOtpEmailAsync(string toEmail, string otpCode)
    {
        if (!IsConfigured)
        {
            throw new InvalidOperationException(
                "Dịch vụ gửi email chưa được cấu hình. Vui lòng đặt EmailSettings:SenderEmail và EmailSettings:SenderPassword trong appsettings.json, hoặc SMTP_EMAIL và SMTP_APP_PASSWORD trong file .env khi chạy Docker Compose."
            );
        }

        var message = new MailMessage
        {
            From = new MailAddress(_settings.SenderEmail, _settings.SenderName),
            Subject = $"[VietFilm] Mã OTP đặt lại mật khẩu: {otpCode}",
            IsBodyHtml = true,
            Body = $"""
            <!DOCTYPE html>
            <html>
            <head>
              <meta charset="utf-8" />
            </head>
            <body style="margin: 0; padding: 0; background-color: #080a0f; font-family: 'Segoe UI', Arial, sans-serif; color: #f7f8fb;">
              <table align="center" border="0" cellpadding="0" cellspacing="0" width="100%" style="max-width: 600px; margin: 30px auto; background-color: #11151e; border: 1px solid #293040; border-radius: 16px; overflow: hidden;">
                <tr>
                  <td style="padding: 30px 40px; background: linear-gradient(135deg, #1a1528, #0b0f19); border-bottom: 1px solid #293040; text-align: center;">
                    <h1 style="margin: 0; font-size: 28px; color: #e63946; letter-spacing: -0.5px;">VietFilm</h1>
                    <p style="margin: 6px 0 0; color: #9da6b8; font-size: 13px; text-transform: uppercase; letter-spacing: 2px;">Cổng thông tin & Đánh giá Điện ảnh Việt</p>
                  </td>
                </tr>
                <tr>
                  <td style="padding: 40px;">
                    <h2 style="margin: 0 0 16px; font-size: 22px; color: #f7f8fb;">Yêu cầu đặt lại mật khẩu</h2>
                    <p style="margin: 0 0 24px; color: #d6dae3; font-size: 15px; line-height: 1.6;">
                      Chúng tôi nhận được yêu cầu đặt lại mật khẩu cho tài khoản liên kết với địa chỉ email này. Dưới đây là mã xác thực OTP của bạn:
                    </p>
                    
                    <div style="text-align: center; margin: 30px 0;">
                      <div style="display: inline-block; padding: 16px 36px; background: #171c27; border: 2px dashed #e63946; border-radius: 12px;">
                        <span style="font-size: 34px; font-weight: 800; letter-spacing: 8px; color: #ffbd3d; font-family: monospace;">{otpCode}</span>
                      </div>
                      <p style="margin: 12px 0 0; color: #e63946; font-size: 13px; font-weight: 600;">
                        ⏱ Mã có hiệu lực trong vòng 5 phút (lưu trữ trên Redis Cache)
                      </p>
                    </div>

                    <p style="margin: 24px 0 0; color: #9da6b8; font-size: 13px; line-height: 1.5; border-top: 1px solid #293040; padding-top: 20px;">
                      ⚠️ Nếu bạn không thực hiện yêu cầu này, vui lòng bỏ qua email. Mật khẩu của bạn vẫn an toàn.<br />
                      Tuyệt đối không chia sẻ mã này cho bất kỳ ai khác.
                    </p>
                  </td>
                </tr>
                <tr>
                  <td style="padding: 20px 40px; background-color: #0b0e15; border-top: 1px solid #293040; text-align: center; color: #6d7588; font-size: 12px;">
                    © 2026 VietFilm Cinema. Đồ án Dữ liệu NoSQL.
                  </td>
                </tr>
              </table>
            </body>
            </html>
            """
        };

        message.To.Add(toEmail);

        using var client = new SmtpClient(_settings.SmtpHost, _settings.SmtpPort)
        {
            EnableSsl = _settings.EnableSsl,
            Credentials = new NetworkCredential(_settings.SenderEmail, _settings.SenderPassword),
            Timeout = 15000
        };

        try
        {
            await client.SendMailAsync(message);
            logger.LogInformation("Đã gửi email OTP thành công tới {Email}", toEmail);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Lỗi khi gửi email OTP tới {Email}: {Message}", toEmail, ex.Message);
            throw;
        }
    }

    public async Task SendRegisterOtpEmailAsync(string toEmail, string otpCode, string fullName)
    {
        if (!IsConfigured)
        {
            throw new InvalidOperationException(
                "Dịch vụ gửi email chưa được cấu hình. Vui lòng đặt EmailSettings:SenderEmail và EmailSettings:SenderPassword trong appsettings.json, hoặc SMTP_EMAIL và SMTP_APP_PASSWORD trong file .env khi chạy Docker Compose."
            );
        }

        var message = new MailMessage
        {
            From = new MailAddress(_settings.SenderEmail, _settings.SenderName),
            Subject = $"[VietFilm] Mã OTP kích hoạt tài khoản: {otpCode}",
            IsBodyHtml = true,
            Body = $"""
            <!DOCTYPE html>
            <html>
            <head>
              <meta charset="utf-8" />
            </head>
            <body style="margin: 0; padding: 0; background-color: #080a0f; font-family: 'Segoe UI', Arial, sans-serif; color: #f7f8fb;">
              <table align="center" border="0" cellpadding="0" cellspacing="0" width="100%" style="max-width: 600px; margin: 30px auto; background-color: #11151e; border: 1px solid #293040; border-radius: 16px; overflow: hidden;">
                <tr>
                  <td style="padding: 30px 40px; background: linear-gradient(135deg, #1a1528, #0b0f19); border-bottom: 1px solid #293040; text-align: center;">
                    <h1 style="margin: 0; font-size: 28px; color: #e63946; letter-spacing: -0.5px;">VietFilm</h1>
                    <p style="margin: 6px 0 0; color: #9da6b8; font-size: 13px; text-transform: uppercase; letter-spacing: 2px;">Cổng thông tin & Đánh giá Điện ảnh Việt</p>
                  </td>
                </tr>
                <tr>
                  <td style="padding: 40px;">
                    <h2 style="margin: 0 0 16px; font-size: 22px; color: #f7f8fb;">Kích hoạt tài khoản mới</h2>
                    <p style="margin: 0 0 16px; color: #d6dae3; font-size: 15px; line-height: 1.6;">
                      Xin chào <strong>{fullName}</strong>,<br />
                      Cảm ơn bạn đã đăng ký tham gia cộng đồng VietFilm. Để hoàn tất việc tạo tài khoản và kích hoạt tài khoản của bạn, vui lòng nhập mã OTP xác thực dưới đây:
                    </p>
                    
                    <div style="text-align: center; margin: 30px 0;">
                      <div style="display: inline-block; padding: 16px 36px; background: #171c27; border: 2px dashed #e63946; border-radius: 12px;">
                        <span style="font-size: 34px; font-weight: 800; letter-spacing: 8px; color: #ffbd3d; font-family: monospace;">{otpCode}</span>
                      </div>
                      <p style="margin: 12px 0 0; color: #e63946; font-size: 13px; font-weight: 600;">
                        ⏱ Mã có hiệu lực trong vòng 5 phút (lưu trữ trên Redis Cache)
                      </p>
                    </div>

                    <p style="margin: 24px 0 0; color: #9da6b8; font-size: 13px; line-height: 1.5; border-top: 1px solid #293040; padding-top: 20px;">
                      ⚠️ Nếu bạn không đăng ký tài khoản tại VietFilm, vui lòng bỏ qua email này.<br />
                      Tuyệt đối không chia sẻ mã xác thực này cho người khác.
                    </p>
                  </td>
                </tr>
                <tr>
                  <td style="padding: 20px 40px; background-color: #0b0e15; border-top: 1px solid #293040; text-align: center; color: #6d7588; font-size: 12px;">
                    © 2026 VietFilm Cinema. Đồ án Dữ liệu NoSQL.
                  </td>
                </tr>
              </table>
            </body>
            </html>
            """
        };

        message.To.Add(toEmail);

        using var client = new SmtpClient(_settings.SmtpHost, _settings.SmtpPort)
        {
            EnableSsl = _settings.EnableSsl,
            Credentials = new NetworkCredential(_settings.SenderEmail, _settings.SenderPassword),
            Timeout = 15000
        };

        try
        {
            await client.SendMailAsync(message);
            logger.LogInformation("Đã gửi email kích hoạt tài khoản thành công tới {Email}", toEmail);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Lỗi khi gửi email kích hoạt tài khoản tới {Email}: {Message}", toEmail, ex.Message);
            throw;
        }
    }
}
