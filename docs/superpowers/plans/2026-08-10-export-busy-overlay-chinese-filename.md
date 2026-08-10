# 匯出 Excel 優化實作計畫(作業中遮罩 + 中文檔名 + 篩選條件記錄)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 兩頁(受訓資料、廠別需求)匯出 Excel 時顯示全螢幕「作業中」遮罩,下載檔名改中文,受訓匯出的篩選條件寫進 Excel 首列。

**Architecture:** 前端新增共用 `window.Busy` 遮罩(比照 `toast.js` 模式),兩頁 `exportExcel()` 包 try/finally 並改 `a.download` 中文檔名。後端新增 `TrainingQueryFormatter` 靜態類別把 `TrainingSearchQuery` 組成中文條件摘要,`ExcelExportService.ExportTrainingHeaders` 加選用參數在表頭上方寫入條件列,`ExportController` 串接並同步改中文檔名。

**Tech Stack:** ASP.NET Core 8(net8.0)、ClosedXML、jQuery + Bootstrap 5、xunit + FluentAssertions + Moq(`tests/TCS.Tests`)。

**Spec:** `docs/superpowers/specs/2026-08-10-export-busy-overlay-chinese-filename-design.md`

## Global Constraints

- 分支:`feat/adjustments-2026-08-07`,每個 task 結尾 commit,訊息格式比照近期 commit(中文、`feat:`/`fix:`/`test:` 前綴),結尾加 `Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>`。
- 檔名日期一律 `yyyyMMdd`(前端由 `new Date().toISOString().slice(0, 10).replace(/-/g, '')` 產生,後端 `DateTime.Today:yyyyMMdd`)。
- 條件列文字格式固定為 `篩選條件:{摘要}`(半形冒號),條目以全形頓號「、」串接。
- 測試指令:`dotnet test tests/TCS.Tests/TCS.Tests.csproj`(全套目前 139 個測試必須全綠)。
- 不改匯出資料內容與欄位;廠別需求匯出不加條件列。

---

### Task 1: TrainingQueryFormatter(條件摘要組字串)

**Files:**
- Create: `src/TCS.Core/DTOs/Requests/TrainingQueryFormatter.cs`
- Test: `tests/TCS.Tests/Helpers/TrainingQueryFormatterTests.cs`

**Interfaces:**
- Consumes: `TCS.Core.DTOs.Requests.TrainingSearchQuery`(既有,欄位:`Search`, `EmployeeId`, `NameContains`, `Department`, `LicenseType`, `Plant`, `ExpiredOnly`(bool?), `UnmetHoursOnly`(bool?), `NextReviewFrom`(DateOnly?), `NextReviewTo`(DateOnly?), `SortBy`, `SortDesc`)
- Produces: `public static string? TrainingQueryFormatter.ToSummary(TrainingSearchQuery? query)` — 無條件回傳 `null`;有條件回傳如 `證照類別 1.1、已過期`(Task 3 的 Controller 使用)

- [ ] **Step 1: 寫失敗測試**

建立 `tests/TCS.Tests/Helpers/TrainingQueryFormatterTests.cs`:

```csharp
using TCS.Core.DTOs.Requests;
using Xunit;

namespace TCS.Tests.Helpers;

public class TrainingQueryFormatterTests
{
    [Fact]
    public void ToSummary_NullQuery_ReturnsNull()
        => Assert.Null(TrainingQueryFormatter.ToSummary(null));

    [Fact]
    public void ToSummary_EmptyQuery_ReturnsNull()
        => Assert.Null(TrainingQueryFormatter.ToSummary(new TrainingSearchQuery()));

    [Fact]
    public void ToSummary_SortOnly_ReturnsNull()
        => Assert.Null(TrainingQueryFormatter.ToSummary(
            new TrainingSearchQuery { SortBy = "EmployeeId", SortDesc = true }));

    [Fact]
    public void ToSummary_Search_UsesQuoteFormat()
        => Assert.Equal("搜尋「王小明」", TrainingQueryFormatter.ToSummary(
            new TrainingSearchQuery { Search = "王小明" }));

    [Fact]
    public void ToSummary_SingleField_LicenseType()
        => Assert.Equal("證照類別 1.1", TrainingQueryFormatter.ToSummary(
            new TrainingSearchQuery { LicenseType = "1.1" }));

    [Fact]
    public void ToSummary_MultipleFields_JoinsInScreenOrder()
        => Assert.Equal("員編 A001、部門 A01、已過期", TrainingQueryFormatter.ToSummary(
            new TrainingSearchQuery { EmployeeId = "A001", Department = "A01", ExpiredOnly = true }));

    [Fact]
    public void ToSummary_AllTextFields_TrimsValues()
        => Assert.Equal("姓名含 王、廠別 1100、時數未達", TrainingQueryFormatter.ToSummary(
            new TrainingSearchQuery { NameContains = " 王 ", Plant = "1100 ", UnmetHoursOnly = true }));

    [Fact]
    public void ToSummary_DateRange_BothEnds()
        => Assert.Equal("下次回訓 2026-01-01~2026-06-30", TrainingQueryFormatter.ToSummary(
            new TrainingSearchQuery
            {
                NextReviewFrom = new DateOnly(2026, 1, 1),
                NextReviewTo = new DateOnly(2026, 6, 30)
            }));

    [Fact]
    public void ToSummary_DateRange_FromOnly()
        => Assert.Equal("下次回訓 2026-01-01 起", TrainingQueryFormatter.ToSummary(
            new TrainingSearchQuery { NextReviewFrom = new DateOnly(2026, 1, 1) }));

    [Fact]
    public void ToSummary_DateRange_ToOnly()
        => Assert.Equal("下次回訓 2026-06-30 止", TrainingQueryFormatter.ToSummary(
            new TrainingSearchQuery { NextReviewTo = new DateOnly(2026, 6, 30) }));
}
```

- [ ] **Step 2: 跑測試確認失敗**

Run: `dotnet test tests/TCS.Tests/TCS.Tests.csproj --filter "FullyQualifiedName~TrainingQueryFormatterTests"`
Expected: 編譯失敗,`TrainingQueryFormatter` 不存在。

- [ ] **Step 3: 實作**

建立 `src/TCS.Core/DTOs/Requests/TrainingQueryFormatter.cs`:

```csharp
namespace TCS.Core.DTOs.Requests;

/// <summary>將受訓查詢條件組成中文摘要,供匯出 Excel 條件列使用(spec 2026-08-10 §4)。</summary>
public static class TrainingQueryFormatter
{
    /// <summary>無任何篩選條件時回傳 null;排序欄位不計入。</summary>
    public static string? ToSummary(TrainingSearchQuery? query)
    {
        if (query is null) return null;

        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(query.Search)) parts.Add($"搜尋「{query.Search.Trim()}」");
        if (!string.IsNullOrWhiteSpace(query.EmployeeId)) parts.Add($"員編 {query.EmployeeId.Trim()}");
        if (!string.IsNullOrWhiteSpace(query.NameContains)) parts.Add($"姓名含 {query.NameContains.Trim()}");
        if (!string.IsNullOrWhiteSpace(query.Department)) parts.Add($"部門 {query.Department.Trim()}");
        if (!string.IsNullOrWhiteSpace(query.LicenseType)) parts.Add($"證照類別 {query.LicenseType.Trim()}");
        if (!string.IsNullOrWhiteSpace(query.Plant)) parts.Add($"廠別 {query.Plant.Trim()}");
        if (query.ExpiredOnly == true) parts.Add("已過期");
        if (query.UnmetHoursOnly == true) parts.Add("時數未達");

        if (query.NextReviewFrom.HasValue && query.NextReviewTo.HasValue)
            parts.Add($"下次回訓 {query.NextReviewFrom:yyyy-MM-dd}~{query.NextReviewTo:yyyy-MM-dd}");
        else if (query.NextReviewFrom.HasValue)
            parts.Add($"下次回訓 {query.NextReviewFrom:yyyy-MM-dd} 起");
        else if (query.NextReviewTo.HasValue)
            parts.Add($"下次回訓 {query.NextReviewTo:yyyy-MM-dd} 止");

        return parts.Count == 0 ? null : string.Join("、", parts);
    }
}
```

- [ ] **Step 4: 跑測試確認通過**

Run: `dotnet test tests/TCS.Tests/TCS.Tests.csproj --filter "FullyQualifiedName~TrainingQueryFormatterTests"`
Expected: 10 個測試全 PASS。

- [ ] **Step 5: Commit**

```bash
git add src/TCS.Core/DTOs/Requests/TrainingQueryFormatter.cs tests/TCS.Tests/Helpers/TrainingQueryFormatterTests.cs
git commit -m "feat: 受訓查詢條件中文摘要 TrainingQueryFormatter (匯出優化 T1)"
```

---

### Task 2: ExcelExportService 條件列

**Files:**
- Modify: `src/TCS.Core/Interfaces/IExcelExportService.cs`
- Modify: `src/TCS.Infrastructure/Services/ExcelExportService.cs`(`ExportTrainingHeaders` 方法)
- Test: `tests/TCS.Tests/Services/ExcelExportServiceTests.cs`(新檔)

**Interfaces:**
- Consumes: `TrainingHeaderDto`(既有 record,位置參數順序:`EmployeeId, EmployeeName, Department, HireDate, LicenseType, Description, Hours, Years, Remark, Plant, LatestAcquireDate, LatestRetrainDate, NextReviewDate, AccumulatedHours, RemainingHours, OverallStatus`)
- Produces: `byte[] ExportTrainingHeaders(IReadOnlyList<TrainingHeaderDto> rows, string? conditionSummary = null)` — Task 3 的 Controller 使用。`conditionSummary` 為 null/空白時版面與現行相同。

備註:測試專案經由 `TCS.Infrastructure` 專案參考可傳遞取得 ClosedXML;若編譯說找不到 `ClosedXML.Excel`,在 `tests/TCS.Tests/TCS.Tests.csproj` 加 `<PackageReference Include="ClosedXML" Version="與 src/TCS.Infrastructure/TCS.Infrastructure.csproj 相同版本" />`。

- [ ] **Step 1: 寫失敗測試**

建立 `tests/TCS.Tests/Services/ExcelExportServiceTests.cs`:

```csharp
using ClosedXML.Excel;
using TCS.Core.DTOs;
using TCS.Infrastructure.Services;
using Xunit;

namespace TCS.Tests.Services;

public class ExcelExportServiceTests
{
    private static TrainingHeaderDto Row(string emp = "A001") =>
        new(emp, "王小明", "A01", "20200101", "1.1", "低壓電氣作業",
            16, 2, null, "1100", null, null, null, 0m, 0m, OverallStatus.無);

    [Fact]
    public void ExportTrainingHeaders_WithConditionSummary_ConditionRowFirst_HeadersShiftDown()
    {
        var bytes = new ExcelExportService()
            .ExportTrainingHeaders(new[] { Row() }, "證照類別 1.1、已過期");

        using var wb = new XLWorkbook(new MemoryStream(bytes));
        var ws = wb.Worksheet(1);
        Assert.Equal("篩選條件:證照類別 1.1、已過期", ws.Cell(1, 1).GetString());
        Assert.True(ws.Cell(1, 1).Style.Font.Bold);
        Assert.True(ws.Cell(1, 1).IsMerged());
        Assert.Equal("員編", ws.Cell(2, 1).GetString());   // 表頭下移到第 2 列
        Assert.Equal("A001", ws.Cell(3, 1).GetString());   // 資料自第 3 列起
    }

    [Fact]
    public void ExportTrainingHeaders_NoSummary_LayoutUnchanged()
    {
        var bytes = new ExcelExportService().ExportTrainingHeaders(new[] { Row() });

        using var wb = new XLWorkbook(new MemoryStream(bytes));
        var ws = wb.Worksheet(1);
        Assert.Equal("員編", ws.Cell(1, 1).GetString());
        Assert.Equal("A001", ws.Cell(2, 1).GetString());
    }

    [Fact]
    public void ExportTrainingHeaders_WhitespaceSummary_TreatedAsNone()
    {
        var bytes = new ExcelExportService().ExportTrainingHeaders(new[] { Row() }, "  ");

        using var wb = new XLWorkbook(new MemoryStream(bytes));
        Assert.Equal("員編", wb.Worksheet(1).Cell(1, 1).GetString());
    }
}
```

- [ ] **Step 2: 跑測試確認失敗**

Run: `dotnet test tests/TCS.Tests/TCS.Tests.csproj --filter "FullyQualifiedName~ExcelExportServiceTests"`
Expected: 編譯失敗,`ExportTrainingHeaders` 沒有兩參數多載。

- [ ] **Step 3: 改介面與實作**

`src/TCS.Core/Interfaces/IExcelExportService.cs` 第 7 行改為:

```csharp
    /// <summary>受訓資料匯出;conditionSummary 有值時於表頭上方寫入「篩選條件:…」列</summary>
    byte[] ExportTrainingHeaders(IReadOnlyList<TrainingHeaderDto> rows, string? conditionSummary = null);
```

`src/TCS.Infrastructure/Services/ExcelExportService.cs` 的 `ExportTrainingHeaders` 改為(僅節錄變動處;`headers` 陣列與資料迴圈內容不變):

```csharp
    public byte[] ExportTrainingHeaders(IReadOnlyList<TrainingHeaderDto> rows, string? conditionSummary = null)
    {
        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet("受訓紀錄");

        var headers = new[]
        {
            "員編", "姓名", "部門", "到職日", "證照類別", "證照名稱",
            "應訓時數", "最新回訓日", "未達時數", "下次回訓", "廠別", "備註", "狀態"
        };

        int headerRow = 1;
        if (!string.IsNullOrWhiteSpace(conditionSummary))
        {
            ws.Range(1, 1, 1, headers.Length).Merge();
            var cell = ws.Cell(1, 1);
            cell.Value = $"篩選條件:{conditionSummary}";
            cell.Style.Font.Bold = true;
            headerRow = 2;
        }

        for (int i = 0; i < headers.Length; i++)
            ws.Cell(headerRow, i + 1).Value = headers[i];

        int row = headerRow + 1;
        foreach (var r in rows)
        {
            // ……既有 13 欄寫入邏輯完全不動(ws.Cell(row, 1..13))……
            row++;
        }

        ws.ColumnsUsed().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }
```

- [ ] **Step 4: 跑測試確認通過(含全套迴歸)**

Run: `dotnet test tests/TCS.Tests/TCS.Tests.csproj`
Expected: 全綠(139 + Task 1 的 10 + 本 task 的 3)。

- [ ] **Step 5: Commit**

```bash
git add src/TCS.Core/Interfaces/IExcelExportService.cs src/TCS.Infrastructure/Services/ExcelExportService.cs tests/TCS.Tests/Services/ExcelExportServiceTests.cs
git commit -m "feat: 受訓匯出 Excel 首列寫入篩選條件 (匯出優化 T2)"
```

---

### Task 3: ExportController 串接 + 中文檔名

**Files:**
- Modify: `src/TCS.Web/Controllers/ExportController.cs:27-48`

**Interfaces:**
- Consumes: `TrainingQueryFormatter.ToSummary(TrainingSearchQuery?)`(Task 1)、`ExportTrainingHeaders(rows, conditionSummary)`(Task 2)
- Produces: GET `api/export/training-headers` 檔名 `受訓資料_{yyyyMMdd}.xlsx`;GET `api/export/plant-requirements` 檔名 `廠別證照需求_{廠別碼}_{yyyyMMdd}.xlsx`(供直接呼叫 API 的情境;瀏覽器下載以前端 `a.download` 為準,見 Task 5)

- [ ] **Step 1: 修改兩個 endpoint**

`ExportHeaders` 方法體改為:

```csharp
        var result = await _trainingSvc.GetHeadersAsync(null, null, 1, int.MaxValue, query, ct);
        var summary = TrainingQueryFormatter.ToSummary(query);
        var bytes = _excelSvc.ExportTrainingHeaders(result.Items, summary);
        return File(bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"受訓資料_{DateTime.Today:yyyyMMdd}.xlsx");
```

`ExportPlantRequirements` 的 `File(...)` 檔名改為:

```csharp
            $"廠別證照需求_{plant.Trim()}_{DateTime.Today:yyyyMMdd}.xlsx");
```

(`using TCS.Core.DTOs.Requests;` 已存在,不需加。)

- [ ] **Step 2: 建置 + 全套測試**

Run: `dotnet test tests/TCS.Tests/TCS.Tests.csproj`
Expected: 全綠。

- [ ] **Step 3: Commit**

```bash
git add src/TCS.Web/Controllers/ExportController.cs
git commit -m "feat: 匯出 API 中文檔名並串接篩選條件摘要 (匯出優化 T3)"
```

---

### Task 4: 共用 Busy 遮罩

**Files:**
- Create: `src/TCS.Web/wwwroot/js/busy.js`
- Modify: `src/TCS.Web/Views/Shared/_Layout.cshtml:28`(`toast.js` 之後加一行)

**Interfaces:**
- Produces: `window.Busy.show()` / `window.Busy.hide()`(Task 5 使用)。`show()` 顯示全螢幕遮罩擋住所有滑鼠操作;`hide()` 隱藏;重複呼叫安全,`hide()` 在未 `show()` 過時不做事。

- [ ] **Step 1: 建立 busy.js**

```js
// 全站共用「作業中」遮罩(匯出優化 spec 2026-08-10 §1):Busy.show() / Busy.hide()。
// 全螢幕半透明遮罩 + spinner,z-index 高於 Bootstrap modal(1055),擋住所有滑鼠操作。
(function () {
    let overlay = null;

    function ensureOverlay() {
        if (overlay) return overlay;
        overlay = document.createElement('div');
        overlay.style.cssText =
            'position:fixed;inset:0;z-index:2000;display:none;' +
            'flex-direction:column;align-items:center;justify-content:center;' +
            'gap:.75rem;background:rgba(0,0,0,.45);color:#fff;';
        const spinner = document.createElement('div');
        spinner.className = 'spinner-border';
        spinner.setAttribute('role', 'status');
        const text = document.createElement('div');
        text.textContent = '作業中，請稍候…';
        overlay.appendChild(spinner);
        overlay.appendChild(text);
        document.body.appendChild(overlay);
        return overlay;
    }

    window.Busy = {
        show() { ensureOverlay().style.display = 'flex'; },
        hide() { if (overlay) overlay.style.display = 'none'; }
    };
})();
```

- [ ] **Step 2: _Layout.cshtml 引用**

在 `<script src="~/js/toast.js" asp-append-version="true"></script>`(第 28 行)之後加:

```html
    <script src="~/js/busy.js" asp-append-version="true"></script>
```

- [ ] **Step 3: 建置確認無誤**

Run: `dotnet build src/TCS.Web/TCS.Web.csproj`
Expected: Build succeeded。

- [ ] **Step 4: Commit**

```bash
git add src/TCS.Web/wwwroot/js/busy.js src/TCS.Web/Views/Shared/_Layout.cshtml
git commit -m "feat: 全站共用作業中遮罩 Busy (匯出優化 T4)"
```

---

### Task 5: 兩頁 exportExcel 套遮罩 + 中文檔名

**Files:**
- Modify: `src/TCS.Web/wwwroot/js/training.js:599-623`(`exportExcel`)
- Modify: `src/TCS.Web/wwwroot/js/plantRequirement.js:142-156`(`exportExcel`)

**Interfaces:**
- Consumes: `window.Busy`(Task 4)、既有 `Toast`/`readErrorMessage`/`cachedPlants`。

- [ ] **Step 1: training.js 的 exportExcel 改為**

```js
async function exportExcel() {
    Busy.show();
    try {
        const advanced = buildAdvancedQuery();
        const params = new URLSearchParams();
        if (advanced) {
            Object.entries(advanced).forEach(([k, v]) => {
                if (v === '' || v === null || v === undefined || v === false) return;
                params.set(`query.${k}`, v);
            });
        } else {
            const search = $('#search').val();
            if (search) params.set('query.Search', search);
        }
        const res = await fetch(`${BASE}/api/export/training-headers?${params}`);
        if (!res.ok) { Toast.error(await readErrorMessage(res, '匯出失敗')); return; }
        const blob = await res.blob();
        const url = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        const today = new Date().toISOString().slice(0, 10).replace(/-/g, '');
        a.download = `受訓資料_${today}.xlsx`;
        document.body.appendChild(a);
        a.click();
        document.body.removeChild(a);
        URL.revokeObjectURL(url);
    } finally {
        Busy.hide();
    }
}
```

- [ ] **Step 2: plantRequirement.js 的 exportExcel 改為**

```js
async function exportExcel() {
    if (!currentPlant) return;
    Busy.show();
    try {
        const res = await fetch(`${BASE}/api/export/plant-requirements?plant=${encodeURIComponent(currentPlant)}`);
        if (!res.ok) { Toast.error(await readErrorMessage(res, '匯出失敗')); return; }
        const blob = await res.blob();
        const url = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        const today = new Date().toISOString().slice(0, 10).replace(/-/g, '');
        const plant = cachedPlants.find(p => p.PlantCode === currentPlant);
        const code = currentPlant.trim();
        const label = plant && plant.PlantName ? `${code} ${plant.PlantName}` : code;
        a.download = `廠別證照需求_${label}_${today}.xlsx`;
        document.body.appendChild(a);
        a.click();
        document.body.removeChild(a);
        URL.revokeObjectURL(url);
    } finally {
        Busy.hide();
    }
}
```

- [ ] **Step 3: 建置確認無誤**

Run: `dotnet build src/TCS.Web/TCS.Web.csproj`
Expected: Build succeeded。

- [ ] **Step 4: Commit**

```bash
git add src/TCS.Web/wwwroot/js/training.js src/TCS.Web/wwwroot/js/plantRequirement.js
git commit -m "feat: 匯出套用作業中遮罩與中文檔名 (匯出優化 T5)"
```

---

### Task 6: 瀏覽器實測

**Files:** 無(驗證;發現問題就修並 commit)

實測方式:啟動網站(`dotnet run --project src/TCS.Web`),用 Playwright MCP 或手動瀏覽器操作。若專案已設定 dotnet-e2e-test skill,可用其啟動/登入流程。

- [ ] **Step 1: 受訓資料頁**
  - 設定篩選(例:證照類別選 1.1、勾「僅已過期」)後按「匯出 Excel」。
  - 確認:遮罩出現(轉圈 + 「作業中，請稍候…」)且期間點不到按鈕;完成後自動消失;下載檔名 `受訓資料_{今日}.xlsx`;開檔第 1 列為 `篩選條件:證照類別 1.1、已過期`(粗體、跨欄),第 2 列表頭。
  - 清除全部篩選再匯一次:Excel 第 1 列直接是表頭(無條件列)。

- [ ] **Step 2: 廠別需求頁**
  - 選一個有名稱的廠別按「匯出 Excel」。
  - 確認:遮罩出現後消失;檔名 `廠別證照需求_{碼} {名稱}_{今日}.xlsx`;Excel 內容不變(表頭第 1 列)。

- [ ] **Step 3: 失敗情境(遮罩必關)**
  - 停掉後端(或用瀏覽器 DevTools 把該請求設為離線)再按匯出:Toast 顯示錯誤、遮罩自動關閉、畫面可繼續操作。

- [ ] **Step 4: 有問題就修,修完重驗;全部通過後若有修正 commit 之**

---

## Self-Review 紀錄

- Spec 覆蓋:§1→T4、§2→T5、§3 前端→T5/後端→T3、§4→T1、§5→T2、測試→各 task + T6。無缺口。
- 型別一致:`ToSummary(TrainingSearchQuery?)` T1/T3 一致;`ExportTrainingHeaders(rows, string? conditionSummary = null)` T2/T3 一致;`Busy.show()/hide()` T4/T5 一致。
- 無佔位符(T2 Step 3 的「既有 13 欄寫入邏輯不動」為明確指示保留原始碼,非 TBD)。
