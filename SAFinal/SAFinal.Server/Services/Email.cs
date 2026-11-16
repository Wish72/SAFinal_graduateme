using System.Collections.Concurrent;
using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;

namespace SAFinal.Server.Services;

/// <summary>寄信服務。BR-09⑤：只傳收件信箱與驗證連結，不含修課資料。</summary>
public interface IEmailSender
{
    Task SendAsync(string to, string subject, string body, CancellationToken ct = default);
}

public sealed record SentMail(DateTimeOffset At, string To, string Subject, string Body);

/// <summary>未設定 SMTP 時使用：信件只存在記憶體並寫 log，方便展示與測試。</summary>
public class DevMailbox(TimeProvider clock, ILogger<DevMailbox> log) : IEmailSender
{
    private const int Capacity = 50;
    private readonly ConcurrentQueue<SentMail> _mails = new();

    public IReadOnlyList<SentMail> Recent => _mails.ToArray();

    public Task SendAsync(string to, string subject, string body, CancellationToken ct = default)
    {
        _mails.Enqueue(new SentMail(clock.GetUtcNow(), to, subject, body));
        while (_mails.Count > Capacity) _mails.TryDequeue(out _);
        log.LogInformation("[DevMailbox] 寄給 {To}：{Subject}\n{Body}", to, subject, body);
        return Task.CompletedTask;
    }
}

public class SmtpOptions
{
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public string User { get; set; } = "";
    public string Password { get; set; } = "";
    public string From { get; set; } = "noreply@cgu.edu.tw";
    public bool EnableSsl { get; set; } = true;
}

public class SmtpEmailSender(IOptions<SmtpOptions> options) : IEmailSender
{
    public async Task SendAsync(string to, string subject, string body, CancellationToken ct = default)
    {
        var o = options.Value;
        using var client = new SmtpClient(o.Host, o.Port) { EnableSsl = o.EnableSsl };
        if (!string.IsNullOrEmpty(o.User)) client.Credentials = new NetworkCredential(o.User, o.Password);
        using var msg = new MailMessage(o.From, to, subject, body);
        await client.SendMailAsync(msg, ct);
    }
}
