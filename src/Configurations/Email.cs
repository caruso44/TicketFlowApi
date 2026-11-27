using System.Net;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using Microsoft.Extensions.Options;

namespace TicketAPI.Configuration;

public class EmailSettings
{
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public string User { get; set; } = "";
    public string Password { get; set; } = "";
    public string From { get; set; } = "";
    public string ConfirmationUrl { get; set; } = ""; // ex: https://seusite.com/confirmar-email
    public int TokenExpirationHours { get; set; } = 48;
}

public interface IEmailService
{
    Task EnviarConfirmacaoAsync(string recipient, string token);
}

public class EmailService(IOptions<EmailSettings> options) : IEmailService
{
    private readonly EmailSettings _cfg = options.Value;

    public async Task EnviarConfirmacaoAsync(string recipient, string token)
    {
        var link = $"{_cfg.ConfirmationUrl}?email={Uri.EscapeDataString(recipient)}&token={Uri.EscapeDataString(token)}";
        var htmlLink = WebUtility.HtmlEncode(link);

        var msg = new MimeMessage();
        msg.From.Add(new MailboxAddress("TicketFlow", _cfg.From));
        msg.To.Add(MailboxAddress.Parse(recipient));
        msg.Subject = "Confirme seu e-mail";
        msg.Body = new BodyBuilder
        {
            HtmlBody = $"""
                <h2>Bem-vindo ao TicketFlow!</h2>
                <p>Clique no botão abaixo para confirmar seu e-mail:</p>
                <p><a href="{htmlLink}" style="background:#2563eb;color:#fff;padding:10px 18px;border-radius:6px;text-decoration:none">Confirmar e-mail</a></p>
                <p>Ou copie e cole este link no navegador:<br>{htmlLink}</p>
                <p>Seu código de confirmação:<br><code style="font-size:16px">{WebUtility.HtmlEncode(token)}</code></p>
                <p>Se você não criou uma conta, ignore este e-mail.</p>
                """,
            TextBody = $"Confirme seu e-mail acessando: {link}\n\nSeu código de confirmação: {token}"
        }.ToMessageBody();

        using var smtp = new SmtpClient { Timeout = 15000 };
        await smtp.ConnectAsync(_cfg.Host, _cfg.Port, SecureSocketOptions.Auto);
        if (!string.IsNullOrEmpty(_cfg.User))
            await smtp.AuthenticateAsync(_cfg.User, _cfg.Password);
        await smtp.SendAsync(msg);
        await smtp.DisconnectAsync(true);
    }
}

public static class EmailConfig
{
    public static IServiceCollection AddEmail(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<EmailSettings>(configuration.GetSection("Email"));
        services.AddScoped<IEmailService, EmailService>();
        return services;
    }
}
