using TCS.Core.Common;
using TCS.Core.DTOs;
using TCS.Core.DTOs.Requests;

namespace TCS.Core.Interfaces;

public interface ITrainingService
{
    // canViewAttachment：呼叫者是否具「檢視附件」動作（由 Controller 自 action claim 判定）。
    // false（預設，採拒絕）時：回傳的 DriveFileId 一律為 null、HasDriveFile 篩選忽略、
    // 新增不寫入 DriveFileId、修改保留既有 DriveFileId。
    Task<PagedResult<TrainingHeaderDto>> GetHeadersAsync(string? employeeId, string? licenseType, int page, int pageSize, TrainingSearchQuery? query = null, bool canViewAttachment = false, CancellationToken ct = default);
    Task<TrainingHeaderDto> GetHeaderAsync(string employeeId, string licenseType, bool canViewAttachment = false, CancellationToken ct = default);
    Task<TrainingHeaderDto> CreateHeaderAsync(CreateTrainingHeaderRequest req, bool canViewAttachment = false, CancellationToken ct = default);
    Task<TrainingHeaderDto> UpdateHeaderAsync(UpdateTrainingHeaderRequest req, bool canViewAttachment = false, CancellationToken ct = default);
    Task DeleteHeaderAsync(string employeeId, string licenseType, CancellationToken ct = default);

    Task<List<TrainingDetailDto>> GetDetailsAsync(string employeeId, string licenseType, CancellationToken ct = default);
    Task<TrainingDetailDto> AddDetailAsync(CreateTrainingDetailRequest req, CancellationToken ct = default);
    Task<TrainingDetailDto> UpdateDetailAsync(UpdateTrainingDetailRequest req, CancellationToken ct = default);
    Task DeleteDetailAsync(string employeeId, string licenseType, DateTime trainingDate, CancellationToken ct = default);
}
