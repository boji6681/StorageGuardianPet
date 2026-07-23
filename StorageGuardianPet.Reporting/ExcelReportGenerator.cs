// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace StorageGuardianPet.Reporting;

/// <summary>
/// 生成无需安装 Office 的标准 Open XML .xlsx 日报。
/// </summary>
public sealed class ExcelReportGenerator
{
    private const double Gibibyte = 1024d * 1024d * 1024d;

    public byte[] Generate(DailyReportDocument report)
    {
        using var output = new MemoryStream();
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            AddText(archive, "[Content_Types].xml", ContentTypesXml);
            AddText(archive, "_rels/.rels", RootRelationshipsXml);
            AddText(archive, "docProps/app.xml", AppPropertiesXml);
            AddText(archive, "docProps/core.xml", CreateCoreProperties(report));
            AddText(archive, "xl/workbook.xml", WorkbookXml);
            AddText(archive, "xl/_rels/workbook.xml.rels", WorkbookRelationshipsXml);
            AddText(archive, "xl/styles.xml", StylesXml);
            AddBytes(archive, "xl/worksheets/sheet1.xml", CreateSummarySheet(report));
            AddBytes(archive, "xl/worksheets/sheet2.xml", CreateApplicationSheet(report));
        }

        return output.ToArray();
    }

    private static byte[] CreateSummarySheet(DailyReportDocument report)
    {
        var dataStartRow = 9;
        var totalRow = dataStartRow + report.Volumes.Count;
        return CreateXml(writer =>
        {
            WriteWorksheetStart(writer, [16d, 31d, 17d, 11d, 15d, 14d, 14d, 14d, 16d], 8);
            writer.WriteStartElement("sheetData", SpreadsheetNamespace);
            WriteRow(writer, 1, [TextCell("A1", "硬盘守护精灵 · 存储日报", 1)]);
            WriteRow(writer, 2,
            [
                TextCell("A2", "报告日期", 2),
                NumberCell("B2", report.ReportDate.ToDateTime(TimeOnly.MinValue).ToOADate(), 6),
                TextCell("E2", "生成时间", 2),
                NumberCell("F2", report.GeneratedAt.DateTime.ToOADate(), 9)
            ]);
            WriteRow(writer, 3,
            [
                TextCell("A3", "电脑名称", 2),
                TextCell("B3", report.MachineName, 4),
                TextCell("E3", "监控运行时间", 2),
                TextCell("F3", FormatDuration(report.RuntimeSeconds), 4)
            ]);
            var firstData = report.Volumes.Count == 0 ? totalRow : dataStartRow;
            var lastData = report.Volumes.Count == 0 ? totalRow : totalRow - 1;
            WriteRow(writer, 5,
            [
                TextCell("A5", "总读取 (GiB)", 2),
                FormulaCell("B5", $"SUM(G{firstData}:G{lastData})", report.Volumes.Sum(v => v.ReadBytes) / Gibibyte, 5),
                TextCell("C5", "总写入 (GiB)", 2),
                FormulaCell("D5", $"SUM(H{firstData}:H{lastData})", report.Volumes.Sum(v => v.WriteBytes) / Gibibyte, 5),
                TextCell("E5", "设备数量", 2),
                NumberCell("F5", report.Volumes.Count, 10)
            ]);
            WriteRow(writer, 7, [TextCell("A7", "存储设备汇总", 2)]);
            WriteRow(writer, 8,
            [
                TextCell("A8", "盘符", 3), TextCell("B8", "物理硬盘", 3),
                TextCell("C8", "接口/介质", 3), TextCell("D8", "温度(°C)", 3),
                TextCell("E8", "健康状态", 3), TextCell("F8", "通电小时", 3),
                TextCell("G8", "读取(GiB)", 3), TextCell("H8", "写入(GiB)", 3),
                TextCell("I8", "累计写入(GiB)", 3)
            ]);

            for (var index = 0; index < report.Volumes.Count; index++)
            {
                var row = dataStartRow + index;
                var volume = report.Volumes[index];
                WriteRow(writer, row,
                [
                    TextCell($"A{row}", volume.VolumeId, 4),
                    TextCell($"B{row}", volume.DiskName, 4),
                    TextCell($"C{row}", volume.DeviceType, 4),
                    NullableNumberCell($"D{row}", volume.TemperatureCelsius, 10),
                    TextCell($"E{row}", volume.HealthText, HealthStyle(volume.HealthText)),
                    NullableNumberCell($"F{row}", volume.PowerOnHours, 10),
                    NumberCell($"G{row}", volume.ReadBytes / Gibibyte, 5),
                    NumberCell($"H{row}", volume.WriteBytes / Gibibyte, 5),
                    NumberCell($"I{row}", volume.CumulativeWriteBytes / Gibibyte, 5)
                ]);
            }

            var totalRead = report.Volumes.Sum(volume => volume.ReadBytes) / Gibibyte;
            var totalWrite = report.Volumes.Sum(volume => volume.WriteBytes) / Gibibyte;
            var cumulativeWrite = report.Volumes.Sum(volume => volume.CumulativeWriteBytes) / Gibibyte;
            WriteRow(writer, totalRow,
            [
                TextCell($"A{totalRow}", "合计", 3),
                FormulaCell($"G{totalRow}", report.Volumes.Count == 0 ? "0" : $"SUM(G{dataStartRow}:G{totalRow - 1})", totalRead, 5),
                FormulaCell($"H{totalRow}", report.Volumes.Count == 0 ? "0" : $"SUM(H{dataStartRow}:H{totalRow - 1})", totalWrite, 5),
                FormulaCell($"I{totalRow}", report.Volumes.Count == 0 ? "0" : $"SUM(I{dataStartRow}:I{totalRow - 1})", cumulativeWrite, 5)
            ]);
            writer.WriteEndElement();
            WriteMergeCells(writer, ["A1:I1", "B2:D2", "F2:I2", "B3:D3", "F3:I3", "A7:I7", $"A{totalRow}:F{totalRow}"]);
            writer.WriteStartElement("autoFilter", SpreadsheetNamespace);
            writer.WriteAttributeString("ref", $"A8:I{Math.Max(8, totalRow - 1)}");
            writer.WriteEndElement();
            writer.WriteEndElement();
        });
    }

    private static byte[] CreateApplicationSheet(DailyReportDocument report)
    {
        var dataStartRow = 5;
        var totalRow = dataStartRow + report.Applications.Count;
        return CreateXml(writer =>
        {
            WriteWorksheetStart(writer, [14d, 28d, 24d, 15d, 15d, 15d], 4);
            writer.WriteStartElement("sheetData", SpreadsheetNamespace);
            WriteRow(writer, 1, [TextCell("A1", "应用读写明细", 1)]);
            WriteRow(writer, 2,
            [
                TextCell("A2", "报告日期", 2),
                NumberCell("B2", report.ReportDate.ToDateTime(TimeOnly.MinValue).ToOADate(), 6),
                TextCell("D2", "应用数量", 2),
                NumberCell("E2", report.Applications.Count, 10)
            ]);
            WriteRow(writer, 4,
            [
                TextCell("A4", "盘符", 3), TextCell("B4", "应用名称", 3),
                TextCell("C4", "进程文件", 3), TextCell("D4", "读取(GiB)", 3),
                TextCell("E4", "写入(GiB)", 3), TextCell("F4", "合计(GiB)", 3)
            ]);

            for (var index = 0; index < report.Applications.Count; index++)
            {
                var row = dataStartRow + index;
                var app = report.Applications[index];
                var read = app.ReadBytes / Gibibyte;
                var write = app.WriteBytes / Gibibyte;
                WriteRow(writer, row,
                [
                    TextCell($"A{row}", app.VolumeId, 4),
                    TextCell($"B{row}", app.ApplicationName, 4),
                    TextCell($"C{row}", app.ProcessFileName, 4),
                    NumberCell($"D{row}", read, 5),
                    NumberCell($"E{row}", write, 5),
                    FormulaCell($"F{row}", $"D{row}+E{row}", read + write, 5)
                ]);
            }

            var totalRead = report.Applications.Sum(app => app.ReadBytes) / Gibibyte;
            var totalWrite = report.Applications.Sum(app => app.WriteBytes) / Gibibyte;
            WriteRow(writer, totalRow,
            [
                TextCell($"A{totalRow}", "合计", 3),
                FormulaCell($"D{totalRow}", report.Applications.Count == 0 ? "0" : $"SUM(D{dataStartRow}:D{totalRow - 1})", totalRead, 5),
                FormulaCell($"E{totalRow}", report.Applications.Count == 0 ? "0" : $"SUM(E{dataStartRow}:E{totalRow - 1})", totalWrite, 5),
                FormulaCell($"F{totalRow}", $"D{totalRow}+E{totalRow}", totalRead + totalWrite, 5)
            ]);
            writer.WriteEndElement();
            WriteMergeCells(writer, ["A1:F1", "B2:C2", "E2:F2", $"A{totalRow}:C{totalRow}"]);
            writer.WriteStartElement("autoFilter", SpreadsheetNamespace);
            writer.WriteAttributeString("ref", $"A4:F{Math.Max(4, totalRow - 1)}");
            writer.WriteEndElement();
            writer.WriteEndElement();
        });
    }

    private static void WriteWorksheetStart(XmlWriter writer, IReadOnlyList<double> widths, int frozenRows)
    {
        writer.WriteStartDocument();
        writer.WriteStartElement("worksheet", SpreadsheetNamespace);
        writer.WriteStartElement("sheetViews", SpreadsheetNamespace);
        writer.WriteStartElement("sheetView", SpreadsheetNamespace);
        writer.WriteAttributeString("showGridLines", "0");
        writer.WriteAttributeString("workbookViewId", "0");
        writer.WriteStartElement("pane", SpreadsheetNamespace);
        writer.WriteAttributeString("ySplit", frozenRows.ToString(CultureInfo.InvariantCulture));
        writer.WriteAttributeString("topLeftCell", $"A{frozenRows + 1}");
        writer.WriteAttributeString("activePane", "bottomLeft");
        writer.WriteAttributeString("state", "frozen");
        writer.WriteEndElement();
        writer.WriteEndElement();
        writer.WriteEndElement();
        writer.WriteStartElement("cols", SpreadsheetNamespace);
        for (var index = 0; index < widths.Count; index++)
        {
            writer.WriteStartElement("col", SpreadsheetNamespace);
            writer.WriteAttributeString("min", (index + 1).ToString(CultureInfo.InvariantCulture));
            writer.WriteAttributeString("max", (index + 1).ToString(CultureInfo.InvariantCulture));
            writer.WriteAttributeString("width", widths[index].ToString("0.##", CultureInfo.InvariantCulture));
            writer.WriteAttributeString("customWidth", "1");
            writer.WriteEndElement();
        }
        writer.WriteEndElement();
    }

    private static void WriteRow(XmlWriter writer, int rowNumber, IEnumerable<Action<XmlWriter>> cells)
    {
        writer.WriteStartElement("row", SpreadsheetNamespace);
        writer.WriteAttributeString("r", rowNumber.ToString(CultureInfo.InvariantCulture));
        writer.WriteAttributeString("ht", rowNumber == 1 ? "28" : "22");
        writer.WriteAttributeString("customHeight", "1");
        foreach (var cell in cells)
        {
            cell(writer);
        }
        writer.WriteEndElement();
    }

    private static Action<XmlWriter> TextCell(string reference, string value, int style) => writer =>
    {
        writer.WriteStartElement("c", SpreadsheetNamespace);
        writer.WriteAttributeString("r", reference);
        writer.WriteAttributeString("s", style.ToString(CultureInfo.InvariantCulture));
        writer.WriteAttributeString("t", "inlineStr");
        writer.WriteStartElement("is", SpreadsheetNamespace);
        writer.WriteElementString("t", SpreadsheetNamespace, value ?? string.Empty);
        writer.WriteEndElement();
        writer.WriteEndElement();
    };

    private static Action<XmlWriter> NumberCell(string reference, double value, int style) => writer =>
    {
        writer.WriteStartElement("c", SpreadsheetNamespace);
        writer.WriteAttributeString("r", reference);
        writer.WriteAttributeString("s", style.ToString(CultureInfo.InvariantCulture));
        writer.WriteElementString("v", SpreadsheetNamespace, value.ToString("0.###############", CultureInfo.InvariantCulture));
        writer.WriteEndElement();
    };

    private static Action<XmlWriter> NullableNumberCell(string reference, long? value, int style) =>
        value.HasValue ? NumberCell(reference, value.Value, style) : TextCell(reference, "--", 4);

    private static Action<XmlWriter> FormulaCell(
        string reference,
        string formula,
        double cachedValue,
        int style) => writer =>
    {
        writer.WriteStartElement("c", SpreadsheetNamespace);
        writer.WriteAttributeString("r", reference);
        writer.WriteAttributeString("s", style.ToString(CultureInfo.InvariantCulture));
        writer.WriteElementString("f", SpreadsheetNamespace, formula);
        writer.WriteElementString("v", SpreadsheetNamespace, cachedValue.ToString("0.###############", CultureInfo.InvariantCulture));
        writer.WriteEndElement();
    };

    private static void WriteMergeCells(XmlWriter writer, IReadOnlyList<string> ranges)
    {
        writer.WriteStartElement("mergeCells", SpreadsheetNamespace);
        writer.WriteAttributeString("count", ranges.Count.ToString(CultureInfo.InvariantCulture));
        foreach (var range in ranges)
        {
            writer.WriteStartElement("mergeCell", SpreadsheetNamespace);
            writer.WriteAttributeString("ref", range);
            writer.WriteEndElement();
        }
        writer.WriteEndElement();
    }

    private static byte[] CreateXml(Action<XmlWriter> write)
    {
        using var stream = new MemoryStream();
        using (var writer = XmlWriter.Create(stream, new XmlWriterSettings
               {
                   Encoding = new UTF8Encoding(false),
                   Indent = false,
                   CloseOutput = false
               }))
        {
            write(writer);
            writer.WriteEndDocument();
        }
        return stream.ToArray();
    }

    private static void AddText(ZipArchive archive, string path, string content) =>
        AddBytes(archive, path, Encoding.UTF8.GetBytes(content));

    private static void AddBytes(ZipArchive archive, string path, byte[] content)
    {
        var entry = archive.CreateEntry(path, CompressionLevel.Optimal);
        using var stream = entry.Open();
        stream.Write(content);
    }

    private static int HealthStyle(string health) =>
        health.StartsWith("健康", StringComparison.Ordinal) ? 7 : 8;

    private static string FormatDuration(long totalSeconds)
    {
        var duration = TimeSpan.FromSeconds(Math.Max(0, totalSeconds));
        return duration.Days > 0
            ? $"{duration.Days}天{duration.Hours}小时{duration.Minutes}分{duration.Seconds}秒"
            : $"{duration.Hours}小时{duration.Minutes}分{duration.Seconds}秒";
    }

    private static string CreateCoreProperties(DailyReportDocument report) => $"""
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <cp:coreProperties xmlns:cp="http://schemas.openxmlformats.org/package/2006/metadata/core-properties"
                           xmlns:dc="http://purl.org/dc/elements/1.1/"
                           xmlns:dcterms="http://purl.org/dc/terms/"
                           xmlns:dcmitype="http://purl.org/dc/dcmitype/"
                           xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
          <dc:title>硬盘守护精灵 {report.ReportDate:yyyy-MM-dd} 存储报告</dc:title>
          <dc:creator>硬盘桌面助手</dc:creator>
          <dcterms:created xsi:type="dcterms:W3CDTF">{report.GeneratedAt.ToUniversalTime():yyyy-MM-ddTHH:mm:ssZ}</dcterms:created>
        </cp:coreProperties>
        """;

    private const string SpreadsheetNamespace = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string ContentTypesXml = """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
          <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
          <Default Extension="xml" ContentType="application/xml"/>
          <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
          <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
          <Override PartName="/xl/worksheets/sheet2.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
          <Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>
          <Override PartName="/docProps/core.xml" ContentType="application/vnd.openxmlformats-package.core-properties+xml"/>
          <Override PartName="/docProps/app.xml" ContentType="application/vnd.openxmlformats-officedocument.extended-properties+xml"/>
        </Types>
        """;
    private const string RootRelationshipsXml = """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
          <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
          <Relationship Id="rId2" Type="http://schemas.openxmlformats.org/package/2006/relationships/metadata/core-properties" Target="docProps/core.xml"/>
          <Relationship Id="rId3" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/extended-properties" Target="docProps/app.xml"/>
        </Relationships>
        """;
    private const string WorkbookXml = """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"
                  xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
          <sheets>
            <sheet name="日报摘要" sheetId="1" r:id="rId1"/>
            <sheet name="应用明细" sheetId="2" r:id="rId2"/>
          </sheets>
          <calcPr calcId="191029" fullCalcOnLoad="1" forceFullCalc="1"/>
        </workbook>
        """;
    private const string WorkbookRelationshipsXml = """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
          <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
          <Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet2.xml"/>
          <Relationship Id="rId3" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/>
        </Relationships>
        """;
    private const string AppPropertiesXml = """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <Properties xmlns="http://schemas.openxmlformats.org/officeDocument/2006/extended-properties"
                    xmlns:vt="http://schemas.openxmlformats.org/officeDocument/2006/docPropsVTypes">
          <Application>硬盘桌面助手</Application>
        </Properties>
        """;
    private const string StylesXml = """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
          <numFmts count="3">
            <numFmt numFmtId="164" formatCode="0.00"/>
            <numFmt numFmtId="165" formatCode="yyyy-mm-dd"/>
            <numFmt numFmtId="166" formatCode="yyyy-mm-dd hh:mm:ss"/>
          </numFmts>
          <fonts count="3">
            <font><sz val="10"/><name val="Microsoft YaHei"/></font>
            <font><b/><sz val="18"/><color rgb="FFFFFFFF"/><name val="Microsoft YaHei"/></font>
            <font><b/><sz val="10"/><color rgb="FFFFFFFF"/><name val="Microsoft YaHei"/></font>
          </fonts>
          <fills count="6">
            <fill><patternFill patternType="none"/></fill>
            <fill><patternFill patternType="gray125"/></fill>
            <fill><patternFill patternType="solid"><fgColor rgb="FF253147"/><bgColor indexed="64"/></patternFill></fill>
            <fill><patternFill patternType="solid"><fgColor rgb="FF4C8DFF"/><bgColor indexed="64"/></patternFill></fill>
            <fill><patternFill patternType="solid"><fgColor rgb="FFE2F3E8"/><bgColor indexed="64"/></patternFill></fill>
            <fill><patternFill patternType="solid"><fgColor rgb="FFFFE8D1"/><bgColor indexed="64"/></patternFill></fill>
          </fills>
          <borders count="2">
            <border><left/><right/><top/><bottom/><diagonal/></border>
            <border><left style="thin"><color rgb="FFD7DFEA"/></left><right style="thin"><color rgb="FFD7DFEA"/></right><top style="thin"><color rgb="FFD7DFEA"/></top><bottom style="thin"><color rgb="FFD7DFEA"/></bottom><diagonal/></border>
          </borders>
          <cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs>
          <cellXfs count="11">
            <xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/>
            <xf numFmtId="0" fontId="1" fillId="2" borderId="0" xfId="0" applyFont="1" applyFill="1" applyAlignment="1"><alignment horizontal="center" vertical="center"/></xf>
            <xf numFmtId="0" fontId="2" fillId="2" borderId="0" xfId="0" applyFont="1" applyFill="1" applyAlignment="1"><alignment vertical="center"/></xf>
            <xf numFmtId="0" fontId="2" fillId="3" borderId="1" xfId="0" applyFont="1" applyFill="1" applyBorder="1" applyAlignment="1"><alignment horizontal="center" vertical="center"/></xf>
            <xf numFmtId="0" fontId="0" fillId="0" borderId="1" xfId="0" applyBorder="1" applyAlignment="1"><alignment vertical="center"/></xf>
            <xf numFmtId="164" fontId="0" fillId="0" borderId="1" xfId="0" applyNumberFormat="1" applyBorder="1" applyAlignment="1"><alignment horizontal="right" vertical="center"/></xf>
            <xf numFmtId="165" fontId="0" fillId="0" borderId="1" xfId="0" applyNumberFormat="1" applyBorder="1"/>
            <xf numFmtId="0" fontId="0" fillId="4" borderId="1" xfId="0" applyFill="1" applyBorder="1"/>
            <xf numFmtId="0" fontId="0" fillId="5" borderId="1" xfId="0" applyFill="1" applyBorder="1"/>
            <xf numFmtId="166" fontId="0" fillId="0" borderId="1" xfId="0" applyNumberFormat="1" applyBorder="1"/>
            <xf numFmtId="0" fontId="0" fillId="0" borderId="1" xfId="0" applyBorder="1" applyAlignment="1"><alignment horizontal="right" vertical="center"/></xf>
          </cellXfs>
          <cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles>
        </styleSheet>
        """;
}
