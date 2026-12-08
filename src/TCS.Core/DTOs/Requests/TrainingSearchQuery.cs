namespace TCS.Core.DTOs.Requests;

/// <summary>受訓單頭進階搜尋參數（spec §7-3 進階搜尋）</summary>
public class TrainingSearchQuery
{
    /// <summary>快速搜尋；對 EmployeeId / EmployeeName / LicenseType / Description 做 OR LIKE</summary>
    public string? Search { get; set; }
    public string? EmployeeId { get; set; }
    /// <summary>姓名 LIKE</summary>
    public string? NameContains { get; set; }
    public string? Department { get; set; }
    public string? LicenseType { get; set; }
    /// <summary>代表廠別（完全比對）</summary>
    public string? Plant { get; set; }
    /// <summary>狀態複選（已過期／未過期／資料不齊）；未帶、空、或三類全帶皆視為全部</summary>
    public List<ExpiryFilter>? Statuses { get; set; }

    /// <summary>去重後實際生效的狀態篩選；為「全部」（0 項或三類全選）時回傳 null</summary>
    public IReadOnlyCollection<ExpiryFilter>? EffectiveStatuses
    {
        get
        {
            if (Statuses is null) return null;
            var distinct = Statuses.Where(Enum.IsDefined).Distinct().OrderBy(s => s).ToList();
            return distinct.Count is 0 or >= 3 ? null : distinct;
        }
    }
    /// <summary>證照檔案（Drive ID）有無：true＝已上傳、false＝未上傳、null＝不限。僅「檢視附件」動作者有效，否則 Service 忽略</summary>
    public bool? HasDriveFile { get; set; }
    /// <summary>未達時數 &gt; 0</summary>
    public bool? UnmetHoursOnly { get; set; }
    public DateOnly? NextReviewFrom { get; set; }
    public DateOnly? NextReviewTo { get; set; }

    /// <summary>排序欄位（白名單：EmployeeId / LicenseType；其餘忽略）。不計入 IsAdvancedActive</summary>
    public string? SortBy { get; set; }
    public bool SortDesc { get; set; }

    public bool IsAdvancedActive =>
        !string.IsNullOrWhiteSpace(EmployeeId)
        || !string.IsNullOrWhiteSpace(NameContains)
        || !string.IsNullOrWhiteSpace(Department)
        || !string.IsNullOrWhiteSpace(LicenseType)
        || !string.IsNullOrWhiteSpace(Plant)
        || EffectiveStatuses is not null
        || HasDriveFile is not null
        || UnmetHoursOnly == true
        || NextReviewFrom is not null
        || NextReviewTo is not null;
}
