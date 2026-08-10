using TCS.Core.DTOs;

namespace TCS.Core.Interfaces;

public interface IExcelExportService
{
    /// <summary>受訓資料匯出;conditionSummary 有值時於表頭上方寫入「篩選條件:…」列</summary>
    byte[] ExportTrainingHeaders(IReadOnlyList<TrainingHeaderDto> rows, string? conditionSummary = null);
    /// <summary>廠別需求匯出（單一廠別，欄位與廠別需求頁一致；廠別由檔名承載）</summary>
    byte[] ExportPlantRequirements(IReadOnlyList<PlantRequirementOverviewDto> rows);
}
