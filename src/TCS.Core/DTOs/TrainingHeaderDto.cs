namespace TCS.Core.DTOs;

/// <summary>
/// 受訓異動單頭回應 DTO（含衍生欄位，§4-6）
/// </summary>
public record TrainingHeaderDto(
    string EmployeeId,
    string? EmployeeName,
    string? Department,
    string? HireDate,
    string LicenseType,
    string? Description,
    int? Hours,
    int? Years,
    string? Remark,
    string? Plant,
    DateOnly? LatestAcquireDate,
    DateOnly? LatestRetrainDate,
    DateOnly? NextReviewDate,
    decimal AccumulatedHours,
    decimal RemainingHours,
    OverallStatus OverallStatus,
    // Google Drive 證照檔案 ID；無「檢視附件」動作者由 TrainingService 一律遮蔽為 null
    string? DriveFileId = null);
