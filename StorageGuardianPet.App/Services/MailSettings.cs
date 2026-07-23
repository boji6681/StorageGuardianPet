// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.Net.Mail;

namespace StorageGuardianPet.Services;

public enum MailSecurityMode
{
    Auto,
    SslOnConnect,
    StartTls,
    None
}

public sealed record MailSettings(
    bool EnableDailyReport,
    string SmtpHost,
    int SmtpPort,
    MailSecurityMode SecurityMode,
    string UserName,
    string FromAddress,
    string ToAddresses)
{
    public static MailSettings Default { get; } = new(
        false,
        string.Empty,
        465,
        MailSecurityMode.Auto,
        string.Empty,
        string.Empty,
        string.Empty);

    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(SmtpHost)) errors.Add("请填写 SMTP 服务器");
        if (SmtpPort is < 1 or > 65535) errors.Add("SMTP 端口必须为 1-65535");
        if (string.IsNullOrWhiteSpace(FromAddress)) errors.Add("请填写发件邮箱");
        if (string.IsNullOrWhiteSpace(ToAddresses)) errors.Add("请填写收件邮箱");
        if (!string.IsNullOrWhiteSpace(FromAddress) && !MailAddress.TryCreate(FromAddress.Trim(), out _))
        {
            errors.Add("发件邮箱格式不正确");
        }

        var recipients = ToAddresses.Split(
            [',', ';', '，', '；'],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (recipients.Any(address => !MailAddress.TryCreate(address, out _)))
        {
            errors.Add("收件邮箱格式不正确");
        }
        return errors;
    }
}
