using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace NexComerce.Infrastructure.Security;

public class EmailOptions
{
    /// <summary>Log (development), Resend or Test (integration tests).</summary>
    public string Provider { get; set; } = "Log";
    public string From { get; set; } = "NexComerce <no-reply@nexcomerce.app>";
    public string? ReplyTo { get; set; }
    public string? ApiKey { get; set; }
    /// <summary>Public frontend URL used to build verification, reset and invitation links.</summary>
    public string FrontendUrl { get; set; } = "http://localhost:5173";
}

public record EmailMessage(string To, string Subject, string Html, string? Text = null, string? ToName = null);

public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}

/// <summary>Development sender: writes the full email (including links) to the application log.</summary>
public sealed class LogEmailSender(ILogger<LogEmailSender> logger) : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "EMAIL (log provider)\nTo: {To}\nSubject: {Subject}\n{Body}",
            message.To, message.Subject, message.Text ?? message.Html);
        return Task.CompletedTask;
    }
}

/// <summary>Resend (https://resend.com) sender. Requires Email:ApiKey and a verified domain.</summary>
public sealed class ResendEmailSender(HttpClient http, EmailOptions options, ILogger<ResendEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(options.ApiKey))
            throw new InvalidOperationException("Email:ApiKey no está configurada.");

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.resend.com/emails");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
        request.Content = JsonContent.Create(new
        {
            from = options.From,
            to = new[] { string.IsNullOrWhiteSpace(message.ToName) ? message.To : $"{message.ToName} <{message.To}>" },
            subject = message.Subject,
            html = message.Html,
            text = message.Text,
            reply_to = string.IsNullOrWhiteSpace(options.ReplyTo) ? null : options.ReplyTo
        });

        using var response = await http.SendAsync(request, cancellationToken);
        if (response.IsSuccessStatusCode) return;

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        logger.LogError("Resend rejected an email ({Status}): {Body}", (int)response.StatusCode, body);
        throw new InvalidOperationException("No se pudo enviar el correo transaccional.");
    }
}

public static class EmailTemplates
{
    private const string Brand = "#7C3AED";

    public static string Link(EmailOptions options, string path, string token, bool tokenInPath = false)
    {
        var baseUrl = options.FrontendUrl.TrimEnd('/');
        var cleanPath = path.TrimStart('/');
        return tokenInPath
            ? $"{baseUrl}/{cleanPath}/{Uri.EscapeDataString(token)}"
            : $"{baseUrl}/{cleanPath}?token={Uri.EscapeDataString(token)}";
    }

    public static EmailMessage VerifyEmail(string to, string name, string link) =>
        Build(to, name, "Verifica tu correo en NexComerce",
            "Confirma tu correo para proteger tu cuenta y recibir avisos importantes.",
            "Verificar mi correo", link,
            "Si no creaste esta cuenta, puedes ignorar este mensaje.");

    public static EmailMessage ResetPassword(string to, string name, string link) =>
        Build(to, name, "Restablece tu contraseña de NexComerce",
            "Recibimos una solicitud para cambiar tu contraseña. El enlace vence en 30 minutos y solo puede usarse una vez.",
            "Crear nueva contraseña", link,
            "Si no solicitaste este cambio, tu contraseña sigue siendo la misma. Revisa tu cuenta si ves actividad extraña.");

    public static EmailMessage Invitation(string to, string name, string businessName, string roleLabel, string link) =>
        Build(to, name, $"Te invitaron a {businessName} en NexComerce",
            $"Ingresa como {roleLabel} y define tu propia contraseña. La invitación vence en 7 días.",
            "Aceptar invitación", link,
            $"Si no esperabas esta invitación de {businessName}, puedes ignorar el mensaje.");

    public static EmailMessage PasswordChanged(string to, string name) =>
        Build(to, name, "Tu contraseña fue actualizada",
            "La contraseña de tu cuenta cambió correctamente y cerramos las demás sesiones activas.",
            null, null,
            "Si no hiciste este cambio, escribe a soporte de inmediato.");

    private static EmailMessage Build(string to, string name, string subject, string intro,
        string? actionLabel, string? actionUrl, string footer)
    {
        var safeName = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(name) ? "hola" : name);
        var safeIntro = WebUtility.HtmlEncode(intro);
        var safeFooter = WebUtility.HtmlEncode(footer);
        var button = actionLabel is not null && actionUrl is not null
            ? $"""
               <p style="margin:28px 0">
                 <a href="{WebUtility.HtmlEncode(actionUrl)}"
                    style="background:{Brand};color:#fff;text-decoration:none;padding:13px 22px;border-radius:12px;font-weight:700;display:inline-block">
                   {WebUtility.HtmlEncode(actionLabel)}
                 </a>
               </p>
               <p style="font-size:12px;color:#6b7280;word-break:break-all">Si el botón no funciona, copia este enlace:<br>{WebUtility.HtmlEncode(actionUrl)}</p>
               """
            : "";

        var html = $"""
            <!doctype html>
            <html lang="es">
              <body style="margin:0;background:#f7f5ff;font-family:Inter,Arial,sans-serif;color:#111827">
                <div style="max-width:560px;margin:0 auto;padding:32px 20px">
                  <div style="font-size:20px;font-weight:800;color:{Brand};margin-bottom:20px">NexComerce</div>
                  <div style="background:#fff;border:1px solid #ede9fe;border-radius:18px;padding:28px">
                    <h1 style="font-size:21px;margin:0 0 12px">Hola, {safeName}</h1>
                    <p style="font-size:14px;line-height:1.65;color:#374151;margin:0">{safeIntro}</p>
                    {button}
                    <p style="font-size:12px;line-height:1.6;color:#6b7280;margin:24px 0 0">{safeFooter}</p>
                  </div>
                  <p style="font-size:11px;color:#9ca3af;text-align:center;margin-top:20px">
                    NexComerce · Tu negocio en un solo lugar
                  </p>
                </div>
              </body>
            </html>
            """;

        var text = new StringBuilder()
            .AppendLine($"Hola, {name}")
            .AppendLine()
            .AppendLine(intro)
            .AppendLine()
            .AppendLine(actionUrl is null ? footer : $"{actionLabel}: {actionUrl}")
            .AppendLine()
            .AppendLine(footer)
            .ToString();

        return new EmailMessage(to, subject, html, text, name);
    }
}
