# Storage Guardian Pet（硬盘守护精灵）

一个基于 C#、.NET 8 和 WPF 的 Windows 桌面宠物式存储监控助手。程序以透明桌宠和任务栏通知区域图标常驻，不显示传统主窗口。

当前源码版本：**0.12.1**

- 原始创意与产品设计：**[boji6681](https://github.com/boji6681)**
- 项目唯一编号：`SGP-2026-BOJI6681`
- 原始项目地址：<https://github.com/boji6681/StorageGuardianPet>

![十套桌面宠物主题](StorageGuardianPet.App/Resources/Themes/theme-mascots-preview.png)

## 主要功能

- 透明、无边框桌面宠物，支持拖动、位置保存、隐藏和悬停信息面板；
- 桌面猫咪具备空闲、读取、写入和写入预警状态，低强度后台磁盘波动不会再让猫咪长期停留在忙碌状态；
- 鼠标停留在耳朵、身体/前爪和尾巴区域时，分别触发害羞、舒服和生气反馈；
- 猫咪状态标签独立显示在脚下，不再遮挡前爪和后爪；拖动采用逐帧同步定位，并在释放鼠标后一次性保存位置；
- 修复桌宠拖动的预览鼠标事件误截获信息面板点击，盘符切换、读取/写入排行和设备详情按钮恢复正常；
- 启动位置按当前显示器工作区校正，自动避开任务栏并保持与上次位置一致；
- 自动识别固定磁盘和 USB 存储卷，支持盘符稳定切换与热插拔刷新；
- 按北京时间统计每日和每小时的应用逻辑读取/写入及应用 Top 5；
- 同时采集 Windows 内核磁盘层实际读取/写入，并按物理磁盘编号保存每日和每小时历史；
- ETW 实时会话使用有界 64 MB 缓冲区，并公开捕获事件数、未映射事件数和 ETW 丢失事件数；
- 每 20 秒使用独立的 Windows PhysicalDisk 原始性能计数器交叉校验 ETW DiskIO 增量，校验结果只作为可信度证据，不污染正式统计；
- 进程身份缓存使用 ETW UniqueProcessKey 区分 PID 代际，避免 PID 复用、迟到退出事件或短进程造成应用归属错误；
- 主面板和物理 I/O 历史页显示采集校验状态，设备诊断 JSON 同时包含采集链路健康信息；
- 监控服务升级同时核对 Windows 注册路径、注册文件版本、运行快照版本、协议版本和 `IoHealth` 能力；旧便携目录中的服务不会再被误判为新版；
- 检测到旧服务时自动请求一次 UAC 完成升级，升级后必须通过协议握手才显示成功；界面会明确提示“监控服务版本过旧”；
- 主面板明确区分“逻辑读写”和“硬盘实际 I/O”，不再把 Node.js 等应用的缓存型逻辑读取解释成 SSD/HDD 介质读取；
- 同一采样区间内逻辑读取远高于硬盘实际读取时，显示“缓存型高读取”估算提示；不会结束、限制或过滤用户的任何进程；
- SQLite 历史数据库原位增加物理磁盘实际 I/O 表，旧版逻辑读写历史完整保留且不伪造升级前的物理数据；
- 独立硬盘设备详情窗口，展示品牌、型号、固件、序列号、接口、传输模式和机械硬盘转速；
- NVMe 控制器真实序列号、SMART 温度、健康度、通电时间、通电次数及硬盘寿命主机总读取/写入；
- 直连 SATA/ATA 支持 IDENTIFY DEVICE 和 SMART 只读解析，读取设备本体身份、SATA 速率、机械转速、通电次数及通电时间；
- USB/UASP 转 SATA 设备自动尝试 SAT 穿透，成功时区分外部 USB 连接与内部 SATA 设备；
- 健康状态与 SSD 剩余寿命分开解释，机械硬盘不再显示误导性的“警告 100%”；
- 硬盘字段新增来源与可信等级：协议验证、厂商验证、交叉验证、系统报告、解释未验证和设备未提供；
- NVMe 主机读写、寿命、通电信息严格按 NVMe SMART/Health 标准字段解析，保留 Percentage Used 超过 100 的合法值；
- SATA 厂商属性必须同时匹配完整型号、固件和 SMART 属性签名后才进行单位换算，未命中规则时不再按品牌猜测；
- 内置可审计设备规则包，首个规则针对 Kingston A400/S1Z 样机，以 Kingston 官方 SMART 文档并结合开源工具行为交叉验证；
- Kingston A400 厂商定义的主机读写 GB 直接按原始 GB 展示，不再因十进制 GB 与 GiB 二次换算产生约 6.9% 偏差；
- 设备详情明确分开“硬盘寿命累计”和“助手监控累计”，未知 SATA/HDD 不伪造厂商没有提供的总读写量；
- 支持从设备详情导出脱敏 JSON 诊断文件到 `Logs/Diagnostics`，保留原始 SMART 属性供规则验证；
- 修复设备详情内联文本错误采用 TwoWay 绑定导致窗口打不开、持续刷新后程序退出的问题；
- SMTP 邮件日报与 Excel 附件，每个北京时间自然日最多成功发送一次；
- 每日硬盘实际写入超过 100 GB 时触发宠物和托盘告警；没有物理数据时才兼容回退到逻辑写入；
- 10 套 UI、Logo 和桌面宠物主题，默认使用“樱花粉云朵猫”；
- 正式“关于”页面，显示原创作者、项目唯一编号和可点击的原始仓库地址；
- 便携目录设计，数据库、设置、报表、日志和运行组件统一存放在 EXE 主目录；
- 开机自启默认关闭，仅在用户主动开启后创建当前用户注册表项。

## 技术栈

- C# / .NET 8
- WPF
- SQLite
- MailKit
- ClosedXML
- Windows Performance Counters / ETW 监控服务
- Windows Storage Reliability / NVMe SMART 数据

## 项目结构

```text
StorageGuardianPet.App             WPF 桌宠、托盘、主题、设置和业务编排
StorageGuardianPet.Core            核心模型、时间、便携目录和统计逻辑
StorageGuardianPet.Database        SQLite 数据库与历史查询
StorageGuardianPet.MonitorService  后台磁盘及应用读写监控服务
StorageGuardianPet.Reporting       Excel 日报生成
StorageGuardianPet.SmartReader     SMART/NVMe 健康数据读取
StorageGuardianPet.SelfTests       无外部测试框架的自动自检程序
tools                              主题图片与 Windows 图标处理脚本
```

`StorageGuardianPet.App/Resources/MonitorService.bin` 是单 EXE 版本启动时释放并自动配置的内嵌监控组件。源码仓库保留该文件，以保证当前版本能够直接构建。

## 构建要求

- Windows 10/11 x64
- .NET 8 SDK
- PowerShell 7（推荐）

在项目根目录依次执行：

```powershell
dotnet restore .\StorageGuardianPet.Reporting\StorageGuardianPet.Reporting.csproj
dotnet build .\StorageGuardianPet.Reporting\StorageGuardianPet.Reporting.csproj -c Release --no-restore

dotnet restore .\StorageGuardianPet.App\StorageGuardianPet.App.csproj -r win-x64
dotnet publish .\StorageGuardianPet.App\StorageGuardianPet.App.csproj `
  -c Release -r win-x64 --self-contained true --no-restore `
  -o .\publish
```

发布后的主程序文件名为 `硬盘桌面助手.exe`。

## 自动自检

```powershell
dotnet restore .\StorageGuardianPet.SelfTests\StorageGuardianPet.SelfTests.csproj
dotnet run --project .\StorageGuardianPet.SelfTests\StorageGuardianPet.SelfTests.csproj -c Release
```

当前版本包含 47 项自检，覆盖项目原创身份、Windows 服务 ImagePath 解析、注册服务路径/版本/快照协议联合校验、盘符切换、北京时间边界、NVMe/ATA 身份与 SMART 解析、型号/固件/属性三重规则匹配、厂商 GB 展示口径、脱敏设备诊断、未验证数据降级、字段来源、健康状态语义、厂商品牌识别、桌宠活动阈值、局部互动区域、应用逻辑 I/O、物理磁盘实际 I/O、ETW/PhysicalDisk 交叉校验、计数器重置、同区间缓存估算、SQLite 升级与恢复、日报回退、便携目录和 SMTP 密码加密等逻辑。

## 硬盘数据解释原则

1. NVMe 标准字段优先，使用 NVMe Identify Controller 与 SMART/Health Information Log；
2. ATA 身份和链路使用 IDENTIFY DEVICE 标准字；
3. SATA 厂商 SMART 属性只有在型号、固件和属性签名唯一命中规则时才换算；
4. Windows 存储管理数据标记为“系统报告”，不会冒充厂商原始 SMART；
5. 无法确认的字段显示“解释未验证”，设备没有返回的字段显示“设备未提供”，两者都不会伪造为 0。

应用逻辑 I/O 来自 FileIO 事件，表示应用向 Windows 发出的文件读写请求，可能命中缓存；硬盘实际 I/O 来自 DiskIO 事件，表示到达 Windows 物理磁盘驱动栈的数据量。后者更接近 SSD/HDD 实际承受的系统 I/O，但仍不等同于 SSD 控制器内部的 NAND 写入量或写放大量。

## 技术参考与交叉验证

本项目的采集实现以 Microsoft Windows ETW、TraceEvent 和 Windows Performance Counter 公开接口为基础，并参考 [PerfView](https://github.com/microsoft/perfview)、[System Informer](https://github.com/winsiderss/systeminformer)、[windows_exporter](https://github.com/prometheus-community/windows_exporter) 与 [DiskSpd](https://github.com/microsoft/diskspd) 的指标语义和验证思路。硬盘健康字段的验证参考 [smartmontools](https://github.com/smartmontools/smartmontools)、[CrystalDiskInfo](https://github.com/hiyohiyo/CrystalDiskInfo) 与 [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor)。

上述项目仅作为协议、指标语义和测试结果的交叉验证来源；本仓库没有复制 GPL 项目的源码或硬盘数据库，也不会把无法确认的厂商字段伪装成已验证数据。

ATA 设备若没有返回 SMART 阈值表，不会仅凭“没有读到异常”就宣告健康；此时健康状态回退为明确标注的 Windows 系统报告或“状态待确认”，寿命字段仍按独立规则判断。

规则文件位于 `StorageGuardianPet.Core/DeviceRules/device-rules.json`，每条规则记录唯一编号、匹配范围、单位、可信等级及参考来源。正式解析使用随版本内嵌的规则，便携目录副本供审计查看；规则库采取小步验证扩充，不承诺对未知固件进行猜测。

## 隐私与数据安全

源码仓库不包含以下本地数据：

- SQLite 历史数据库；
- 监控和应用日志；
- Excel 日报；
- SMTP 密码及邮件账户设置；
- 桌宠位置和当前主题等用户设置；
- 已发布 EXE、`bin/obj` 和测试缓存。

SMTP 密码在本地便携版中使用 Windows DPAPI 加密，不以明文保存。

## 许可

本仓库公开用于查看原始项目和版本历史，但未授予独立复制、修改、分发、再许可或商业使用权限。完整条款见 [LICENSE.md](LICENSE.md)。

Copyright © 2026 **boji6681**. All rights reserved.

原创身份详情见 [COPYRIGHT.md](COPYRIGHT.md)、[NOTICE.md](NOTICE.md) 和内嵌的 `OriginalityManifest.json`。
