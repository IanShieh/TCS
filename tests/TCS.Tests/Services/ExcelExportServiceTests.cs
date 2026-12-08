using ClosedXML.Excel;
using TCS.Core.DTOs;
using TCS.Infrastructure.Services;
using Xunit;

namespace TCS.Tests.Services;

public class ExcelExportServiceTests
{
    private static TrainingHeaderDto Row(string emp = "A001") =>
        new(emp, "王小明", "A01", "20200101", "1.1", "低壓電氣作業",
            16, 2, null, "1100", null, null, null, 0m, 0m, OverallStatus.無);

    [Fact]
    public void ExportTrainingHeaders_WithConditionSummary_ConditionRowFirst_HeadersShiftDown()
    {
        var bytes = new ExcelExportService()
            .ExportTrainingHeaders(new[] { Row() }, "證照類別 1.1、已過期");

        using var wb = new XLWorkbook(new MemoryStream(bytes));
        var ws = wb.Worksheet(1);
        Assert.Equal("篩選條件:證照類別 1.1、已過期", ws.Cell(1, 1).GetString());
        Assert.True(ws.Cell(1, 1).Style.Font.Bold);
        Assert.True(ws.Cell(1, 1).IsMerged());
        Assert.Equal("員編", ws.Cell(2, 1).GetString());   // 表頭下移到第 2 列
        Assert.Equal("A001", ws.Cell(3, 1).GetString());   // 資料自第 3 列起
    }

    [Fact]
    public void ExportTrainingHeaders_StatusColumn_IncompleteWhenNoAcquireDate()
    {
        var acquired = Row("A002") with { LatestAcquireDate = new DateOnly(2026, 1, 1), OverallStatus = OverallStatus.已過期 };
        var bytes = new ExcelExportService().ExportTrainingHeaders(new[] { Row(), acquired });

        using var wb = new XLWorkbook(new MemoryStream(bytes));
        var ws = wb.Worksheet(1);
        Assert.Equal("資料不齊", ws.Cell(2, 13).GetString());   // 無取得證照紀錄
        Assert.Equal("已過期", ws.Cell(3, 13).GetString());
    }

    [Fact]
    public void ExportTrainingHeaders_NoSummary_LayoutUnchanged()
    {
        var bytes = new ExcelExportService().ExportTrainingHeaders(new[] { Row() });

        using var wb = new XLWorkbook(new MemoryStream(bytes));
        var ws = wb.Worksheet(1);
        Assert.Equal("員編", ws.Cell(1, 1).GetString());
        Assert.Equal("A001", ws.Cell(2, 1).GetString());
    }

    [Fact]
    public void ExportTrainingHeaders_WhitespaceSummary_TreatedAsNone()
    {
        var bytes = new ExcelExportService().ExportTrainingHeaders(new[] { Row() }, "  ");

        using var wb = new XLWorkbook(new MemoryStream(bytes));
        Assert.Equal("員編", wb.Worksheet(1).Cell(1, 1).GetString());
    }
}
