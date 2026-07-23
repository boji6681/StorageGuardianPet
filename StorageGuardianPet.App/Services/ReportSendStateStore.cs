// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.IO;
using System.Text.Json;

namespace StorageGuardianPet.Services;

public sealed record ReportSendState(DateOnly? LastSuccessfulSendDate, DateOnly? LastReportedDate);

public sealed class ReportSendStateStore
{
    private readonly string _filePath;

    public ReportSendStateStore(string filePath) => _filePath = filePath;

    public ReportSendState Load()
    {
        try
        {
            return File.Exists(_filePath)
                ? JsonSerializer.Deserialize<ReportSendState>(File.ReadAllText(_filePath))
                  ?? new ReportSendState(null, null)
                : new ReportSendState(null, null);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return new ReportSendState(null, null);
        }
    }

    public void Save(ReportSendState state)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        var temporaryPath = _filePath + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(state));
        File.Move(temporaryPath, _filePath, overwrite: true);
    }
}
