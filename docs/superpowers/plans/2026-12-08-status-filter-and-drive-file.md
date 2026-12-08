# 狀態複選篩選 + 雲端檔案 ID Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 受訓紀錄進階搜尋的「僅顯示已過期」改為可複選的「狀態」下拉（已過期／未過期／資料不齊）；受訓單頭新增 Google Drive 檔案 ID 欄位，由新動作權限「檢視附件」管控觀看、開啟與填入。

**Architecture:** 兩項皆沿用現有分層：`TrainingSearchQuery` 帶查詢條件 → `TrainingService.GetHeadersAsync` 於記憶體篩選 → `TrainingQueryFormatter` 產生匯出條件文字。「檢視附件」由 Controller 從 `action` claim 判定後以 `bool canViewAttachment` 傳入 Service，Service 為唯一守門點（遮蔽 ID、忽略篩選、忽略寫入）。前端為 jQuery + Bootstrap 5，不加套件。

**Tech Stack:** ASP.NET Core MVC / EF Core（DB-first，SQL Server）/ FluentValidation / xUnit + Moq + FluentAssertions / jQuery + Bootstrap 5

**Spec:** `docs/todo-2026-12-08.md`

## Global Constraints

- 動作權限名稱字樣：`檢視附件`（完全一致）
- DB 欄位：`TCSTA.TA007`、`varchar(64)`、NULL；DB-first，不產生 EF migration
- 只存 ID；開啟網址固定為 `https://drive.google.com/file/d/{ID}/view`
- ID 格式：`^[A-Za-z0-9_-]{10,64}$`（下限 10 為本計畫所定，用以擋掉明顯誤貼）
- 狀態三類互斥：`LatestAcquireDate == null` → 資料不齊；否則 `OverallStatus == 已過期` → 已過期；其餘 → 未過期
- 狀態全勾或全不勾 = 全部（不篩選、不計入 `IsAdvancedActive`）
- 修改單頭時 `DriveFileId`：`null` = 保留原值、空白字串 = 清為 null、有值 = 解析後寫入
- 無 `檢視附件`：API 回傳的 `DriveFileId` 一律 null；`HasDriveFile` 篩選忽略；新增存 null；修改保留原值
- Excel 匯出不含 ID 欄
- 不引入新前端套件
- 測試指令：`dotnet test`（於 repo 根目錄）；建置：`dotnet build`
- 分支：自目前 `feat/adjustments-2026-08-07` 開 `feat/status-filter-and-drive-file`

## Review Focus

1. 貼上的網址前後帶空白或換行 → 應正常解析（Task 3 `Parse_TrimsWhitespace`）
2. 貼的是資料夾網址（`/drive/folders/{ID}`）或非 `drive.google.com` 網域但路徑含 `/file/d/` → 應拒絕並提示，不可存入（Task 3 `Parse_RejectsFolderUrl`、`Parse_RejectsOtherHost`）
3. `Statuses` 帶重複值或三類全帶 → 視為全部，不啟用進階搜尋（Task 1 `Statuses_AllOrDuplicates_NotActive`）
4. 無 `檢視附件` 者修改備註 → 既有 ID 不得被清掉（Task 4 `UpdateHeader_NoPermission_KeepsDriveFileId`）
5. 無 `檢視附件` 者自行在網址列加 `query.HasDriveFile=true` → 不得藉此得知誰有檔案（Task 4 `GetHeaders_HasDriveFile_IgnoredWithoutPermission`）

---

### Task 1: 狀態篩選（後端）

**Files:**
- Create: `src/TCS.Core/DTOs/ExpiryFilter.cs`
- Modify: `src/TCS.Core/DTOs/Requests/TrainingSearchQuery.cs`
- Modify: `src/TCS.Core/Services/TrainingService.cs:85-86`
- Modify: `src/TCS.Core/DTOs/Requests/TrainingQueryFormatter.cs:18`
- Test: `tests/TCS.Tests/Services/TrainingServiceTests.cs`、`tests/TCS.Tests/Helpers/TrainingQueryFormatterTests.cs`

**Interfaces:**
- Produces:
  - `enum ExpiryFilter { 已過期 = 0, 未過期 = 1, 資料不齊 = 2 }`（namespace `TCS.Core.DTOs`）
  - `static ExpiryFilter ExpiryFilterExtensions.ToExpiryFilter(this TrainingHeaderDto dto)`
  - `TrainingSearchQuery.Statuses : List<ExpiryFilter>?`（取代 `ExpiredOnly`）
  - `TrainingSearchQuery.EffectiveStatuses : IReadOnlyCollection<ExpiryFilter>?` — 去重後為 1 或 2 項時回傳該集合，否則 null

- [ ] **Step 1: 寫失敗測試**

`TrainingServiceTests`：把既有 `GetHeaders_ExpiredOnly_FindsExpired_ReacquiredEscapes` 的查詢改為 `new TrainingSearchQuery { Statuses = new() { ExpiryFilter.已過期 } }`（斷言不變），並新增：

```csharp
// 共用資料：E001 已過期（2020 取證、Years=1）；E002 未過期（上月取證、Years=1）；
// E003 資料不齊（無任何單身）；E004 無年限（上月取證、Years=null）
[Theory]
[InlineData(new[] { ExpiryFilter.已過期 }, new[] { "E001" })]
[InlineData(new[] { ExpiryFilter.未過期 }, new[] { "E002", "E004" })]
[InlineData(new[] { ExpiryFilter.資料不齊 }, new[] { "E003" })]
[InlineData(new[] { ExpiryFilter.已過期, ExpiryFilter.資料不齊 }, new[] { "E001", "E003" })]
[InlineData(new ExpiryFilter[0], new[] { "E001", "E002", "E003", "E004" })]
[InlineData(new[] { ExpiryFilter.已過期, ExpiryFilter.未過期, ExpiryFilter.資料不齊 }, new[] { "E001", "E002", "E003", "E004" })]
public async Task GetHeaders_Statuses_Filters(ExpiryFilter[] statuses, string[] expectedIds)
// 斷言：result.Items.Select(x => x.EmployeeId) 與 expectedIds 等價（BeEquivalentTo）

[Fact]
public async Task GetHeaders_Statuses_CombinesWithUnmetHours()
// Statuses = { 未過期 } + UnmetHoursOnly = true，Hours=8 且無回訓時數 → 只回 E002（E004 Hours 設 null → RemainingHours 0 被排除）

[Fact]
public void Statuses_AllOrDuplicates_NotActive()
// new TrainingSearchQuery { Statuses = 三類全帶 }.IsAdvancedActive == false
// Statuses = { 已過期, 已過期 } → EffectiveStatuses 僅 1 項、IsAdvancedActive == true
// Statuses = null / 空 → EffectiveStatuses == null、IsAdvancedActive == false
```

`TrainingQueryFormatterTests`：既有 `ExpiredOnly = true` 的案例改為 `Statuses = { 已過期 }`，預期片段由 `已過期` 改為 `狀態 已過期`；新增：

```csharp
[Fact] public void Statuses_Multiple_JoinedWithSlash()   // { 已過期, 資料不齊 } → 含 "狀態 已過期/資料不齊"
[Fact] public void Statuses_All_Omitted()                 // 三類全帶 → ToSummary 回 null
```

- [ ] **Step 2: 執行確認失敗**

Run: `dotnet test --filter "FullyQualifiedName~TrainingServiceTests|FullyQualifiedName~TrainingQueryFormatterTests"`
Expected: 編譯失敗（`ExpiryFilter`、`Statuses` 未定義）

- [ ] **Step 3: 實作**

- `ExpiryFilter.cs`：列舉 + `ToExpiryFilter`（判定順序依 Global Constraints）
- `TrainingSearchQuery`：刪除 `ExpiredOnly`；加入 `Statuses`、`EffectiveStatuses`；`IsAdvancedActive` 中 `ExpiredOnly == true` 換成 `EffectiveStatuses is not null`
- `TrainingService`：`ExpiredOnly` 區塊換成 `if (query.EffectiveStatuses is { } st) filtered = filtered.Where(d => st.Contains(d.ToExpiryFilter()));`
- `TrainingQueryFormatter`：輸出 `狀態 {以 "/" 串接，依列舉順序}`；`EffectiveStatuses` 為 null 時不輸出

- [ ] **Step 4: 執行確認通過**

Run: `dotnet test`
Expected: 全綠

- [ ] **Step 5: Commit**

```bash
git add src/TCS.Core tests/TCS.Tests
git commit -m "feat: 受訓進階搜尋狀態改為三類複選篩選（已過期/未過期/資料不齊）"
```

---

### Task 2: 狀態篩選（前端）

**Files:**
- Modify: `src/TCS.Web/Views/Training/Index.cshtml:45-54`
- Modify: `src/TCS.Web/wwwroot/js/training.js`（`buildAdvancedQuery`、`loadHeaders`、`renderTable`、`exportExcel`、`clearAdvancedFields`、初始化）

**Interfaces:**
- Consumes: Task 1 的查詢參數 `query.Statuses`（多值，值為 `0`/`1`/`2`）
- Produces: `appendAdvancedParams(params, advanced)` — `loadHeaders` 與 `exportExcel` 共用；陣列值逐一 `params.append`，其餘沿用原本略過空值／false 的規則

- [ ] **Step 1: 改 `Index.cshtml`**

「僅顯示已過期」checkbox 換成：

```html
<div class="dropdown">
    <label class="form-label small d-block mb-1">狀態</label>
    <button id="adv-Status-btn" class="btn btn-sm btn-outline-secondary dropdown-toggle" type="button"
            data-bs-toggle="dropdown" data-bs-auto-close="outside" aria-expanded="false">全部</button>
    <div class="dropdown-menu p-2" id="adv-Status-menu">
        <div class="form-check"><input class="form-check-input adv-status" type="checkbox" value="0" id="adv-Status-0" checked /><label class="form-check-label" for="adv-Status-0">已過期</label></div>
        <div class="form-check"><input class="form-check-input adv-status" type="checkbox" value="1" id="adv-Status-1" checked /><label class="form-check-label" for="adv-Status-1">未過期</label></div>
        <div class="form-check"><input class="form-check-input adv-status" type="checkbox" value="2" id="adv-Status-2" checked /><label class="form-check-label" for="adv-Status-2">資料不齊</label></div>
    </div>
</div>
```

- [ ] **Step 2: 改 `training.js`**

- `buildAdvancedQuery`：`ExpiredOnly` 換成 `Statuses`（勾選值陣列；勾 0 或 3 項時為 `[]`）；`empty` 判斷改用 `!q.Statuses.length`
- 抽出 `appendAdvancedParams`，`loadHeaders` 與 `exportExcel` 改呼叫它
- 新增 `updateStatusButtonText()`：勾 0 或 3 項顯示「全部」，否則以「、」串接所選標籤；綁在 `.adv-status` 的 `change`
- `clearAdvancedFields`：狀態勾選改為全部勾回（其餘 checkbox 仍取消），並呼叫 `updateStatusButtonText()`
- `renderTable`：`r.LatestAcquireDate` 為 null 時狀態欄顯示「資料不齊」並加 `text-muted`；否則維持原邏輯

- [ ] **Step 3: 驗證**

Run: `dotnet build`
Expected: 0 errors（瀏覽器實測併入 Task 6）

- [ ] **Step 4: Commit**

```bash
git add src/TCS.Web
git commit -m "feat: 進階搜尋狀態改可勾選下拉，資料不齊列顯示灰字"
```

---

### Task 3: Drive 檔案 ID 解析與驗證

**Files:**
- Create: `src/TCS.Core/Helpers/DriveFileIdParser.cs`
- Modify: `src/TCS.Core/DTOs/Requests/CreateTrainingHeaderRequest.cs`、`UpdateTrainingHeaderRequest.cs`
- Modify: `src/TCS.Core/Validators/Training/CreateTrainingHeaderValidator.cs`、`UpdateTrainingHeaderValidator.cs`
- Test: `tests/TCS.Tests/Helpers/DriveFileIdParserTests.cs`（新增）、`tests/TCS.Tests/Validators/TrainingValidatorTests.cs`

**Interfaces:**
- Produces:
  - `static bool DriveFileIdParser.TryParse(string? input, out string? id)` — null／空白 → `true`、`id = null`；可解析 → `true`、`id` 為 ID；否則 `false`
  - `static string DriveFileIdParser.ToUrl(string id)` → `https://drive.google.com/file/d/{id}/view`
  - 兩個 Request record 末端新增 `string? DriveFileId = null`

- [ ] **Step 1: 寫失敗測試**

```csharp
const string Id = "1mlxekDWnQ-OrcSo_nKTviwdezXnh5Su2";

[Theory]
[InlineData("https://drive.google.com/file/d/1mlxekDWnQ-OrcSo_nKTviwdezXnh5Su2/view?usp=drive_link")]
[InlineData("https://drive.google.com/file/d/1mlxekDWnQ-OrcSo_nKTviwdezXnh5Su2/view?usp=sharing")]
[InlineData("https://drive.google.com/file/d/1mlxekDWnQ-OrcSo_nKTviwdezXnh5Su2/preview")]
[InlineData("https://drive.google.com/file/d/1mlxekDWnQ-OrcSo_nKTviwdezXnh5Su2")]
[InlineData("https://drive.google.com/file/u/1/d/1mlxekDWnQ-OrcSo_nKTviwdezXnh5Su2/view")]
[InlineData("https://drive.google.com/open?id=1mlxekDWnQ-OrcSo_nKTviwdezXnh5Su2")]
[InlineData("https://drive.google.com/uc?id=1mlxekDWnQ-OrcSo_nKTviwdezXnh5Su2&export=download")]
[InlineData("1mlxekDWnQ-OrcSo_nKTviwdezXnh5Su2")]
public void Parse_AcceptsKnownForms(string input)          // true, id == Id

[Fact] public void Parse_TrimsWhitespace()                  // "  \n" + 網址 + " \r\n" → true, id == Id
[Theory] [InlineData(null)] [InlineData("")] [InlineData("   ")]
public void Parse_Empty_ReturnsNullId(string? input)        // true, id == null
[Fact] public void Parse_RejectsFolderUrl()                 // https://drive.google.com/drive/folders/{Id} → false
[Fact] public void Parse_RejectsOtherHost()                 // https://evil.example.com/file/d/{Id}/view → false
[Fact] public void Parse_RejectsIllegalChars()              // "abc def!@#xyz" → false
[Fact] public void Parse_RejectsTooShort()                  // "abc123" → false
[Fact] public void Parse_RejectsTooLong()                   // 65 個 'a' → false
[Fact] public void ToUrl_Composes()                         // ToUrl(Id) == "https://drive.google.com/file/d/" + Id + "/view"
```

`TrainingValidatorTests`：Create 與 Update 各加 —— `DriveFileId` 為合法網址 → 通過；為 `"not a link!"` → 失敗且訊息為 `證照檔案需為 Google Drive 檔案網址或檔案 ID`；為 null 與 `""` → 通過。

- [ ] **Step 2: 執行確認失敗**

Run: `dotnet test --filter "FullyQualifiedName~DriveFileIdParserTests|FullyQualifiedName~TrainingValidatorTests"`
Expected: 編譯失敗（`DriveFileIdParser` 未定義）

- [ ] **Step 3: 實作**

- `DriveFileIdParser`：先 `Trim`；若為絕對 http(s) URI，主機須為 `drive.google.com`（不分大小寫），依序比對路徑 `^/file/(?:u/\d+/)?d/([^/]+)` 與查詢參數 `id`（僅限路徑 `/open`、`/uc`）；非 URI 則整段視為候選 ID；候選須符合 `^[A-Za-z0-9_-]{10,64}$`
- 兩個 Validator：`RuleFor(x => x.DriveFileId).Must(v => DriveFileIdParser.TryParse(v, out _)).WithMessage("證照檔案需為 Google Drive 檔案網址或檔案 ID")`

- [ ] **Step 4: 執行確認通過**

Run: `dotnet test`
Expected: 全綠

- [ ] **Step 5: Commit**

```bash
git add src/TCS.Core tests/TCS.Tests
git commit -m "feat: Google Drive 檔案 ID 解析器與單頭請求驗證"
```

---

### Task 4: 單頭 ID 欄位、篩選與「檢視附件」守門（後端）

**Files:**
- Create: `docs/db-changes-2026-12-08.md`（SQL 與驗證查詢，內容取自 spec T2-1）
- Create: `src/TCS.Web/Filters/ActionClaimExtensions.cs`
- Modify: `src/TCS.Core/Entities/TrainingHeader.cs`、`src/TCS.Infrastructure/Configurations/TrainingHeaderConfiguration.cs`
- Modify: `src/TCS.Core/DTOs/TrainingHeaderDto.cs`、`src/TCS.Core/Mapping/MappingExtensions.cs:109-125`
- Modify: `src/TCS.Core/DTOs/Requests/TrainingSearchQuery.cs`、`TrainingQueryFormatter.cs`
- Modify: `src/TCS.Core/Interfaces/ITrainingService.cs`、`src/TCS.Core/Services/TrainingService.cs`
- Modify: `src/TCS.Web/Controllers/TrainingHeaderController.cs`、`ExportController.cs`、`src/TCS.Web/Filters/RequireActionFilter.cs`
- Test: `tests/TCS.Tests/Services/TrainingServiceTests.cs`、`tests/TCS.Tests/Helpers/TrainingQueryFormatterTests.cs`

**Interfaces:**
- Consumes: `DriveFileIdParser.TryParse`、Request 的 `DriveFileId`（Task 3）
- Produces:
  - `TrainingHeader.DriveFileId : string?` ↔ `TA007`（`HasMaxLength(64)`、`IsUnicode(false)`、`IsRequired(false)`）
  - `TrainingHeaderDto` 末端新增 `string? DriveFileId = null`
  - `TrainingSearchQuery.HasDriveFile : bool?`（計入 `IsAdvancedActive`）
  - `ITrainingService` 四個方法各在 `CancellationToken` 前插入 `bool canViewAttachment = false`：
    `GetHeadersAsync(employeeId, licenseType, page, pageSize, query, canViewAttachment, ct)`、
    `GetHeaderAsync(employeeId, licenseType, canViewAttachment, ct)`、
    `CreateHeaderAsync(req, canViewAttachment, ct)`、`UpdateHeaderAsync(req, canViewAttachment, ct)`
  - `static class TcsActions { public const string ViewAttachment = "檢視附件"; }` 與
    `static bool HasAction(this ClaimsPrincipal user, string action)`（皆在 `ActionClaimExtensions.cs`）

- [ ] **Step 1: 寫失敗測試**

`TrainingServiceTests`（共用資料：E001 `DriveFileId = "ID_AAAAAAAAAA"`、E002 `DriveFileId = null`，皆未過期）：

```csharp
[Fact] public async Task GetHeaders_WithPermission_ReturnsDriveFileId()          // canViewAttachment: true → E001 的 DriveFileId == "ID_AAAAAAAAAA"
[Fact] public async Task GetHeaders_NoPermission_MasksDriveFileId()              // 預設（false）→ 所有 Items 的 DriveFileId 皆為 null
[Theory] [InlineData(true, "E001")] [InlineData(false, "E002")]
public async Task GetHeaders_HasDriveFile_Filters(bool has, string expectedId)   // canViewAttachment: true
[Fact] public async Task GetHeaders_HasDriveFile_IgnoredWithoutPermission()      // HasDriveFile = true、無權限 → 回兩筆；且 query.HasDriveFile 被設回 null
[Fact] public async Task GetHeader_NoPermission_MasksDriveFileId()
[Fact] public async Task CreateHeader_WithPermission_StoresParsedId()            // 傳完整網址 → AddHeaderAsync 收到的 entity.DriveFileId 為純 ID
[Fact] public async Task CreateHeader_NoPermission_StoresNull()                  // 傳網址、無權限 → entity.DriveFileId == null
[Fact] public async Task CreateOtherHeader_WithPermission_StoresParsedId()       // IsOther = true 路徑亦寫入
[Fact] public async Task UpdateHeader_NullDriveFileId_Keeps()                    // 有權限、req.DriveFileId = null → 原值不變，Remark 有更新
[Fact] public async Task UpdateHeader_EmptyDriveFileId_Clears()                  // 有權限、"" → null
[Fact] public async Task UpdateHeader_NewDriveFileId_Replaces()                  // 有權限、新網址 → 新 ID
[Fact] public async Task UpdateHeader_NoPermission_KeepsDriveFileId()            // 無權限、傳 "" 或新網址 → 原值不變；回傳 DTO 的 DriveFileId 為 null
```

`TrainingQueryFormatterTests`：`HasDriveFile = true` → 含 `證照檔案 已上傳`；`false` → 含 `證照檔案 未上傳`；null → 不輸出。

- [ ] **Step 2: 執行確認失敗**

Run: `dotnet test --filter "FullyQualifiedName~TrainingServiceTests|FullyQualifiedName~TrainingQueryFormatterTests"`
Expected: 編譯失敗（`DriveFileId`、`HasDriveFile`、`canViewAttachment` 未定義）

- [ ] **Step 3: 實作**

- Entity／Configuration／DTO／`ToDto`：依 Interfaces
- `TrainingService.GetHeadersAsync`：開頭 `if (!canViewAttachment && query is not null) query.HasDriveFile = null;`
  （刻意改動傳入物件：匯出 Controller 隨後以同一物件產生條件文字，無權限時不會出現「證照檔案」字樣；加註解說明）；
  進階篩選區塊加 `HasDriveFile` 條件；分頁前若 `!canViewAttachment`，各 DTO 以 `with { DriveFileId = null }` 遮蔽
- `GetHeaderAsync`／`CreateHeaderAsync`／`CreateOtherHeaderAsync`／`UpdateHeaderAsync`：寫入與遮蔽規則依 Global Constraints；
  解析一律走 `DriveFileIdParser.TryParse`（Validator 已擋格式，Service 取其 `id`）
- `ActionClaimExtensions`：`HasAction` 的切分規則與 `RequireActionFilter` 現行一致（逗號分隔、Trim、去空項）；`RequireActionFilter` 改呼叫它
- `TrainingHeaderApiController`：四個端點傳入 `User.HasAction(TcsActions.ViewAttachment)`
- `ExportController.ExportHeaders`：同樣傳入（匯出仍不輸出 ID 欄，只讓 `HasDriveFile` 篩選生效）
- `docs/db-changes-2026-12-08.md`：比照 `docs/db-changes-2026-06-14.md` 格式

- [ ] **Step 4: 執行確認通過**

Run: `dotnet build` 然後 `dotnet test`
Expected: 0 errors、全綠

- [ ] **Step 5: Commit**

```bash
git add src tests docs/db-changes-2026-12-08.md
git commit -m "feat: 受訓單頭新增雲端檔案 ID（TA007）與「檢視附件」權限守門"
```

---

### Task 5: 雲端檔案 ID（前端）

**Files:**
- Modify: `src/TCS.Web/wwwroot/js/tcs-auth.js`
- Modify: `src/TCS.Web/Views/Training/Index.cshtml`（進階搜尋、工具列、單頭 modal）
- Modify: `src/TCS.Web/wwwroot/js/training.js`

**Interfaces:**
- Consumes: DTO 的 `DriveFileId`、查詢參數 `query.HasDriveFile`、Request 的 `DriveFileId`（Task 4）；`appendAdvancedParams`（Task 2）
- Produces: `TcsAuth.removeIfDenied(map)` — `{ selector: action }`，無該動作時 `$(selector).remove()`

- [ ] **Step 1: `tcs-auth.js` 加 `removeIfDenied` 並匯出**

- [ ] **Step 2: 改 `Index.cshtml`**

- 進階搜尋（代表廠別之後）：`<div class="col-md-3" id="adv-HasDriveFile-group">`，內含標籤「證照檔案」與
  `<select id="adv-HasDriveFile" class="form-select form-select-sm">`，選項 `""`（不限）／`"true"`（已上傳）／`"false"`（未上傳）
- 工具列（`#btn-delete` 之後）：`<button id="btn-open-file" class="btn btn-outline-secondary" disabled>開啟檔案</button>`
- 單頭 modal（`#m-Remark-group` 之後）：`<div id="m-DriveFile-group" class="mb-3">`，內含標籤「證照檔案」、
  `<input type="text" id="m-DriveFileId" class="form-control" maxlength="300" placeholder="貼上 Google Drive 檔案網址或檔案 ID" />`、
  `<div class="form-text" id="m-DriveFile-preview"></div>`

- [ ] **Step 3: 改 `training.js`**

- 新增 `parseDriveFileId(input)`（規則與後端 `DriveFileIdParser` 相同；空白回 `null`、無法解析回 `undefined`）與 `driveFileUrl(id)`
- 初始化：`TcsAuth.removeIfDenied({ '#btn-open-file': '檢視附件', '#m-DriveFile-group': '檢視附件', '#adv-HasDriveFile-group': '檢視附件' })`
- `#m-DriveFileId` 的 `input` 事件更新 `#m-DriveFile-preview`：可解析 → 「檔案 ID：{id}」+ 連結「開啟測試」（`target="_blank" rel="noopener"`）；
  無法解析 → 紅字「無法辨識，請貼上 Google Drive 檔案網址或檔案 ID」；空白 → 清空。以 jQuery `.text()`／`.attr()` 組 DOM，不用字串拼 HTML
- `openHeaderModal`：create 清空欄位；edit 帶入 `item.DriveFileId ?? ''`，並以 `$('#header-form').data('origDriveFileId', ...)` 記下原值；兩者皆觸發預覽更新
- `submitHeader`：欄位存在（`$('#m-DriveFileId').length`）時才處理 ——
  無法解析 → `showModalError` 並中止；create（含其他證照）→ `body.DriveFileId = 值或 null`；
  edit → 僅在 trim 後的值與原值不同時加入 `body.DriveFileId`（清空送 `''`）
- `buildAdvancedQuery`：加 `HasDriveFile: $('#adv-HasDriveFile').val() || ''`（元素不存在時為 `''`），並納入 `empty` 判斷
- `applyHeaderSelection`：`$('#btn-open-file').prop('disabled', !item.DriveFileId)`；`clearHeaderSelection`：設回 disabled
- `#btn-open-file` click：`window.open(driveFileUrl(selectedHeader.DriveFileId), '_blank', 'noopener')`

- [ ] **Step 4: 驗證**

Run: `dotnet build`
Expected: 0 errors

- [ ] **Step 5: Commit**

```bash
git add src/TCS.Web
git commit -m "feat: 受訓單頭證照檔案輸入、開啟按鈕與有無檔案篩選（依「檢視附件」顯示）"
```

---

### Task 6: 整體驗證與文件

**Files:**
- Modify: `docs/todo-2026-12-08.md`（勾選完成項、更新狀態與測試數）
- Modify: `README.md`（API 表／權限說明若有列動作清單則補「檢視附件」）

- [ ] **Step 1:** `dotnet build`（0 errors）與 `dotnet test`（全綠），記下測試總數
- [ ] **Step 2:** 瀏覽器實測 spec T1-4、T2-4 所列項目（需目標資料庫已執行 `docs/db-changes-2026-12-08.md`，且登入憑證可切換有無 `檢視附件`）；無法實測的項目在 todo 中維持未勾並註明原因
- [ ] **Step 3:** 更新 todo 與 README
- [ ] **Step 4: Commit**

```bash
git add docs README.md
git commit -m "docs: 更新 2026-12-08 todo 進度與權限說明"
```
