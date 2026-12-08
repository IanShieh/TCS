using TCS.Core.DTOs;
using TCS.Core.DTOs.Requests;
using Xunit;

namespace TCS.Tests.Helpers;

public class TrainingQueryFormatterTests
{
    [Fact]
    public void ToSummary_NullQuery_ReturnsNull()
        => Assert.Null(TrainingQueryFormatter.ToSummary(null));

    [Fact]
    public void ToSummary_EmptyQuery_ReturnsNull()
        => Assert.Null(TrainingQueryFormatter.ToSummary(new TrainingSearchQuery()));

    [Fact]
    public void ToSummary_SortOnly_ReturnsNull()
        => Assert.Null(TrainingQueryFormatter.ToSummary(
            new TrainingSearchQuery { SortBy = "EmployeeId", SortDesc = true }));

    [Fact]
    public void ToSummary_Search_UsesQuoteFormat()
        => Assert.Equal("搜尋「王小明」", TrainingQueryFormatter.ToSummary(
            new TrainingSearchQuery { Search = "王小明" }));

    [Fact]
    public void ToSummary_SingleField_LicenseType()
        => Assert.Equal("證照類別 1.1", TrainingQueryFormatter.ToSummary(
            new TrainingSearchQuery { LicenseType = "1.1" }));

    [Fact]
    public void ToSummary_MultipleFields_JoinsInScreenOrder()
        => Assert.Equal("員編 A001、部門 A01、狀態 已過期", TrainingQueryFormatter.ToSummary(
            new TrainingSearchQuery { EmployeeId = "A001", Department = "A01", Statuses = new() { ExpiryFilter.已過期 } }));

    [Fact]
    public void ToSummary_Statuses_Multiple_JoinedWithSlash()
        => Assert.Equal("狀態 已過期/資料不齊", TrainingQueryFormatter.ToSummary(
            new TrainingSearchQuery { Statuses = new() { ExpiryFilter.資料不齊, ExpiryFilter.已過期 } }));

    [Theory]
    [InlineData(true, "證照檔案 已上傳")]
    [InlineData(false, "證照檔案 未上傳")]
    public void ToSummary_HasDriveFile(bool has, string expected)
        => Assert.Equal(expected, TrainingQueryFormatter.ToSummary(new TrainingSearchQuery { HasDriveFile = has }));

    [Fact]
    public void ToSummary_Statuses_All_Omitted()
        => Assert.Null(TrainingQueryFormatter.ToSummary(new TrainingSearchQuery
        {
            Statuses = new() { ExpiryFilter.已過期, ExpiryFilter.未過期, ExpiryFilter.資料不齊 }
        }));

    [Fact]
    public void ToSummary_AllTextFields_TrimsValues()
        => Assert.Equal("姓名含 王、廠別 1100、時數未達", TrainingQueryFormatter.ToSummary(
            new TrainingSearchQuery { NameContains = " 王 ", Plant = "1100 ", UnmetHoursOnly = true }));

    [Fact]
    public void ToSummary_DateRange_BothEnds()
        => Assert.Equal("下次回訓 2026-01-01~2026-06-30", TrainingQueryFormatter.ToSummary(
            new TrainingSearchQuery
            {
                NextReviewFrom = new DateOnly(2026, 1, 1),
                NextReviewTo = new DateOnly(2026, 6, 30)
            }));

    [Fact]
    public void ToSummary_DateRange_FromOnly()
        => Assert.Equal("下次回訓 2026-01-01 起", TrainingQueryFormatter.ToSummary(
            new TrainingSearchQuery { NextReviewFrom = new DateOnly(2026, 1, 1) }));

    [Fact]
    public void ToSummary_DateRange_ToOnly()
        => Assert.Equal("下次回訓 2026-06-30 止", TrainingQueryFormatter.ToSummary(
            new TrainingSearchQuery { NextReviewTo = new DateOnly(2026, 6, 30) }));
}
