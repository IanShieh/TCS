namespace TCS.Core.Entities;

/// <summary>
/// 員工 view (CMSMV) — 唯讀，無 EF migration DDL
/// Open item §15 #4: 員工 view 名稱 CMSMV 待確認
/// </summary>
public class Employee
{
    public string EmployeeId { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string? Department { get; set; }
    public string? HireDate { get; set; }   // char(8) YYYYMMDD
    public string? MV022 { get; set; }
    public string? MV023 { get; set; }

    /// <summary>
    /// 非在職：MV022 或 MV023 任一有值。須與 EmployeeRepository.SearchAsync 的在職條件保持一致。
    /// 唯讀屬性（無 setter），EF 不會映射成欄位。
    /// </summary>
    public bool IsResigned => !string.IsNullOrWhiteSpace(MV022) || !string.IsNullOrWhiteSpace(MV023);
}
