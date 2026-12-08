namespace TCS.Core.DTOs.Requests;

/// <summary>
/// 修改受訓單頭請求（僅允許修改 Remark／Plant／DriveFileId；EmployeeId+LicenseType 由 route 帶入）。
/// DriveFileId（可為完整網址或 ID）：null＝未送、保留原值；空白字串＝清除；有值＝解析後寫入。
/// 無「檢視附件」動作者送出的 DriveFileId 一律忽略（保留原值）。
/// </summary>
public record UpdateTrainingHeaderRequest(
    string EmployeeId,
    string LicenseType,
    string? Remark,
    string? Plant,
    string? DriveFileId = null);
