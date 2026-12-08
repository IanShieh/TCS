using TCS.Core.Common;

namespace TCS.Core.Entities;

/// <summary>
/// TrainingHeader PK: (EmployeeId, LicenseType)
/// 沒有 DB FK 到 Employee (Employee 是 view)；Employee 存在性由 Service 層驗證
/// </summary>
public class TrainingHeader : IAuditableEntity
{
    public string EmployeeId { get; set; } = null!;
    public string LicenseType { get; set; } = null!;
    public int? Hours { get; set; }                 // 建立時從 LicenseMaster.Hours 帶入，唯讀；其他類可手動填或留空
    public int? Years { get; set; }                 // 建立時從 LicenseMaster.Years 帶入，唯讀
    public string? Remark { get; set; }
    public string? Plant { get; set; }
    public string? DriveFileId { get; set; }        // Google Drive 證照檔案 ID（TA007）；只存 ID，網址由 DriveFileIdParser.ToUrl 組成
    public string? Creator { get; set; }
    public string? CreateDate { get; set; }
    public string? Modifier { get; set; }
    public string? ModiDate { get; set; }
    public decimal? Flag { get; set; }
    public string? Company { get; set; }
    public string? UsrGroup { get; set; }

    public LicenseMaster? LicenseMasterNav { get; set; }
    public ICollection<TrainingDetail> Details { get; set; } = new List<TrainingDetail>();
}
