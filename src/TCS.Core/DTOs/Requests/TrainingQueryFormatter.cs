namespace TCS.Core.DTOs.Requests;

/// <summary>將受訓查詢條件組成中文摘要,供匯出 Excel 條件列使用(spec 2026-08-10 §4)。</summary>
public static class TrainingQueryFormatter
{
    /// <summary>無任何篩選條件時回傳 null;排序欄位不計入。</summary>
    public static string? ToSummary(TrainingSearchQuery? query)
    {
        if (query is null) return null;

        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(query.Search)) parts.Add($"搜尋「{query.Search.Trim()}」");
        if (!string.IsNullOrWhiteSpace(query.EmployeeId)) parts.Add($"員編 {query.EmployeeId.Trim()}");
        if (!string.IsNullOrWhiteSpace(query.NameContains)) parts.Add($"姓名含 {query.NameContains.Trim()}");
        if (!string.IsNullOrWhiteSpace(query.Department)) parts.Add($"部門 {query.Department.Trim()}");
        if (!string.IsNullOrWhiteSpace(query.LicenseType)) parts.Add($"證照類別 {query.LicenseType.Trim()}");
        if (!string.IsNullOrWhiteSpace(query.Plant)) parts.Add($"廠別 {query.Plant.Trim()}");
        if (query.EffectiveStatuses is { } statuses) parts.Add($"狀態 {string.Join("/", statuses)}");
        if (query.HasDriveFile is bool hasFile) parts.Add(hasFile ? "證照檔案 已上傳" : "證照檔案 未上傳");
        if (query.UnmetHoursOnly == true) parts.Add("時數未達");

        if (query.NextReviewFrom.HasValue && query.NextReviewTo.HasValue)
            parts.Add($"下次回訓 {query.NextReviewFrom:yyyy-MM-dd}~{query.NextReviewTo:yyyy-MM-dd}");
        else if (query.NextReviewFrom.HasValue)
            parts.Add($"下次回訓 {query.NextReviewFrom:yyyy-MM-dd} 起");
        else if (query.NextReviewTo.HasValue)
            parts.Add($"下次回訓 {query.NextReviewTo:yyyy-MM-dd} 止");

        return parts.Count == 0 ? null : string.Join("、", parts);
    }
}
