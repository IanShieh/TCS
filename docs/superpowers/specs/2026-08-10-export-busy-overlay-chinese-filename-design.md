# 匯出 Excel 優化:作業中遮罩 + 中文檔名 + 篩選條件記錄

- 日期:2026-08-10
- 分支:feat/adjustments-2026-08-07(延續)
- 範圍:受訓資料頁、廠別需求頁的「匯出 Excel」

## 背景

兩頁的匯出流程相同:前端 fetch 後端產生的 Excel,再以 blob + `a.download` 觸發下載。問題:

1. 按下按鈕到跳出存檔視窗之間(後端產檔 + 下載)沒有任何提示,使用者不知道系統在作業,且可重複點擊或操作畫面。
2. 檔名是英文(`training_export_20260810.xlsx`、`plant_requirements_1100_20260810.xlsx`),使用者難以辨識內容。
3. 受訓資料匯出常搭配篩選,但檔案本身看不出當時的篩選條件。

## 設計

### 1. 共用「作業中」遮罩(新檔 `src/TCS.Web/wwwroot/js/busy.js`)

- 比照 `toast.js` 模式,掛在 `window.Busy`,提供 `Busy.show()` / `Busy.hide()`。
- 第一次呼叫 `show()` 時動態建立全螢幕遮罩 div 附加到 body:半透明深色背景、置中 Bootstrap `spinner-border`(白色)+ 「作業中，請稍候…」白字。樣式直接寫在元素上,不改 CSS 檔。
- `z-index: 2000`(高於 Bootstrap modal 的 1055),`position: fixed; inset: 0`,擋住所有滑鼠操作。
- `hide()` 隱藏(display: none),元素保留供下次重用。無動畫,無快速開關時序問題。
- `_Layout.cshtml` 在 `toast.js` 之後加一行 `<script src="~/js/busy.js" asp-append-version="true"></script>`,全站可用。

### 2. 兩頁 `exportExcel()` 套用遮罩

`training.js`、`plantRequirement.js` 的 `exportExcel()` 改為:

```js
Busy.show();
try {
    // 既有 fetch + blob 下載流程
} finally {
    Busy.hide();
}
```

成功、失敗(Toast 錯誤照舊)都保證關閉遮罩。

### 3. 中文檔名

下載檔名由前端 `a.download` 決定(蓋過後端 Content-Disposition):

| 頁面 | 檔名 | 範例 |
|---|---|---|
| 廠別需求 | `廠別證照需求_{廠別碼} {廠別名稱}_{yyyyMMdd}.xlsx`,無廠別名稱時只帶廠別碼 | `廠別證照需求_1100 台北廠_20260810.xlsx` |
| 受訓資料 | `受訓資料_{yyyyMMdd}.xlsx`(不帶條件,條件記錄於 Excel 內,見 §5) | `受訓資料_20260810.xlsx` |

廠別名稱從已載入的 `cachedPlants` 取得,不另打 API。廠別碼沿用現行 `.trim()`。

後端 `ExportController` 兩個 endpoint 的 `File(...)` 檔名同步改中文(受訓:`受訓資料_{yyyyMMdd}.xlsx`;廠別:`廠別證照需求_{廠別碼}_{yyyyMMdd}.xlsx`,後端無廠別名稱故只帶碼),讓直接呼叫 API(Swagger 等)也拿到一致命名。ASP.NET Core `File()` 會自動處理非 ASCII 檔名編碼(RFC 5987)。

### 4. 篩選條件摘要(後端組字串)

- 新增靜態類別 `TrainingQueryFormatter`(`src/TCS.Core/DTOs/Requests/`,與 `TrainingSearchQuery` 同層),方法 `ToSummary(TrainingSearchQuery? query)` 回傳 `string?`:
  - 無任何篩選條件 → `null`。
  - 有條件 → 以「、」串接有值的欄位,順序與畫面一致:
    | 欄位 | 呈現 |
    |---|---|
    | Search | `搜尋「{值}」` |
    | EmployeeId | `員編 {值}` |
    | NameContains | `姓名含 {值}` |
    | Department | `部門 {值}` |
    | LicenseType | `證照類別 {值}` |
    | Plant | `廠別 {值}` |
    | ExpiredOnly == true | `已過期` |
    | UnmetHoursOnly == true | `時數未達` |
    | NextReviewFrom / NextReviewTo | `下次回訓 {from:yyyy-MM-dd}~{to:yyyy-MM-dd}`;只填一邊時 `下次回訓 {from} 起` / `下次回訓 {to} 止` |
  - `SortBy` / `SortDesc` 不計入(排序非篩選)。
  - 下拉選單傳的是代碼,條件即顯示代碼(如 `證照類別 1.1`),與使用者認知一致。
- `ExportController.ExportHeaders` 呼叫 formatter,將結果傳給 `ExcelExportService`。

### 5. Excel 首列寫入條件(`ExcelExportService`)

- `IExcelExportService.ExportTrainingHeaders` 簽章改為 `ExportTrainingHeaders(IReadOnlyList<TrainingHeaderDto> rows, string? conditionSummary = null)`。
- `conditionSummary` 有值時:第 1 列跨 13 欄合併儲存格,內容 `篩選條件:{summary}`,粗體;表頭下移至第 2 列,資料自第 3 列起。
- `conditionSummary` 為 null/空白時:版面與現行完全相同(表頭第 1 列)。
- 廠別需求匯出不加條件列(唯一條件是廠別,已呈現在檔名)。

## 錯誤處理

- 匯出失敗:照舊 `Toast.error`,遮罩由 `finally` 保證關閉。
- 條件文字以 `篩選條件:` 開頭寫入儲存格,不會以 `=` 開頭,無公式注入疑慮。

## 測試

- 後端(併入既有測試專案):
  - `TrainingQueryFormatter` 單元測試:單一欄位、多欄位組合順序、日期區間三種型態、空 query / null → null。
  - `ExcelExportService` 測試:有 `conditionSummary` 時第 1 列為條件、表頭在第 2 列;無時表頭在第 1 列(以 ClosedXML 讀回驗證)。
- 前端無自動測試基礎設施,瀏覽器實測:遮罩出現/自動關閉、兩頁下載檔名、Excel 條件列內容。

## 不做的事(YAGNI)

- 不做匯出取消功能。
- 不改匯出的資料內容與欄位。
- 廠別需求頁不加 Excel 條件列。
