namespace StorageGuardianPet.Core.Models;

/// <summary>
/// 用于把多个进程实例合并到同一应用的稳定描述。
/// </summary>
public sealed record ProcessDescriptor(
    string ApplicationKey,
    string ApplicationName,
    string ProcessFileName,
    string? ExecutablePath);
