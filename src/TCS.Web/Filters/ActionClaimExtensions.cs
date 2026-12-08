using System.Security.Claims;

namespace TCS.Web.Filters;

/// <summary>非 CRUD 的自訂動作名稱（字樣須與 ERP 權限設定、前端 tcs-auth.js 完全一致）。</summary>
public static class TcsActions
{
    /// <summary>可觀看、開啟、填入受訓單頭的雲端證照檔案（todo-2026-12-08 T2）。</summary>
    public const string ViewAttachment = "檢視附件";
}

public static class ActionClaimExtensions
{
    /// <summary>使用者的 action claim（逗號分隔）是否含指定動作。</summary>
    public static bool HasAction(this ClaimsPrincipal user, string action)
    {
        var claim = user.FindFirstValue("action") ?? "";
        return claim
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Contains(action);
    }
}
