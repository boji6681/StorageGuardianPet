// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using Microsoft.Data.Sqlite;
using System.IO.Compression;
using System.Text;
using StorageGuardianPet.Core;
using StorageGuardianPet.Core.Models;
using StorageGuardianPet.Core.Services;
using StorageGuardianPet.Database;
using StorageGuardianPet.Reporting;
using StorageGuardianPet.Services;

namespace StorageGuardianPet.SelfTests;

internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length == 2 &&
            string.Equals(args[0], "--verify-database-copy", StringComparison.OrdinalIgnoreCase))
        {
            return VerifyDatabaseCopy(args[1]);
        }

        if (args.Length == 2 &&
            string.Equals(args[0], "--generate-sample-report", StringComparison.OrdinalIgnoreCase))
        {
            return GenerateSampleReport(args[1]);
        }

        var failures = new List<string>();
        Run("项目原创身份标记", TestProjectIdentity, failures);
        Run("位置限制", TestPositionClamping, failures);
        Run("无效位置回退", TestInvalidPositionFallback, failures);
        Run("位置保存与读取", TestPositionPersistence, failures);
        Run("损坏配置恢复", TestCorruptPositionRecovery, failures);
        Run("桌宠磁盘活动阈值", TestPetDiskActivityDetection, failures);
        Run("桌宠局部互动区域", TestPetInteractionRegions, failures);
        Run("系统预览快照", TestSystemPreview, failures);
        Run("Windows 服务 ImagePath 解析", TestWindowsServiceImagePathParsing, failures);
        Run("监控服务路径版本与协议联合校验", TestMonitorServiceCompatibility, failures);
        Run("历史筛选保留全部已识别盘符", TestHistoryVolumeFilter, failures);
        Run("容量刷新保持盘符按钮稳定", TestStableVolumeSelectors, failures);
        Run("固定北京时间边界", TestBeijingTimeBoundary, failures);
        Run("电脑开机时长格式化", TestSystemUptimeFormatting, failures);
        Run("NVMe SMART 日志解析", TestNvmeHealthLogParsing, failures);
        Run("NVMe 控制器身份解析", TestNvmeIdentityParsing, failures);
        Run("ATA 设备身份与转速解析", TestAtaIdentityParsing, failures);
        Run("ATA SMART 与健康状态解析", TestAtaSmartParsing, failures);
        Run("ATA 规则型号固件属性三重匹配", TestAtaRuleMatching, failures);
        Run("ATA 厂商计数可信解释与诚实降级", TestAtaVendorInterpretation, failures);
        Run("健康状态显示不混淆百分比", TestDiskHealthDisplay, failures);
        Run("硬盘字段来源与未验证状态", TestDiskEvidenceFormatting, failures);
        Run("硬盘寿命读写量格式化", TestDiskLifetimeFormatting, failures);
        Run("ATA 厂商 GB 展示口径", TestAtaVendorGigabyteDisplay, failures);
        Run("脱敏硬盘诊断文档", TestDiskDiagnosticDocument, failures);
        Run("硬盘厂商品牌识别", TestStorageDeviceBrandResolution, failures);
        Run("按卷隔离读写统计", TestVolumeIoIsolation, failures);
        Run("同应用多进程合并", TestApplicationAggregation, failures);
        Run("按事件时间拆分小时统计", TestHourlyAggregation, failures);
        Run("物理磁盘实际 I/O 按日按小时统计", TestPhysicalDiskIoAggregation, failures);
        Run("ETW 与 PhysicalDisk 计数器一致性校验", TestPhysicalIoCrossValidation, failures);
        Run("物理 I/O 较大偏差识别", TestPhysicalIoCrossValidationMismatch, failures);
        Run("物理计数器重置后安全重建基线", TestPhysicalIoCounterReset, failures);
        Run("缓存型高读取使用同区间估算", TestCacheReadEstimation, failures);
        Run("跨日统计自动重置", TestDailyReset, failures);
        Run("读写量格式化", TestByteSizeFormatting, failures);
        Run("写入异常阈值", TestWriteWarningThreshold, failures);
        Run("SQLite 旧库升级", TestSqliteMigration, failures);
        Run("SQLite 保存与恢复", TestSqlitePersistence, failures);
        Run("日报最近历史日期回退", TestLatestCompletedReportDate, failures);
        Run("日报汇总数据", TestDailyReportData, failures);
        Run("Excel 日报结构", TestExcelReportPackage, failures);
        Run("便携目录结构", TestPortableStorageLayout, failures);
        Run("主题配置保存与损坏恢复", TestThemePreferencePersistence, failures);
        Run("旧用户数据迁移", TestPortableUserDataMigration, failures);
        Run("旧监控数据迁移", TestPortableMachineDataMigration, failures);
        Run("便携 SMTP 密码加密", TestPortablePasswordEncryption, failures);

        Console.WriteLine();
        if (failures.Count == 0)
        {
            Console.WriteLine("全部 47 项自检通过。");
            return 0;
        }

        Console.Error.WriteLine($"自检失败：{failures.Count} 项");
        foreach (var failure in failures)
        {
            Console.Error.WriteLine($"- {failure}");
        }

        return 1;
    }

    private static void TestProjectIdentity()
    {
        Assert(ProjectIdentity.OriginalAuthor == "boji6681", "原创作者标记不正确");
        Assert(ProjectIdentity.ProjectId == "SGP-2026-BOJI6681", "项目唯一编号不正确");
        Assert(ProjectIdentity.Version == "0.12.1", "项目身份版本没有同步更新");
        Assert(
            ProjectIdentity.RepositoryUrl == "https://github.com/boji6681/StorageGuardianPet",
            "原始项目地址不正确");

        using var manifest = typeof(Program).Assembly.GetManifestResourceStream(
            "StorageGuardianPet.OriginalityManifest.json");
        Assert(manifest is not null, "程序集未内嵌原创身份清单");
        using var reader = new StreamReader(manifest!);
        var manifestText = reader.ReadToEnd();
        Assert(manifestText.Contains(ProjectIdentity.ProjectId, StringComparison.Ordinal),
            "内嵌原创身份清单缺少项目唯一编号");
        Assert(manifestText.Contains(ProjectIdentity.RepositoryUrl, StringComparison.Ordinal),
            "内嵌原创身份清单缺少原始项目地址");
    }

    private static void TestWindowsServiceImagePathParsing()
    {
        const string expected = @"C:\便携版\Runtime\Monitor\硬盘桌面助手监控服务.exe";
        Assert(
            WindowsServiceImagePathParser.ExtractExecutablePath($"\"{expected}\" --service") == expected,
            "带引号和参数的服务 ImagePath 解析失败");
        Assert(
            WindowsServiceImagePathParser.ExtractExecutablePath(expected + " --service") == expected,
            "不带引号的服务 ImagePath 解析失败");
        Assert(
            WindowsServiceImagePathParser.ExtractExecutablePath("invalid service path") is null,
            "无 EXE 的无效 ImagePath 被错误接受");
    }

    private static void TestMonitorServiceCompatibility()
    {
        const string expectedPath = @"C:\Portable\Runtime\Monitor\硬盘桌面助手监控服务.exe";
        var now = new DateTimeOffset(2026, 7, 26, 11, 0, 0, TimeSpan.FromHours(8));
        var health = new IoMonitorHealthSnapshot(
            now.AddMinutes(-1),
            10,
            5,
            0,
            4,
            2,
            0,
            64,
            "warming_up",
            "正在预热",
            null,
            []);
        var currentSnapshot = new MonitorSnapshot(
            now,
            DateOnly.FromDateTime(now.DateTime),
            true,
            "active",
            "监控中",
            [],
            [],
            health,
            MonitorProtocol.CurrentVersion,
            "0.12.1");

        var wrongPath = MonitorServiceCompatibility.Evaluate(
            expectedPath,
            @"C:\OldPortable\Runtime\Monitor\硬盘桌面助手监控服务.exe",
            "0.12.1",
            "0.12.1",
            currentSnapshot);
        Assert(!wrongPath.IsCompatible && wrongPath.Code == "service_path_mismatch",
            "旧便携目录中的注册服务被误判为当前版本");

        var oldSnapshot = currentSnapshot with
        {
            IoHealth = null,
            ProtocolVersion = 0,
            ServiceVersion = null
        };
        var oldProtocol = MonitorServiceCompatibility.Evaluate(
            expectedPath,
            expectedPath,
            "0.12.1",
            "0.12.1",
            oldSnapshot);
        Assert(!oldProtocol.IsCompatible && oldProtocol.Code == "snapshot_version_mismatch",
            "缺少版本、协议和 IoHealth 的旧快照被误判为兼容");

        var compatible = MonitorServiceCompatibility.Evaluate(
            expectedPath,
            expectedPath,
            "0.12.1",
            "0.12.1",
            currentSnapshot);
        Assert(compatible.IsCompatible && compatible.Code == "compatible",
            "路径、文件版本、快照版本、协议与 IoHealth 全部匹配时仍未通过验证");
    }

    private static int VerifyDatabaseCopy(string databasePath)
    {
        try
        {
            var repository = new SqliteStatisticsRepository(databasePath);
            repository.Initialize();
            var history = repository.GetHistory(3650);
            Console.WriteLine($"数据库升级验证通过：{history.Count} 条每日记录");
            foreach (var item in history.Take(10))
            {
                Console.WriteLine(
                    $"{item.Date:yyyy-MM-dd} {item.VolumeId} " +
                    $"R={item.ReadBytes} W={item.WriteBytes}");
            }

            Console.WriteLine(
                $"小时应用记录：{repository.GetHourlyApplicationHistory(3650).Count} 条");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine("数据库升级验证失败：" + exception);
            return 2;
        }
    }

    private static int GenerateSampleReport(string outputPath)
    {
        try
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(outputPath));
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllBytes(outputPath, new ExcelReportGenerator().Generate(CreateSampleReportDocument()));
            Console.WriteLine(Path.GetFullPath(outputPath));
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine("样例日报生成失败：" + exception);
            return 2;
        }
    }

    private static void TestPositionClamping()
    {
        var result = PetPositionCalculator.Clamp(
            new PetPosition(5000, -300),
            windowWidth: 96,
            windowHeight: 96,
            boundsLeft: 0,
            boundsTop: 0,
            boundsWidth: 1920,
            boundsHeight: 1080);

        AssertEqual(1816d, result.Left, "右侧限制不正确");
        AssertEqual(8d, result.Top, "顶部限制不正确");
    }

    private static void TestInvalidPositionFallback()
    {
        var result = PetPositionCalculator.Clamp(
            new PetPosition(double.NaN, double.PositiveInfinity),
            96, 96, 0, 0, 1920, 1080);

        AssertEqual(1816d, result.Left, "无效横坐标未回退到右侧");
        AssertEqual(976d, result.Top, "无效纵坐标未回退到底部");
    }

    private static void TestPositionPersistence()
    {
        WithTemporaryStore((store, _) =>
        {
            var expected = new PetPosition(123.5, 456.25);
            store.Save(expected);
            var actual = store.Load();

            Assert(actual is not null, "保存后未读取到位置");
            AssertEqual(expected.Left, actual!.Left, "横坐标不一致");
            AssertEqual(expected.Top, actual.Top, "纵坐标不一致");
        });
    }

    private static void TestCorruptPositionRecovery()
    {
        WithTemporaryStore((store, filePath) =>
        {
            File.WriteAllText(filePath, "{这不是有效的 JSON");
            Assert(store.Load() is null, "损坏配置应返回空值");
        });
    }

    private static void TestSystemPreview()
    {
        var service = new SystemPreviewService();
        Assert(!string.IsNullOrWhiteSpace(service.MachineName), "电脑名称为空");

        var volumes = service.GetReadyVolumes();
        Assert(volumes.All(item => !string.IsNullOrWhiteSpace(item.DisplayName)), "卷名称为空");
        Assert(volumes.All(item => !string.IsNullOrWhiteSpace(item.Id)), "卷标识为空");
        Assert(volumes.Select(item => item.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() == volumes.Count,
            "卷标识不唯一");
        Assert(volumes.All(item => item.SelectorLabel.EndsWith(':')), "选择按钮没有使用盘符");
    }

    private static void TestHistoryVolumeFilter()
    {
        var options = VolumeFilterOptionsBuilder.Build(
            ["C:", "D:", "E:\\"],
            ["C:", "F:"]);

        Assert(options.SequenceEqual(["C:", "D:", "E:", "F:"]),
            "当前小时只有 C 盘有记录时，筛选器漏掉了其他已识别盘符");
    }

    private static void TestStableVolumeSelectors()
    {
        VolumePreview[] current =
        [
            new("C:", "C:", "系统盘 (C:)", "容量 500 GB · 可用 200 GB"),
            new("D:", "D:", "数据盘 (D:)", "容量 1000 GB · 可用 800 GB")
        ];
        VolumePreview[] capacityChanged =
        [
            new("C:", "C:", "系统盘 (C:)", "容量 500 GB · 可用 199 GB"),
            new("D:", "D:", "数据盘 (D:)", "容量 1000 GB · 可用 799 GB")
        ];
        VolumePreview[] diskAdded =
        [
            .. capacityChanged,
            new("E:", "E:", "移动设备 (E:)", "容量 64 GB · 可用 60 GB")
        ];

        Assert(VolumeSelectorComparer.HaveSameSelectors(current, capacityChanged),
            "只改变剩余空间时错误地要求重建盘符按钮");
        Assert(!VolumeSelectorComparer.HaveSameSelectors(current, diskAdded),
            "新增盘符时没有要求更新盘符按钮");
    }

    private static void TestBeijingTimeBoundary()
    {
        var beforeMidnight = BeijingTime.Convert(
            new DateTimeOffset(2026, 7, 21, 15, 59, 59, TimeSpan.Zero));
        var atMidnight = BeijingTime.Convert(
            new DateTimeOffset(2026, 7, 21, 16, 0, 0, TimeSpan.Zero));

        Assert(beforeMidnight.Offset == TimeSpan.FromHours(8), "北京时间不是固定 UTC+8");
        Assert(BeijingTime.GetDate(beforeMidnight) == new DateOnly(2026, 7, 21) &&
               BeijingTime.GetHour(beforeMidnight) == 23,
            "北京时间零点前的日期或小时不正确");
        Assert(BeijingTime.GetDate(atMidnight) == new DateOnly(2026, 7, 22) &&
               BeijingTime.GetHour(atMidnight) == 0,
            "北京时间零点没有切换到新一天");
    }

    private static void TestSystemUptimeFormatting()
    {
        Assert(
            SystemUptimeFormatter.Format(new TimeSpan(0, 23, 38, 25)) ==
            "23小时38分25秒",
            "不满 24 小时的开机时长格式不正确");
        Assert(
            SystemUptimeFormatter.Format(new TimeSpan(1, 1, 3, 52)) ==
            "1天1小时3分52秒",
            "满 24 小时的开机时长格式不正确");
    }

    private static void TestNvmeHealthLogParsing()
    {
        var log = new byte[NvmeHealthLogParser.RequiredLength];
        log[0] = 0;
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(
            log.AsSpan(1, 2),
            320);
        log[5] = 4;
        System.Buffers.Binary.BinaryPrimitives.WriteUInt64LittleEndian(
            log.AsSpan(32, 8),
            56_060_547);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt64LittleEndian(
            log.AsSpan(48, 8),
            58_572_266);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt64LittleEndian(
            log.AsSpan(112, 8),
            248);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt64LittleEndian(
            log.AsSpan(128, 8),
            12_215);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt64LittleEndian(
            log.AsSpan(160, 8),
            3);

        Assert(NvmeHealthLogParser.TryParse(log, out var parsed),
            "标准 512 字节 NVMe 日志解析失败");
        Assert(parsed is not null, "NVMe 日志没有返回解析结果");
        Assert(parsed!.TemperatureCelsius == 47, "NVMe 温度换算不正确");
        Assert(parsed.PercentageUsed == 4, "NVMe 已用寿命百分比不正确");
        Assert(parsed.DataUnitsRead == 56_060_547, "NVMe 主机累计读取单位不正确");
        Assert(parsed.DataUnitsWritten == 58_572_266, "NVMe 主机累计写入单位不正确");
        Assert(parsed.PowerCycles == 248, "NVMe 通电次数不正确");
        Assert(parsed.PowerOnHours == 12_215, "NVMe 通电时间不正确");
        Assert(parsed.MediaErrors == 3, "NVMe 介质错误计数不正确");
        Assert(
            NvmeHealthLogParser.ConvertDataUnitsToBytes(1) == 512_000,
            "NVMe 数据单位换算不正确");
        Assert(
            NvmeHealthLogParser.ConvertDataUnitsToBytes(0) is null,
            "未报告的 NVMe 数据单位没有保持为空");

        log[5] = 125;
        Assert(NvmeHealthLogParser.TryParse(log, out var overLife) &&
               overLife?.PercentageUsed == 125,
            "NVMe Percentage Used 超过 100 时被错误截断");
    }

    private static void TestNvmeIdentityParsing()
    {
        var data = new byte[NvmeIdentifyControllerParser.RequiredLength];
        Encoding.ASCII.GetBytes("2139GJ466105".PadRight(20)).CopyTo(data, 4);
        Encoding.ASCII.GetBytes("WDS500G1X0E-00AFY0".PadRight(40)).CopyTo(data, 24);
        Encoding.ASCII.GetBytes("614600WD".PadRight(8)).CopyTo(data, 64);

        Assert(NvmeIdentifyControllerParser.TryParse(data, out var parsed),
            "NVMe Identify Controller 解析失败");
        Assert(parsed?.SerialNumber == "2139GJ466105", "NVMe 厂商序列号解析错误");
        Assert(parsed?.Model == "WDS500G1X0E-00AFY0", "NVMe 型号解析错误");
        Assert(parsed?.FirmwareVersion == "614600WD", "NVMe 固件解析错误");
    }

    private static void TestAtaIdentityParsing()
    {
        var data = new byte[AtaIdentifyParser.RequiredLength];
        WriteAtaString(data, 10, 10, "179HL69MS");
        WriteAtaString(data, 23, 4, "MS2OA810");
        WriteAtaString(data, 27, 20, "TOSHIBA DT01ACA100");
        WriteAtaWord(data, 76, 0x000E);
        WriteAtaWord(data, 77, 0x0004);
        WriteAtaWord(data, 82, 0x0001);
        WriteAtaWord(data, 217, 7200);

        Assert(AtaIdentifyParser.TryParse(data, out var parsed),
            "ATA IDENTIFY DEVICE 解析失败");
        Assert(parsed?.SerialNumber == "179HL69MS", "ATA 序列号解析错误");
        Assert(parsed?.Model == "TOSHIBA DT01ACA100", "ATA 型号解析错误");
        Assert(parsed?.FirmwareVersion == "MS2OA810", "ATA 固件解析错误");
        Assert(parsed?.SpindleSpeedRpm == 7200, "机械硬盘转速解析错误");
        Assert(parsed?.CurrentTransferMode == "SATA/300", "当前 SATA 模式解析错误");
        Assert(parsed?.MaximumTransferMode == "SATA/600", "最大 SATA 模式解析错误");
        Assert(parsed?.SmartSupported == true, "ATA SMART 支持位解析错误");
    }

    private static void TestAtaSmartParsing()
    {
        var data = new byte[AtaSmartDataParser.RequiredLength];
        var thresholds = new byte[AtaSmartDataParser.RequiredLength];
        WriteSmartAttribute(data, 0, 0x09, 100, 100, 11_358);
        WriteSmartAttribute(data, 1, 0x0C, 100, 100, 893);
        WriteSmartAttribute(data, 2, 0xC2, 100, 100, 36);
        WriteSmartAttribute(data, 3, 0x05, 100, 100, 0);
        WriteSmartThreshold(thresholds, 0, 0x09, 0);
        WriteSmartThreshold(thresholds, 1, 0x0C, 0);
        WriteSmartThreshold(thresholds, 2, 0xC2, 0);
        WriteSmartThreshold(thresholds, 3, 0x05, 16);

        Assert(AtaSmartDataParser.TryParse(data, thresholds, false, out var parsed),
            "ATA SMART 数据解析失败");
        Assert(parsed?.TemperatureCelsius == 36, "ATA SMART 温度解析错误");
        Assert(parsed?.PowerOnHours == 11_358, "ATA SMART 通电时间解析错误");
        Assert(parsed?.PowerCycleCount == 893, "ATA SMART 通电次数解析错误");
        Assert(parsed?.HealthState == DiskHealthState.Healthy,
            "正常 ATA SMART 数据被错误标记为警告");

        WriteSmartAttribute(data, 3, 0x05, 100, 100, 2);
        Assert(AtaSmartDataParser.TryParse(data, thresholds, false, out var warning),
            "ATA SMART 警告数据解析失败");
        Assert(warning?.HealthState == DiskHealthState.Warning &&
               warning.HealthDetail?.Contains("重映射扇区", StringComparison.Ordinal) == true,
            "机械硬盘关键扇区异常没有给出明确原因");
    }

    private static void TestDiskHealthDisplay()
    {
        Assert(
            DiskHealthDisplayFormatter.Format(DiskHealthState.Healthy, "SSD", 2) ==
            "寿命 98%",
            "SSD 寿命百分比显示错误");
        Assert(
            DiskHealthDisplayFormatter.Format(DiskHealthState.Warning, "SSD", 0) == "警告",
            "警告状态仍错误拼接为警告 100%");
        Assert(
            DiskHealthDisplayFormatter.Format(DiskHealthState.Healthy, "HDD", 0) == "健康",
            "机械硬盘被错误显示 SSD 寿命百分比");
    }

    private static void TestPetDiskActivityDetection()
    {
        var detector = new PetDiskActivityDetector();
        Assert(
            detector.Update(true, "C:", 10_000, 10_000) == PetDiskActivity.Idle,
            "第一个快照不应误报磁盘活动");
        Assert(
            detector.Update(true, "C:", 500_000, 100_000) == PetDiskActivity.Idle,
            "低强度后台 I/O 没有被过滤");
        Assert(
            detector.Update(true, "C:", 2_000_000, 120_000) == PetDiskActivity.Reading,
            "有效读取没有触发读取状态");
        Assert(
            detector.Update(true, "C:", 2_010_000, 700_000) == PetDiskActivity.Writing,
            "有效写入没有触发写入状态");
        Assert(
            detector.Update(true, "D:", 9_000_000, 9_000_000) == PetDiskActivity.Idle,
            "切换盘符时不应把累计量误认为新活动");
    }

    private static void TestPetInteractionRegions()
    {
        Assert(
            PetInteractionRegionResolver.Resolve(20, 15, 100, 100) ==
            PetInteractionRegion.Ears,
            "耳朵热点识别错误");
        Assert(
            PetInteractionRegionResolver.Resolve(86, 56, 100, 100) ==
            PetInteractionRegion.Tail,
            "尾巴热点识别错误");
        Assert(
            PetInteractionRegionResolver.Resolve(52, 55, 100, 100) ==
            PetInteractionRegion.Body,
            "身体热点识别错误");
        Assert(
            PetInteractionRegionResolver.Resolve(48, 86, 100, 100) ==
            PetInteractionRegion.Paws,
            "爪子热点识别错误");
        Assert(
            PetInteractionRegionResolver.Resolve(-1, 20, 100, 100) ==
            PetInteractionRegion.None,
            "越界坐标没有安全降级");
    }

    private static void TestAtaRuleMatching()
    {
        var pack = DeviceRulePackLoader.LoadDefault();
        Assert(pack.SchemaVersion == 1 && pack.AtaRules.Length > 0,
            "内嵌设备规则包没有正确加载");

        byte[] attributes = [0x09, 0x0C, 0xC2, 0xE7, 0xF1, 0xF2];
        var match = AtaSmartRuleMatcher.Match(
            pack,
            "KINGSTON SA400S37240G",
            "S1Z40102",
            attributes);
        Assert(match?.Rule.RuleId == "ata.kingston.a400.s1z.phison.v1",
            "Kingston A400 样机规则没有命中");
        Assert(AtaSmartRuleMatcher.Match(
                pack,
                "KINGSTON SA400S37240G",
                "UNKNOWN",
                attributes) is null,
            "固件不匹配时仍错误套用厂商规则");
        Assert(AtaSmartRuleMatcher.Match(
                pack,
                "KINGSTON SA400S37240G",
                "S1Z40102",
                [0x09, 0x0C, 0xE7, 0xF1]) is null,
            "属性签名不完整时仍错误套用厂商规则");
    }

    private static void TestAtaVendorInterpretation()
    {
        var data = new byte[AtaSmartDataParser.RequiredLength];
        WriteSmartAttribute(data, 0, 0x09, 100, 100, 22_166);
        WriteSmartAttribute(data, 1, 0x0C, 100, 100, 2_859);
        WriteSmartAttribute(data, 2, 0xC2, 43, 66, 43);
        WriteSmartAttribute(data, 3, 0xE7, 76, 76, 76);
        WriteSmartAttribute(data, 4, 0xF1, 100, 100, 26_089);
        WriteSmartAttribute(data, 5, 0xF2, 100, 100, 18_785);
        var pack = DeviceRulePackLoader.LoadDefault();
        var rule = AtaSmartRuleMatcher.Match(
            pack,
            "KINGSTON SA400S37240G",
            "S1Z40102",
            AtaSmartDataParser.ReadAttributeIds(data));

        Assert(AtaSmartDataParser.TryParse(
                data,
                Array.Empty<byte>(),
                true,
                rule,
                out var verified),
            "匹配规则后的 ATA SMART 数据解析失败");
        Assert(verified?.WearPercent == 24, "SSD 寿命剩余没有按厂商规则解释");
        Assert(verified?.HostReadsRawUnits == 18_785 &&
               verified.HostWritesRawUnits == 26_089 &&
               verified.HostCounterUnitBytes == 1_000_000_000 &&
               verified.HostCounterDisplayMode == AtaHostCounterDisplayMode.RawGigabytes,
            "Kingston 主机总读写没有按 1 GB 单位解释");
        Assert(verified?.RawAttributes?.Any(item =>
                   item.Id == 0xF2 && item.RawValue == 18_785) == true,
            "ATA 原始 SMART 属性没有保留给诊断导出");
        Assert(verified?.MatchedRuleId == "ata.kingston.a400.s1z.phison.v1",
            "解析结果没有记录命中的规则编号");
        Assert(verified?.HealthState == DiskHealthState.Unknown,
            "缺少 SMART 阈值表时被错误宣告为健康");

        Assert(AtaSmartDataParser.TryParse(
                data,
                Array.Empty<byte>(),
                true,
                null,
                out var unverified),
            "未匹配规则时 ATA SMART 基础解析失败");
        Assert(unverified is not null &&
               unverified.WearPercent is null &&
               unverified.HostReadsRawUnits is null &&
               unverified.HostWritesRawUnits is null &&
               unverified.HasUnverifiedVendorCounters,
            "未匹配规则时仍猜测厂商寿命或主机总读写数据");
    }

    private static void TestDiskEvidenceFormatting()
    {
        DiskFieldEvidence[] evidence =
        [
            new(
                DiskEvidenceFields.Identity,
                "NVMe Identify Controller",
                DiskEvidenceConfidence.ProtocolVerified,
                "协议身份"),
            new(
                DiskEvidenceFields.LifetimeRead,
                "未匹配设备规则",
                DiskEvidenceConfidence.Unverified,
                "主机总读取解释未验证"),
            new(
                DiskEvidenceFields.PowerCycles,
                "设备未提供",
                DiskEvidenceConfidence.Unavailable,
                "设备未提供通电次数")
        ];
        var summary = DiskEvidenceFormatter.FormatSummary(evidence);
        var issues = DiskEvidenceFormatter.FormatIssues(evidence);
        Assert(summary.Contains("协议验证 1 项", StringComparison.Ordinal) &&
               summary.Contains("解释未验证 1 项", StringComparison.Ordinal),
            "字段来源汇总不正确");
        Assert(issues.Contains("主机总读取解释未验证", StringComparison.Ordinal) &&
               issues.Contains("设备未提供通电次数", StringComparison.Ordinal),
            "未验证或未提供字段没有明确说明");
    }

    private static void TestDiskLifetimeFormatting()
    {
        Assert(DiskLifetimeFormatter.Format(null) == "--", "空寿命数据没有显示为 --");
        Assert(
            DiskLifetimeFormatter.Format(1_073_741_824) == "1 GB",
            "硬盘寿命数据没有使用硬盘工具兼容口径");
    }

    private static void TestAtaVendorGigabyteDisplay()
    {
        Assert(
            DiskLifetimeFormatter.FormatRawGigabytes(18_785) == "18,785 GB",
            "厂商定义的原始 GB 被错误二次换算");
        Assert(
            DiskLifetimeFormatter.Format(18_785_000_000_000) != "18,785 GB",
            "测试前提无效：统一字节口径意外等于厂商原始 GB 口径");
    }

    private static void TestDiskDiagnosticDocument()
    {
        var disk = new PhysicalDiskHealthSnapshot(
            "0",
            "KINGSTON SA400S37240G",
            "50026B7380634C6B",
            "SSD",
            "SATA",
            DiskHealthState.Healthy,
            43,
            null,
            24,
            22_166,
            null,
            null,
            ["C:"],
            Manufacturer: "Kingston",
            FirmwareVersion: "S1Z40102",
            PowerCycleCount: 2_859,
            MatchedRuleId: "ata.kingston.a400.s1z.phison.v1",
            RulePackVersion: "test",
            LifetimeReadDisplayGigabytes: 18_785,
            LifetimeWriteDisplayGigabytes: 26_089,
            RawSmartAttributes:
            [
                new AtaSmartAttributeSnapshot(0xF2, 100, 100, 18_785, null)
            ]);
        var generatedAt = new DateTimeOffset(2026, 7, 24, 8, 0, 0, TimeSpan.FromHours(8));
        var ioHealth = new IoMonitorHealthSnapshot(
            generatedAt.AddMinutes(-5),
            LogicalReadEvents: 120,
            LogicalWriteEvents: 80,
            UnmappedLogicalEvents: 2,
            PhysicalReadEvents: 50,
            PhysicalWriteEvents: 35,
            EtwEventsLost: 0,
            SessionBufferMegabytes: 64,
            CrossValidationStatus: "consistent",
            CrossValidationMessage: "ETW 与独立 PhysicalDisk 计数器趋势一致",
            LastValidatedAt: generatedAt,
            DiskComparisons: []);
        var json = DiskDiagnosticDocumentBuilder.CreateJson(
            disk,
            "C:",
            ioHealth,
            generatedAt);

        Assert(!json.Contains("50026B7380634C6B", StringComparison.Ordinal),
            "诊断文档泄露完整序列号");
        Assert(json.Contains("****4C6B", StringComparison.Ordinal) &&
               json.Contains("18785", StringComparison.Ordinal) &&
               json.Contains("ata.kingston.a400.s1z.phison.v1", StringComparison.Ordinal) &&
               json.Contains("ioMonitoring", StringComparison.Ordinal) &&
               json.Contains("consistent", StringComparison.Ordinal),
            "诊断文档缺少脱敏身份、原始属性、规则编号或采集健康证据");
    }

    private static void TestStorageDeviceBrandResolution()
    {
        Assert(
            StorageDeviceBrandResolver.Resolve(null, "WDS500G1X0E-00AFY0") == "Western Digital",
            "Western Digital 型号品牌识别失败");
        Assert(
            StorageDeviceBrandResolver.Resolve("SAMSUNG", "SSD 990 PRO") == "Samsung",
            "Samsung 厂商名称规范化失败");
        Assert(
            StorageDeviceBrandResolver.Resolve(null, "GLOWAY STK480GS3-S7") == "GLOWAY",
            "GLOWAY 型号品牌识别失败");
        Assert(
            StorageDeviceBrandResolver.Resolve(null, "Fanxiang FF520") == "Fanxiang",
            "Fanxiang 型号品牌识别失败");
        Assert(
            StorageDeviceBrandResolver.Resolve(null, "TEST NVME SSD") is null,
            "未知型号被错误识别为厂商品牌");
    }

    private static void TestVolumeIoIsolation()
    {
        var today = BeijingTime.Today;
        var aggregator = new DailyIoAggregator(today);
        var application = CreateProcessDescriptor("sample.exe", "示例程序");
        var now = BeijingTime.Now;

        aggregator.Record("C:", application, 1024, 2048, now);
        aggregator.Record("D:", application, 4096, 8192, now);
        var snapshot = aggregator.CreateSnapshot(true, "active", "测试");

        var c = snapshot.Volumes.Single(item => item.VolumeId == "C:");
        var d = snapshot.Volumes.Single(item => item.VolumeId == "D:");
        Assert(c.ReadBytes == 1024 && c.WriteBytes == 2048, "C 盘统计不正确");
        Assert(d.ReadBytes == 4096 && d.WriteBytes == 8192, "D 盘统计不正确");
    }

    private static void TestApplicationAggregation()
    {
        var aggregator = new DailyIoAggregator(BeijingTime.Today);
        var application = CreateProcessDescriptor("same.exe", "同一软件");
        var now = BeijingTime.Now;

        aggregator.Record("D:", application, 100, 20, now);
        aggregator.Record("D:", application, 300, 40, now);
        var result = aggregator.CreateSnapshot(true, "active", "测试")
            .Volumes.Single()
            .Applications.Single();

        Assert(result.ReadBytes == 400, "同应用读取量没有合并");
        Assert(result.WriteBytes == 60, "同应用写入量没有合并");
        Assert(result.ProcessFileName == "same.exe", "进程文件名丢失");
    }

    private static void TestHourlyAggregation()
    {
        var today = BeijingTime.Today;
        var aggregator = new DailyIoAggregator(today);
        var application = CreateProcessDescriptor("hourly.exe", "小时测试");
        var beijingMidnight = new DateTimeOffset(
            today.ToDateTime(TimeOnly.MinValue),
            BeijingTime.UtcOffset);
        var hourTen = beijingMidnight.AddHours(10);
        var hourEleven = beijingMidnight.AddHours(11);

        aggregator.Record("C:", application, 100, 20, hourTen);
        aggregator.Record("C:", application, 300, 40, hourEleven);

        var hourly = aggregator.CreateHourlySnapshots();
        Assert(hourly.Count == 2, "不同小时没有拆分为两条记录");
        Assert(hourly.Single(item => item.Hour == 10).ReadBytes == 100,
            "10 点读取量不正确");
        Assert(hourly.Single(item => item.Hour == 11).WriteBytes == 40,
            "11 点写入量不正确");
        Assert(aggregator.CreatePersistenceSnapshot(true, "active", "测试")
                   .Volumes.Single().Applications.Single().ReadBytes == 400,
            "完整持久化快照没有保存应用日累计");
    }

    private static void TestPhysicalDiskIoAggregation()
    {
        var today = BeijingTime.Today;
        var aggregator = new PhysicalDiskIoAggregator(today);
        var midnight = new DateTimeOffset(
            today.ToDateTime(TimeOnly.MinValue),
            BeijingTime.UtcOffset);

        aggregator.Record(0, 200, 30, midnight.AddHours(8));
        aggregator.Record(0, 300, 70, midnight.AddHours(9));
        aggregator.Record(1, 50, 20, midnight.AddHours(9));

        var daily = aggregator.CreateSnapshots();
        Assert(daily.Count == 2, "物理磁盘没有按磁盘编号隔离");
        Assert(daily.Single(item => item.DiskNumber == 0).ReadBytes == 500,
            "物理磁盘当日读取累计不正确");
        Assert(daily.Single(item => item.DiskNumber == 0).WriteBytes == 100,
            "物理磁盘当日写入累计不正确");

        var hourly = aggregator.CreateHourlySnapshots();
        Assert(hourly.Count == 3, "物理磁盘每小时分桶不正确");
        Assert(hourly.Single(item => item.DiskNumber == 0 && item.Hour == 8).ReadBytes == 200,
            "物理磁盘 8 点读取量不正确");
        Assert(hourly.Single(item => item.DiskNumber == 1 && item.Hour == 9).WriteBytes == 20,
            "第二块物理磁盘的小时写入量不正确");
    }

    private static void TestPhysicalIoCrossValidation()
    {
        var today = BeijingTime.Today;
        var now = BeijingTime.Now;
        var validator = new PhysicalIoCrossValidator(
            TimeSpan.FromSeconds(1),
            minimumActivityBytes: 1);

        var first = validator.Update(
            now,
            [new PhysicalDiskIoSnapshot(today, 0, 1_000, 500)],
            [new PhysicalDiskCounterSample(0, 10_000, 20_000)]);
        Assert(first.Status == "warming_up", "首次交叉校验没有进入预热状态");

        var second = validator.Update(
            now.AddSeconds(2),
            [new PhysicalDiskIoSnapshot(today, 0, 6_000, 2_500)],
            [new PhysicalDiskCounterSample(0, 15_000, 22_000)]);
        Assert(second.Status == "consistent", "一致的两套物理 I/O 计数被错误标记为偏差");
        Assert(second.DiskComparisons.Single().DifferenceRatio < 0.001,
            "一致性校验的差异比例不正确");
    }

    private static void TestPhysicalIoCrossValidationMismatch()
    {
        var today = BeijingTime.Today;
        var now = BeijingTime.Now;
        var validator = new PhysicalIoCrossValidator(
            TimeSpan.FromSeconds(1),
            minimumActivityBytes: 1);
        validator.Update(
            now,
            [new PhysicalDiskIoSnapshot(today, 0, 0, 0)],
            [new PhysicalDiskCounterSample(0, 0, 0)]);
        var result = validator.Update(
            now.AddSeconds(2),
            [new PhysicalDiskIoSnapshot(today, 0, 10_000, 0)],
            [new PhysicalDiskCounterSample(0, 1_000, 0)]);

        Assert(result.Status == "mismatch", "超过 50% 的物理 I/O 偏差没有被识别");
        Assert(result.DiskComparisons.Single().DifferenceRatio > 0.89,
            "较大偏差比例计算不正确");
    }

    private static void TestPhysicalIoCounterReset()
    {
        var today = BeijingTime.Today;
        var now = BeijingTime.Now;
        var validator = new PhysicalIoCrossValidator(
            TimeSpan.FromSeconds(1),
            minimumActivityBytes: 1);
        validator.Update(
            now,
            [new PhysicalDiskIoSnapshot(today, 0, 5_000, 3_000)],
            [new PhysicalDiskCounterSample(0, 9_000, 8_000)]);
        var reset = validator.Update(
            now.AddSeconds(2),
            [new PhysicalDiskIoSnapshot(today, 0, 10, 20)],
            [new PhysicalDiskCounterSample(0, 30, 40)]);

        Assert(reset.Status == "warming_up", "计数器回退后没有安全重建基线");
        Assert(reset.DiskComparisons.Count == 0, "计数器回退窗口被错误用于一致性判断");
    }

    private static void TestCacheReadEstimation()
    {
        var logical = 1024L * 1024 * 1024;
        Assert(CacheReadEstimator.TryEstimate(logical, 20L * 1024 * 1024, out var ratio),
            "逻辑读取远高于同区间物理读取时没有识别为缓存型高读取");
        Assert(ratio > 0.97d, "缓存型高读取估算比例不正确");
        Assert(!CacheReadEstimator.TryEstimate(64L * 1024 * 1024, 0, out _),
            "过小样本不应触发缓存型高读取提示");
        Assert(!CacheReadEstimator.TryEstimate(logical, logical, out _),
            "物理读取不低于逻辑读取时不应提示缓存型高读取");
    }

    private static void TestDailyReset()
    {
        var yesterday = BeijingTime.Today.AddDays(-1);
        var aggregator = new DailyIoAggregator(yesterday);
        var application = CreateProcessDescriptor("reset.exe", "重置测试");

        aggregator.Record("C:", application, 500, 500, BeijingTime.Now.AddDays(-1));
        aggregator.Record("C:", application, 25, 50, BeijingTime.Now);
        var volume = aggregator.CreateSnapshot(true, "active", "测试").Volumes.Single();

        Assert(volume.ReadBytes == 25 && volume.WriteBytes == 50, "跨日后保留了昨日数据");
    }

    private static void TestByteSizeFormatting()
    {
        Assert(ByteSizeFormatter.Format(0) == "0 B", "零字节格式不正确");
        Assert(ByteSizeFormatter.Format(1024) == "1.00 KB", "KB 格式不正确");
        Assert(ByteSizeFormatter.Format(5L * 1024 * 1024 * 1024) == "5.00 GB", "GB 格式不正确");
    }

    private static void TestWriteWarningThreshold()
    {
        var gibibyte = 1024L * 1024 * 1024;
        var exactThreshold = new MonitorSnapshot(
            BeijingTime.Now,
            BeijingTime.Today,
            true,
            "active",
            "测试",
            [
                new VolumeIoSnapshot("C:", 0, 60 * gibibyte, []),
                new VolumeIoSnapshot("D:", 0, 40 * gibibyte, [])
            ]);
        Assert(!StorageWarningEvaluator.IsDailyWriteWarning(exactThreshold),
            "写入量等于 100 GB 时不应提前告警");

        var overThreshold = exactThreshold with
        {
            Volumes =
            [
                new VolumeIoSnapshot("C:", 0, 60 * gibibyte, []),
                new VolumeIoSnapshot("D:", 0, 40 * gibibyte + 1, [])
            ]
        };
        Assert(StorageWarningEvaluator.IsDailyWriteWarning(overThreshold),
            "写入量超过 100 GB 后没有触发告警");

        var logicalHighButPhysicalLow = overThreshold with
        {
            PhysicalDisks =
            [
                new PhysicalDiskIoSnapshot(
                    BeijingTime.Today,
                    0,
                    20 * gibibyte,
                    10 * gibibyte)
            ]
        };
        Assert(!StorageWarningEvaluator.IsDailyWriteWarning(logicalHighButPhysicalLow),
            "已有物理磁盘数据时仍错误使用逻辑写入触发寿命告警");
        Assert(StorageWarningEvaluator.UsesPhysicalDiskIo(logicalHighButPhysicalLow),
            "没有识别到可用的物理磁盘实际 I/O 数据");
    }

    private static void TestSqliteMigration()
    {
        var root = Path.Combine(
            Environment.CurrentDirectory,
            ".selftest-data",
            "migration-" + Guid.NewGuid().ToString("N"));
        var databasePath = Path.Combine(root, "history.db");
        Directory.CreateDirectory(root);

        try
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = databasePath,
                Pooling = false
            }.ToString();
            using (var connection = new SqliteConnection(connectionString))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = """
                    CREATE TABLE daily_volume_stats (
                        date TEXT NOT NULL,
                        volume_id TEXT NOT NULL,
                        read_bytes INTEGER NOT NULL,
                        write_bytes INTEGER NOT NULL,
                        updated_at TEXT NOT NULL,
                        PRIMARY KEY (date, volume_id)
                    );
                    """;
                command.ExecuteNonQuery();
            }

            var repository = new SqliteStatisticsRepository(databasePath);
            repository.Initialize();

            using var verify = new SqliteConnection(connectionString);
            verify.Open();
            using var inspect = verify.CreateCommand();
            inspect.CommandText = "PRAGMA table_info(daily_volume_stats);";
            using var reader = inspect.ExecuteReader();
            var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            while (reader.Read())
            {
                columns.Add(reader.GetString(1));
            }

            Assert(columns.Contains("temperature_celsius"), "旧库没有新增温度字段");
            Assert(columns.Contains("health_state"), "旧库没有新增健康字段");
            Assert(columns.Contains("power_on_hours"), "旧库没有新增通电时间字段");
            reader.Close();
            using var tableCheck = verify.CreateCommand();
            tableCheck.CommandText = """
                SELECT COUNT(*)
                FROM sqlite_master
                WHERE type = 'table' AND name IN ('hourly_volume_stats', 'hourly_app_stats');
                """;
            Assert(Convert.ToInt32(tableCheck.ExecuteScalar()) == 2,
                "旧库升级后没有创建每小时统计表");
            using var runtimeTableCheck = verify.CreateCommand();
            runtimeTableCheck.CommandText = """
                SELECT COUNT(*)
                FROM sqlite_master
                WHERE type = 'table' AND name = 'daily_runtime_stats';
                """;
            Assert(Convert.ToInt32(runtimeTableCheck.ExecuteScalar()) == 1,
                "旧库升级后没有创建每日运行时长表");
            using var physicalTableCheck = verify.CreateCommand();
            physicalTableCheck.CommandText = """
                SELECT COUNT(*)
                FROM sqlite_master
                WHERE type = 'table'
                  AND name IN ('daily_physical_disk_io', 'hourly_physical_disk_io');
                """;
            Assert(Convert.ToInt32(physicalTableCheck.ExecuteScalar()) == 2,
                "旧库升级后没有创建物理磁盘实际 I/O 表");
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    private static void TestSqlitePersistence()
    {
        var root = Path.Combine(
            Environment.CurrentDirectory,
            ".selftest-data",
            "sqlite-" + Guid.NewGuid().ToString("N"));
        var databasePath = Path.Combine(root, "history.db");
        Directory.CreateDirectory(root);

        try
        {
            var repository = new SqliteStatisticsRepository(databasePath);
            repository.Initialize();
            var application = new ApplicationIoSnapshot(
                "TEST.EXE",
                "测试程序",
                "test.exe",
                @"C:\Test\test.exe",
                700,
                300);
            var diskHealth = new PhysicalDiskHealthSnapshot(
                "1",
                "测试 NVMe SSD",
                "TEST-SERIAL",
                "SSD",
                "NVMe",
                DiskHealthState.Healthy,
                42,
                90,
                4,
                1234,
                0,
                0,
                ["D:"]);
            var yesterdaySnapshot = new MonitorSnapshot(
                BeijingTime.Now.AddDays(-1),
                BeijingTime.Today.AddDays(-1),
                true,
                "active",
                "测试",
                [new VolumeIoSnapshot("D:", 500, 600, [], PhysicalDisk: diskHealth)]);
            repository.SaveSnapshot(yesterdaySnapshot);
            var snapshot = new MonitorSnapshot(
                BeijingTime.Now,
                BeijingTime.Today,
                true,
                "active",
                "测试",
                [new VolumeIoSnapshot("D:", 1024, 2048, [application], PhysicalDisk: diskHealth)],
                [new PhysicalDiskIoSnapshot(
                    BeijingTime.Today,
                    1,
                    4096,
                    8192,
                    "测试 NVMe SSD")]);

            var hour = BeijingTime.Now.Hour;
            var hourlySnapshot = new HourlyVolumeSnapshot(
                snapshot.LocalDate,
                hour,
                "D:",
                1024,
                2048,
                [application]);
            var hourlyPhysical = new HourlyPhysicalDiskIoSnapshot(
                snapshot.LocalDate,
                hour,
                1,
                4096,
                8192);
            repository.SaveSnapshot(snapshot, [hourlySnapshot], [hourlyPhysical]);
            repository.AddRuntimeSample(snapshot.LocalDate, BeijingTime.Now, 12);
            repository.AddRuntimeSample(snapshot.LocalDate, BeijingTime.Now.AddSeconds(18), 18);

            // 模拟服务未恢复成功后带着较小内存值写库，已保存的大值不得倒退。
            var smallerSnapshot = snapshot with
            {
                Volumes =
                [
                    new VolumeIoSnapshot(
                        "D:",
                        100,
                        200,
                        [application with { ReadBytes = 70, WriteBytes = 30 }],
                        PhysicalDisk: diskHealth)
                ]
            };
            repository.SaveSnapshot(
                smallerSnapshot with
                {
                    PhysicalDisks =
                    [
                        new PhysicalDiskIoSnapshot(
                            snapshot.LocalDate,
                            1,
                            400,
                            800,
                            "测试 NVMe SSD")
                    ]
                },
                [hourlySnapshot with { ReadBytes = 100, WriteBytes = 200 }],
                [hourlyPhysical with { ReadBytes = 400, WriteBytes = 800 }]);
            var history = repository.GetHistory(30);
            Assert(history.Count == 2, "SQLite 历史数量不正确");
            Assert(history[0].VolumeId == "D:", "SQLite 盘符不正确");
            Assert(history[0].ReadBytes == 1024 && history[0].WriteBytes == 2048,
                "SQLite 读写量不正确");
            Assert(history[0].TemperatureCelsius == 42, "SQLite 温度保存不正确");
            Assert(history[0].HealthState == DiskHealthState.Healthy, "SQLite 健康状态保存不正确");

            var hourlyHistory = repository.GetHourlyApplicationHistory(30);
            Assert(hourlyHistory.Count == 1, "SQLite 每小时应用历史数量不正确");
            Assert(hourlyHistory[0].Hour == hour && hourlyHistory[0].ReadBytes == 700,
                "SQLite 每小时应用记录不正确或发生倒退");
            var restoredHourly = repository.LoadHourly(snapshot.LocalDate).Single();
            Assert(restoredHourly.ReadBytes == 1024 && restoredHourly.WriteBytes == 2048,
                "SQLite 每小时卷统计没有正确恢复或发生倒退");
            var restoredPhysical = repository.LoadPhysicalToday(snapshot.LocalDate).Single();
            Assert(restoredPhysical.ReadBytes == 4096 && restoredPhysical.WriteBytes == 8192,
                "SQLite 物理磁盘当日实际 I/O 没有正确恢复或发生倒退");
            var restoredHourlyPhysical =
                repository.LoadHourlyPhysical(snapshot.LocalDate).Single();
            Assert(
                restoredHourlyPhysical.ReadBytes == 4096 &&
                restoredHourlyPhysical.WriteBytes == 8192,
                "SQLite 物理磁盘每小时实际 I/O 没有正确恢复或发生倒退");
            Assert(repository.GetDailyPhysicalDiskHistory(30).Count == 1,
                "SQLite 每日物理磁盘实际 I/O 历史数量不正确");
            Assert(repository.GetHourlyPhysicalDiskHistory(30).Count == 1,
                "SQLite 每小时物理磁盘实际 I/O 历史数量不正确");

            var cumulative = repository.GetCumulativeTotalsBefore(BeijingTime.Today);
            Assert(cumulative.Single().ReadBytes == 500 && cumulative.Single().WriteBytes == 600,
                "SQLite 历史累计值不正确");

            var restored = repository.LoadToday();
            Assert(restored is not null, "SQLite 未能恢复今日快照");
            Assert(restored!.Volumes.Single().Applications.Single().ProcessFileName == "test.exe",
                "SQLite 应用排行恢复失败");

            var runtime = repository.GetRuntimeHistory(30).Single(item => item.Date == snapshot.LocalDate);
            Assert(runtime.RuntimeSeconds == 30, "SQLite 每日运行时长没有正确累计");
            var dailyApplications = repository.GetDailyApplicationHistory(snapshot.LocalDate);
            Assert(dailyApplications.Count == 1 && dailyApplications[0].ReadBytes == 700,
                "SQLite 日报应用明细没有正确读取");

            var aggregator = new DailyIoAggregator();
            aggregator.Restore(restored);
            aggregator.Record(
                "D:",
                CreateProcessDescriptor("test.exe", "测试程序"),
                100,
                200,
                BeijingTime.Now);
            var resumed = aggregator.CreateSnapshot(true, "active", "测试").Volumes.Single();
            Assert(resumed.ReadBytes == 1124 && resumed.WriteBytes == 2248,
                "SQLite 恢复后没有继续累计");
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    private static void TestLatestCompletedReportDate()
    {
        var today = new DateOnly(2026, 7, 23);
        DailyVolumeHistory[] history =
        [
            new(today, "C:", 100, 50, BeijingTime.Now),
            new(today.AddDays(-2), "C:", 200, 80, BeijingTime.Now.AddDays(-2)),
            new(today.AddDays(-5), "D:", 300, 90, BeijingTime.Now.AddDays(-5))
        ];

        var selected = DailyReportDataBuilder.FindLatestCompletedDate(history, today);
        Assert(selected == today.AddDays(-2),
            "昨天没有记录时，没有回退到最近一个有历史数据的日期");
    }

    private static void TestDailyReportData()
    {
        var reportDate = new DateOnly(2026, 7, 20);
        DailyVolumeHistory[] history =
        [
            new(reportDate.AddDays(-1), "C:", 10, 500, BeijingTime.Now.AddDays(-3)),
            new(
                reportDate,
                "C:",
                2L * 1024 * 1024 * 1024,
                600,
                BeijingTime.Now.AddDays(-2),
                "WD_BLACK SN850X",
                46,
                DiskHealthState.Healthy,
                "SSD",
                "NVMe",
                4,
                12_215)
        ];
        DailyApplicationHistory[] applications =
        [
            new(reportDate, "C:", "CODEX.EXE", "Codex", "codex.exe", @"C:\Apps\codex.exe", 900, 100)
        ];
        var runtime = new DailyRuntimeHistory(
            reportDate,
            90_245,
            BeijingTime.Now.AddDays(-2),
            BeijingTime.Now.AddDays(-2).AddSeconds(90_245));

        var report = DailyReportDataBuilder.Build(
            reportDate,
            "SUNNY",
            runtime,
            history,
            applications,
            BeijingTime.Now);

        Assert(report.RuntimeSeconds == 90_245, "日报运行时间不正确");
        Assert(report.Volumes.Single().CumulativeWriteBytes == 1_100,
            "日报累计写入没有包含更早历史");
        Assert(report.Volumes.Single().HealthText == "健康 96%",
            "日报健康度没有使用已用寿命百分比计算");
        Assert(report.Applications.Single().ApplicationName == "Codex",
            "日报应用名称缺失");
    }

    private static void TestExcelReportPackage()
    {
        var bytes = new ExcelReportGenerator().Generate(CreateSampleReportDocument());
        Assert(bytes.Length > 4 && bytes[0] == (byte)'P' && bytes[1] == (byte)'K',
            "Excel 日报不是有效的 Open XML 压缩包");

        using var stream = new MemoryStream(bytes);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        var workbook = ReadZipText(archive, "xl/workbook.xml");
        var summary = ReadZipText(archive, "xl/worksheets/sheet1.xml");
        var applications = ReadZipText(archive, "xl/worksheets/sheet2.xml");
        Assert(workbook.Contains("日报摘要", StringComparison.Ordinal) &&
               workbook.Contains("应用明细", StringComparison.Ordinal),
            "Excel 日报缺少工作表");
        Assert(summary.Contains("硬盘守护精灵 · 存储日报", StringComparison.Ordinal) &&
               summary.Contains("SUM(G9:G10)", StringComparison.Ordinal),
            "Excel 汇总页缺少标题或计算公式");
        Assert(applications.Contains("Codex", StringComparison.Ordinal) &&
               applications.Contains("D5+E5", StringComparison.Ordinal),
            "Excel 应用页缺少应用名称或合计公式");
    }

    private static DailyReportDocument CreateSampleReportDocument() => new(
        new DateOnly(2026, 7, 22),
        "SUNNY",
        93_845,
        new DateTimeOffset(2026, 7, 23, 8, 30, 0, BeijingTime.UtcOffset),
        [
            new DailyReportVolume(
                "C:", "WDS500G1X0E-00AFY0", "NVMe · SSD",
                120L * 1024 * 1024 * 1024,
                35L * 1024 * 1024 * 1024,
                29_880L * 1024 * 1024 * 1024,
                47, "健康 96%", 12_215),
            new DailyReportVolume(
                "D:", "WD_BLACK SN850X 1000GB", "NVMe · SSD",
                48L * 1024 * 1024 * 1024,
                18L * 1024 * 1024 * 1024,
                26_488L * 1024 * 1024 * 1024,
                46, "健康 98%", 12_215)
        ],
        [
            new DailyReportApplication("C:", "Codex", "codex.exe", 42L * 1024 * 1024 * 1024, 6L * 1024 * 1024 * 1024),
            new DailyReportApplication("D:", "Windows 系统", "System", 15L * 1024 * 1024 * 1024, 2L * 1024 * 1024 * 1024),
            new DailyReportApplication("D:", "Google Chrome", "chrome.exe", 3L * 1024 * 1024 * 1024, 1L * 1024 * 1024 * 1024)
        ]);

    private static string ReadZipText(ZipArchive archive, string path)
    {
        var entry = archive.GetEntry(path) ?? throw new InvalidOperationException($"Excel 缺少 {path}");
        using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static void TestPortableStorageLayout()
    {
        var root = Path.Combine(Environment.CurrentDirectory, "portable-test-root");
        var layout = new PortableStorageLayout(root);

        Assert(layout.DatabasePath == Path.Combine(root, "Data", "Database", "storage-history.db"),
            "便携数据库路径不正确");
        Assert(layout.MailSettingsPath == Path.Combine(root, "Data", "Settings", "mail-settings.json"),
            "便携设置路径不正确");
        Assert(layout.ThemeSettingsPath == Path.Combine(root, "Data", "Settings", "theme-settings.json"),
            "便携主题设置路径不正确");
        Assert(layout.ReportDirectory == Path.Combine(root, "Reports", "Excel"),
            "Excel 报表路径不正确");
        Assert(layout.MonitorLogDirectory == Path.Combine(root, "Logs", "Monitor"),
            "监控日志路径不正确");
        Assert(layout.MonitorServicePath == Path.Combine(
                root,
                "Runtime",
                "Monitor",
                "硬盘桌面助手监控服务.exe"),
            "监控组件路径不正确");

        var inferred = PortableStorageLayout.FromMonitorServiceExecutable(layout.MonitorServicePath);
        Assert(inferred.RootDirectory == Path.GetFullPath(root),
            "监控服务没有正确反推出便携版主目录");
    }

    private static void TestThemePreferencePersistence()
    {
        var root = Path.Combine(
            Environment.CurrentDirectory,
            ".selftest-data",
            "theme-" + Guid.NewGuid().ToString("N"));
        var filePath = Path.Combine(root, "theme-settings.json");
        try
        {
            var store = new ThemePreferenceStore(filePath);
            Assert(store.Load("glacier-blue") == "glacier-blue", "主题默认值不正确");
            store.Save("jade-spirit");
            Assert(store.Load("glacier-blue") == "jade-spirit", "主题选择未持久保存");

            File.WriteAllText(filePath, "{损坏的主题配置");
            Assert(store.Load("glacier-blue") == "glacier-blue", "损坏主题配置没有安全回退");
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    private static void TestPortableUserDataMigration()
    {
        WithTemporaryMigrationRoots((legacy, portable) =>
        {
            Directory.CreateDirectory(Path.Combine(legacy, "reports"));
            Directory.CreateDirectory(Path.Combine(legacy, "logs"));
            File.WriteAllText(Path.Combine(legacy, "pet-position.json"), "position");
            File.WriteAllText(Path.Combine(legacy, "mail-settings.json"), "mail");
            File.WriteAllText(Path.Combine(legacy, "reports", "report.xlsx"), "xlsx");
            File.WriteAllText(Path.Combine(legacy, "logs", "startup-error.log"), "log");

            var layout = new PortableStorageLayout(portable);
            var result = PortableStorageMigrator.MigrateUserData(layout, legacy);

            Assert(result.MigratedFileCount == 4 && result.Warnings.Count == 0,
                "旧用户数据迁移数量或结果不正确");
            Assert(File.ReadAllText(layout.PetPositionPath) == "position",
                "桌宠位置未迁移");
            Assert(File.Exists(Path.Combine(layout.ReportDirectory, "report.xlsx")),
                "Excel 日报未迁移");
            Assert(File.Exists(Path.Combine(layout.AppLogDirectory, "startup-error.log")),
                "应用日志未迁移");
        });
    }

    private static void TestPortableMachineDataMigration()
    {
        WithTemporaryMigrationRoots((legacy, portable) =>
        {
            var legacyData = Path.Combine(legacy, "data");
            var legacyLogs = Path.Combine(legacy, "logs");
            Directory.CreateDirectory(legacyData);
            Directory.CreateDirectory(legacyLogs);
            File.WriteAllBytes(Path.Combine(legacyData, "storage-history.db"), [1, 2, 3, 4]);
            File.WriteAllText(Path.Combine(legacyLogs, "monitor.log"), "monitor");

            var layout = new PortableStorageLayout(portable);
            var result = PortableStorageMigrator.MigrateMachineData(layout, legacy);

            Assert(result.MigratedFileCount == 2 && result.Warnings.Count == 0,
                "旧监控数据迁移数量或结果不正确");
            Assert(File.ReadAllBytes(layout.DatabasePath).SequenceEqual(new byte[] { 1, 2, 3, 4 }),
                "SQLite 数据库未完整迁移");
            Assert(File.Exists(Path.Combine(layout.MonitorLogDirectory, "monitor.log")),
                "监控日志未迁移");
            Assert(!File.Exists(Path.Combine(legacyData, "storage-history.db")),
                "校验成功后旧数据库没有清理");
        });
    }

    private static void WithTemporaryMigrationRoots(Action<string, string> action)
    {
        var root = Path.Combine(
            Environment.CurrentDirectory,
            ".selftest-data",
            "migration-layout-" + Guid.NewGuid().ToString("N"));
        var legacy = Path.Combine(root, "legacy");
        var portable = Path.Combine(root, "portable");
        Directory.CreateDirectory(legacy);
        try
        {
            action(legacy, portable);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    private static void TestPortablePasswordEncryption()
    {
        WithTemporaryMigrationRoots((_, portable) =>
        {
            var filePath = Path.Combine(portable, "Data", "Settings", "smtp-password.dat");
            var store = new WindowsCredentialStore(filePath, migrateLegacyCredential: false);
            const string password = "示例授权码-A1b2C3";
            store.SavePassword("test@example.com", password);

            Assert(File.Exists(filePath), "便携密码文件没有创建");
            Assert(!File.ReadAllBytes(filePath).SequenceEqual(Encoding.UTF8.GetBytes(password)),
                "SMTP 密码被明文保存");
            Assert(store.ReadPassword() == password, "DPAPI 加密密码无法解密读取");
        });
    }

    private static ProcessDescriptor CreateProcessDescriptor(string fileName, string applicationName) =>
        new(fileName.ToUpperInvariant(), applicationName, fileName, @"C:\Test\" + fileName);

    private static void WithTemporaryStore(Action<PetPositionStore, string> action)
    {
        var root = Path.Combine(
            Environment.CurrentDirectory,
            ".selftest-data",
            Guid.NewGuid().ToString("N"));
        var filePath = Path.Combine(root, "pet-position.json");
        Directory.CreateDirectory(root);

        try
        {
            action(new PetPositionStore(filePath), filePath);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    private static void Run(string name, Action test, ICollection<string> failures)
    {
        try
        {
            test();
            Console.WriteLine($"[通过] {name}");
        }
        catch (Exception exception)
        {
            failures.Add($"{name}: {exception.Message}");
            Console.WriteLine($"[失败] {name}");
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void AssertEqual(double expected, double actual, string message)
    {
        if (Math.Abs(expected - actual) > 0.001)
        {
            throw new InvalidOperationException($"{message}：期望 {expected}，实际 {actual}");
        }
    }

    private static void WriteAtaString(
        byte[] target,
        int startWord,
        int wordCount,
        string value)
    {
        var bytes = Encoding.ASCII.GetBytes(value.PadRight(wordCount * 2));
        for (var index = 0; index < bytes.Length; index += 2)
        {
            target[startWord * 2 + index] = bytes[index + 1];
            target[startWord * 2 + index + 1] = bytes[index];
        }
    }

    private static void WriteAtaWord(byte[] target, int wordIndex, ushort value) =>
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(
            target.AsSpan(wordIndex * 2, 2),
            value);

    private static void WriteSmartAttribute(
        byte[] target,
        int index,
        byte id,
        byte current,
        byte worst,
        long rawValue)
    {
        var offset = 2 + index * 12;
        target[offset] = id;
        target[offset + 3] = current;
        target[offset + 4] = worst;
        for (var rawIndex = 0; rawIndex < 6; rawIndex++)
        {
            target[offset + 5 + rawIndex] = (byte)(rawValue >> (rawIndex * 8));
        }
    }

    private static void WriteSmartThreshold(
        byte[] target,
        int index,
        byte id,
        byte threshold)
    {
        var offset = 2 + index * 12;
        target[offset] = id;
        target[offset + 1] = threshold;
    }
}
