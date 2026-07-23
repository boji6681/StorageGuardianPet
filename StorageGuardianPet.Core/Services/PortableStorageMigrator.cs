// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

namespace StorageGuardianPet.Core.Services;

public sealed record PortableMigrationResult(
    int MigratedFileCount,
    IReadOnlyList<string> Warnings);

/// <summary>
/// 把旧版分散在 LocalAppData 和 ProgramData 的文件迁移到便携目录。
/// 每个文件先复制并校验长度，再删除旧文件；目标已存在时不会覆盖。
/// </summary>
public static class PortableStorageMigrator
{
    public static PortableMigrationResult MigrateUserData(
        PortableStorageLayout layout,
        string legacyUserDirectory)
    {
        layout.EnsureDirectories();
        var warnings = new List<string>();
        var migrated = 0;

        migrated += MoveIfTargetMissing(
            Path.Combine(legacyUserDirectory, "pet-position.json"),
            layout.PetPositionPath,
            warnings);
        migrated += MoveIfTargetMissing(
            Path.Combine(legacyUserDirectory, "mail-settings.json"),
            layout.MailSettingsPath,
            warnings);
        migrated += MoveIfTargetMissing(
            Path.Combine(legacyUserDirectory, "mail-send-state.json"),
            layout.MailSendStatePath,
            warnings);
        migrated += MoveDirectoryFiles(
            Path.Combine(legacyUserDirectory, "reports"),
            layout.ReportDirectory,
            warnings);
        migrated += MoveDirectoryFiles(
            Path.Combine(legacyUserDirectory, "logs"),
            layout.AppLogDirectory,
            warnings);

        TryDeleteEmptyDirectories(legacyUserDirectory);
        return new PortableMigrationResult(migrated, warnings);
    }

    public static PortableMigrationResult MigrateMachineData(
        PortableStorageLayout layout,
        string legacyMachineDirectory)
    {
        layout.EnsureDirectories();
        var warnings = new List<string>();
        var migrated = 0;
        var legacyDatabase = Path.Combine(
            legacyMachineDirectory,
            "data",
            "storage-history.db");

        if (File.Exists(legacyDatabase) && File.Exists(layout.DatabasePath))
        {
            warnings.Add("便携数据库已经存在，旧 ProgramData 数据库未覆盖并继续保留。");
        }
        else
        {
            migrated += MoveIfTargetMissing(legacyDatabase, layout.DatabasePath, warnings);
            migrated += MoveIfTargetMissing(
                legacyDatabase + "-wal",
                layout.DatabasePath + "-wal",
                warnings);
            migrated += MoveIfTargetMissing(
                legacyDatabase + "-shm",
                layout.DatabasePath + "-shm",
                warnings);
        }

        migrated += MoveDirectoryFiles(
            Path.Combine(legacyMachineDirectory, "logs"),
            layout.MonitorLogDirectory,
            warnings);
        TryDeleteEmptyDirectories(Path.Combine(legacyMachineDirectory, "data"));
        TryDeleteEmptyDirectories(Path.Combine(legacyMachineDirectory, "Monitor"));
        TryDeleteEmptyDirectories(legacyMachineDirectory);
        return new PortableMigrationResult(migrated, warnings);
    }

    private static int MoveDirectoryFiles(
        string sourceDirectory,
        string targetDirectory,
        ICollection<string> warnings)
    {
        if (!Directory.Exists(sourceDirectory))
        {
            return 0;
        }

        var migrated = 0;
        foreach (var sourcePath in Directory
                     .EnumerateFiles(sourceDirectory, "*", SearchOption.AllDirectories)
                     .ToArray())
        {
            var relativePath = Path.GetRelativePath(sourceDirectory, sourcePath);
            var targetPath = Path.Combine(targetDirectory, relativePath);
            if (File.Exists(targetPath))
            {
                targetPath = CreateLegacyTargetPath(targetPath);
            }

            migrated += MoveVerified(sourcePath, targetPath, warnings);
        }

        TryDeleteEmptyDirectories(sourceDirectory);
        return migrated;
    }

    private static int MoveIfTargetMissing(
        string sourcePath,
        string targetPath,
        ICollection<string> warnings)
    {
        if (!File.Exists(sourcePath))
        {
            return 0;
        }

        if (File.Exists(targetPath))
        {
            warnings.Add($"目标已存在，未覆盖旧文件：{sourcePath}");
            return 0;
        }

        return MoveVerified(sourcePath, targetPath, warnings);
    }

    private static int MoveVerified(
        string sourcePath,
        string targetPath,
        ICollection<string> warnings)
    {
        var temporaryPath = targetPath + ".migrating";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);
            File.Copy(sourcePath, temporaryPath, overwrite: true);
            if (new FileInfo(sourcePath).Length != new FileInfo(temporaryPath).Length)
            {
                throw new IOException("迁移副本长度校验失败");
            }

            File.Move(temporaryPath, targetPath, overwrite: false);
            File.Delete(sourcePath);
            return 1;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            TryDeleteFile(temporaryPath);
            warnings.Add($"迁移失败：{sourcePath}；{exception.Message}");
            return 0;
        }
    }

    private static string CreateLegacyTargetPath(string targetPath)
    {
        var directory = Path.GetDirectoryName(targetPath)!;
        var name = Path.GetFileNameWithoutExtension(targetPath);
        var extension = Path.GetExtension(targetPath);
        for (var index = 1; ; index++)
        {
            var candidate = Path.Combine(directory, $"{name}.legacy-{index}{extension}");
            if (!File.Exists(candidate))
            {
                return candidate;
            }
        }
    }

    private static void TryDeleteEmptyDirectories(string directory)
    {
        try
        {
            if (!Directory.Exists(directory))
            {
                return;
            }

            foreach (var child in Directory.GetDirectories(directory))
            {
                TryDeleteEmptyDirectories(child);
            }

            if (!Directory.EnumerateFileSystemEntries(directory).Any())
            {
                Directory.Delete(directory);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // 旧目录无法删除不影响便携目录继续使用。
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // 临时文件将在下次迁移时覆盖。
        }
    }
}
