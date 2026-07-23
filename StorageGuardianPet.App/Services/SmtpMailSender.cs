// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.Net;
using MailKit.Security;
using MimeKit;
using StorageGuardianPet.Core.Services;
using StorageGuardianPet.Reporting;
using MailKitSmtpClient = MailKit.Net.Smtp.SmtpClient;

namespace StorageGuardianPet.Services;

public sealed class SmtpMailSender
{
    public async Task SendReportAsync(
        MailSettings settings,
        string password,
        DailyReportDocument report,
        string attachmentPath,
        CancellationToken cancellationToken)
    {
        var message = CreateMessage(settings);
        message.Subject = $"【硬盘守护精灵】{report.ReportDate:yyyy-MM-dd}存储报告";
        var builder = new BodyBuilder
        {
            TextBody = CreateTextBody(report),
            HtmlBody = CreateHtmlBody(report)
        };
        builder.Attachments.Add(attachmentPath);
        message.Body = builder.ToMessageBody();
        await SendAsync(settings, password, message, cancellationToken);
    }

    public async Task SendTestAsync(
        MailSettings settings,
        string password,
        CancellationToken cancellationToken)
    {
        var message = CreateMessage(settings);
        message.Subject = "【硬盘守护精灵】SMTP 设置测试";
        message.Body = new TextPart("plain")
        {
            Text = $"电脑：{Environment.MachineName}\n时间：{BeijingTime.Now:yyyy-MM-dd HH:mm:ss}\n\nSMTP 设置测试成功。"
        };
        await SendAsync(settings, password, message, cancellationToken);
    }

    private static MimeMessage CreateMessage(MailSettings settings)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress("硬盘守护精灵", settings.FromAddress.Trim()));
        foreach (var address in settings.ToAddresses
                     .Split([',', ';', '，', '；'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            message.To.Add(MailboxAddress.Parse(address));
        }
        if (message.To.Count == 0)
        {
            throw new InvalidOperationException("没有有效的收件邮箱");
        }
        return message;
    }

    private static async Task SendAsync(
        MailSettings settings,
        string password,
        MimeMessage message,
        CancellationToken cancellationToken)
    {
        using var client = new MailKitSmtpClient();
        client.Timeout = 30_000;
        await client.ConnectAsync(
            settings.SmtpHost.Trim(),
            settings.SmtpPort,
            MapSecurity(settings.SecurityMode),
            cancellationToken);
        if (!string.IsNullOrWhiteSpace(settings.UserName))
        {
            await client.AuthenticateAsync(settings.UserName.Trim(), password, cancellationToken);
        }
        await client.SendAsync(message, cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }

    private static SecureSocketOptions MapSecurity(MailSecurityMode mode) => mode switch
    {
        MailSecurityMode.SslOnConnect => SecureSocketOptions.SslOnConnect,
        MailSecurityMode.StartTls => SecureSocketOptions.StartTls,
        MailSecurityMode.None => SecureSocketOptions.None,
        _ => SecureSocketOptions.Auto
    };

    private static string CreateTextBody(DailyReportDocument report)
    {
        var lines = new List<string>
        {
            $"电脑名称：{report.MachineName}",
            $"报告日期：{report.ReportDate:yyyy-MM-dd}",
            $"监控运行时间：{FormatDuration(report.RuntimeSeconds)}",
            string.Empty,
            "存储设备："
        };
        lines.AddRange(report.Volumes.Select(volume =>
            $"{volume.VolumeId} {volume.DiskName} | 读取 {FormatBytes(volume.ReadBytes)} | 写入 {FormatBytes(volume.WriteBytes)} | 累计写入 {FormatBytes(volume.CumulativeWriteBytes)} | {volume.HealthText}"));
        lines.Add(string.Empty);
        lines.Add("详细应用读写记录见 Excel 附件。");
        return string.Join(Environment.NewLine, lines);
    }

    private static string CreateHtmlBody(DailyReportDocument report)
    {
        var rows = string.Join("", report.Volumes.Select(volume => $"""
            <tr>
              <td>{Html(volume.VolumeId)}</td><td>{Html(volume.DiskName)}</td>
              <td>{FormatBytes(volume.ReadBytes)}</td><td>{FormatBytes(volume.WriteBytes)}</td>
              <td>{FormatBytes(volume.CumulativeWriteBytes)}</td><td>{Html(volume.HealthText)}</td>
            </tr>
            """));
        return $"""
            <div style="font-family:'Microsoft YaHei',Arial;color:#253147">
              <h2>硬盘守护精灵 · 存储日报</h2>
              <p><b>电脑名称：</b>{Html(report.MachineName)}<br/>
                 <b>报告日期：</b>{report.ReportDate:yyyy-MM-dd}<br/>
                 <b>监控运行时间：</b>{FormatDuration(report.RuntimeSeconds)}</p>
              <table style="border-collapse:collapse" border="1" cellpadding="7">
                <thead><tr style="background:#4c8dff;color:white"><th>盘符</th><th>物理硬盘</th><th>读取</th><th>写入</th><th>累计写入</th><th>健康</th></tr></thead>
                <tbody>{rows}</tbody>
              </table>
              <p>详细应用读写记录见 Excel 附件。</p>
            </div>
            """;
    }

    private static string Html(string text) => WebUtility.HtmlEncode(text);

    private static string FormatBytes(long bytes)
    {
        var gib = Math.Max(0, bytes) / (1024d * 1024d * 1024d);
        return gib >= 1024 ? $"{gib / 1024:0.00} TB" : $"{gib:0.00} GB";
    }

    private static string FormatDuration(long seconds)
    {
        var duration = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return duration.Days > 0
            ? $"{duration.Days}天{duration.Hours}小时{duration.Minutes}分{duration.Seconds}秒"
            : $"{duration.Hours}小时{duration.Minutes}分{duration.Seconds}秒";
    }
}
