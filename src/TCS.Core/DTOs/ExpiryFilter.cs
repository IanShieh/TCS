namespace TCS.Core.DTOs;

/// <summary>
/// 進階搜尋「狀態」篩選用的三類（互斥且涵蓋全部單頭）。
/// 與列表顯示用的 <see cref="OverallStatus"/> 分開：此處只回答「過期了沒／能不能判定」。
/// </summary>
public enum ExpiryFilter
{
    已過期 = 0,
    未過期 = 1,
    資料不齊 = 2
}

public static class ExpiryFilterExtensions
{
    /// <summary>
    /// 無「取得證照」紀錄 → 資料不齊（無法判定）；否則依 OverallStatus 是否為已過期。
    /// 無年限證照有取得紀錄但永不過期 → 未過期。
    /// </summary>
    public static ExpiryFilter ToExpiryFilter(this TrainingHeaderDto dto)
    {
        if (dto.LatestAcquireDate is null) return ExpiryFilter.資料不齊;
        return dto.OverallStatus == OverallStatus.已過期 ? ExpiryFilter.已過期 : ExpiryFilter.未過期;
    }
}
