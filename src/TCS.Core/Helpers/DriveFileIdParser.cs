using System.Text.RegularExpressions;
using System.Web;

namespace TCS.Core.Helpers;

/// <summary>
/// Google Drive 檔案 ID 解析（todo-2026-12-08 T2）。
/// 資料庫只存 ID（TCSTA.TA007）；使用者可貼完整網址或裸 ID，開啟時再以 <see cref="ToUrl"/> 組回網址。
/// 前端 training.js 的 parseDriveFileId 為同一套規則，修改時兩邊須同步。
/// </summary>
public static partial class DriveFileIdParser
{
    private const string Host = "drive.google.com";

    // 結尾用 \z 而非 $：.NET 的 $ 會容許結尾換行，query 參數解碼後夾帶的換行會被存入
    [GeneratedRegex(@"^[A-Za-z0-9_-]{10,64}\z")]
    private static partial Regex IdRegex();

    // /file/d/{ID}/... 或多帳號形式 /file/u/{n}/d/{ID}/...
    [GeneratedRegex(@"^/file/(?:u/\d+/)?d/([^/]+)", RegexOptions.IgnoreCase)]
    private static partial Regex FilePathRegex();

    /// <summary>
    /// 空值／空白 → true 且 id 為 null（代表「沒有檔案」）；可解析 → true 且 id 為純 ID；
    /// 其餘（資料夾網址、非 Drive 網域、格式不符）→ false。
    /// </summary>
    public static bool TryParse(string? input, out string? id)
    {
        id = null;
        if (string.IsNullOrWhiteSpace(input)) return true;

        var text = input.Trim();
        // 容許省略 https:// 的貼法
        if (text.StartsWith(Host + "/", StringComparison.OrdinalIgnoreCase))
            text = "https://" + text;

        string? candidate;
        if (text.Contains("://", StringComparison.Ordinal))
        {
            if (!Uri.TryCreate(text, UriKind.Absolute, out var uri)) return false;
            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return false;
            if (!string.Equals(uri.Host, Host, StringComparison.OrdinalIgnoreCase)) return false;

            var path = uri.AbsolutePath;
            var m = FilePathRegex().Match(path);
            if (m.Success)
                candidate = m.Groups[1].Value;
            else if (path.Equals("/open", StringComparison.OrdinalIgnoreCase)
                     || path.Equals("/uc", StringComparison.OrdinalIgnoreCase))
                candidate = HttpUtility.ParseQueryString(uri.Query).GetValues("id")?[0];   // 重複時取第一個（與前端一致）
            else
                return false;
        }
        else
        {
            candidate = text;
        }

        if (candidate is null || !IdRegex().IsMatch(candidate)) return false;
        id = candidate;
        return true;
    }

    public static string ToUrl(string id) => $"https://{Host}/file/d/{id}/view";
}
