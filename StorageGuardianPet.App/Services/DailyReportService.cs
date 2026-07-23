// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.IO;
using StorageGuardianPet.Core.Services;
using StorageGuardianPet.Reporting;

namespace StorageGuardianPet.Services;

public sealed record ReportSendResult(
    bool Success,
    bool Skipped,
    string Code,
    string Message,
    DateOnly? ReportDate = null,
    string? AttachmentPath = null);

public sealed class DailyReportService
{
    private readonly MonitorPipeClient _monitorClient;
    private readonly MailSettingsStore _settingsStore;
    private readonly WindowsCredentialStore _credentialStore;
    private readonly ReportSendStateStore _stateStore;
    private readonly SmtpMailSender _mailSender;
    private readonly ExcelReportGenerator _reportGenerator;
    private readonly string _reportDirectory;
    private readonly SemaphoreSlim _sendLock = new(1, 1);

    public DailyReportService(
        MonitorPipeClient monitorClient,
        MailSettingsStore settingsStore,
        WindowsCredentialStore credentialStore,
        ReportSendStateStore stateStore,
        SmtpMailSender mailSender,
        ExcelReportGenerator reportGenerator,
        string reportDirectory)
    {
        _monitorClient = monitorClient;
        _settingsStore = settingsStore;
        _credentialStore = credentialStore;
        _stateStore = stateStore;
        _mailSender = mailSender;
        _reportGenerator = reportGenerator;
        _reportDirectory = reportDirectory;
    }

    public Task<ReportSendResult> SendAutomaticIfNeededAsync(CancellationToken cancellationToken) =>
        SendLatestCompletedAsync(automatic: true, cancellationToken);

    public Task<ReportSendResult> SendManualAsync(CancellationToken cancellationToken) =>
        SendLatestCompletedAsync(automatic: false, cancellationToken);

    private async Task<ReportSendResult> SendLatestCompletedAsync(
        bool automatic,
        CancellationToken cancellationToken)
    {
        if (!await _sendLock.WaitAsync(0, cancellationToken))
        {
            return new ReportSendResult(false, true, "busy", "日报正在发送，请稍候");
        }

        try
        {
            var settings = _settingsStore.Load();
            if (automatic && !settings.EnableDailyReport)
            {
                return new ReportSendResult(false, true, "disabled", "自动日报未启用");
            }

            var errors = settings.Validate();
            var password = _credentialStore.ReadPassword();
            if (errors.Count > 0 || password is null)
            {
                return new ReportSendResult(false, true, "settings_missing", "请先完成邮件设置");
            }

            var state = _stateStore.Load();
            if (state.LastSuccessfulSendDate == BeijingTime.Today)
            {
                return new ReportSendResult(false, true, "already_sent", "今天已经发送过日报");
            }

            var allHistory = await _monitorClient.GetHistoryAsync(3650, cancellationToken);
            var reportDate = DailyReportDataBuilder.FindLatestCompletedDate(
                allHistory,
                BeijingTime.Today);
            if (reportDate is null)
            {
                return new ReportSendResult(false, true, "no_history", "没有找到今天之前的存储记录");
            }

            var runtimeHistory = await _monitorClient.GetRuntimeHistoryAsync(3650, cancellationToken);
            var applications = await _monitorClient.GetDailyApplicationHistoryAsync(
                reportDate.Value,
                cancellationToken);
            var document = DailyReportDataBuilder.Build(
                reportDate.Value,
                Environment.MachineName,
                runtimeHistory.FirstOrDefault(item => item.Date == reportDate.Value),
                allHistory,
                applications,
                BeijingTime.Now);

            Directory.CreateDirectory(_reportDirectory);
            var reportPath = Path.Combine(
                _reportDirectory,
                $"硬盘守护精灵_{reportDate.Value:yyyy-MM-dd}_存储报告.xlsx");
            await File.WriteAllBytesAsync(
                reportPath,
                _reportGenerator.Generate(document),
                cancellationToken);
            await _mailSender.SendReportAsync(
                settings,
                password,
                document,
                reportPath,
                cancellationToken);

            _stateStore.Save(new ReportSendState(BeijingTime.Today, reportDate.Value));
            return new ReportSendResult(
                true,
                false,
                "sent",
                $"{reportDate.Value:yyyy-MM-dd} 日报发送成功",
                reportDate.Value,
                reportPath);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return new ReportSendResult(false, false, "send_failed", "日报发送失败：" + exception.Message);
        }
        finally
        {
            _sendLock.Release();
        }
    }
}
