# DB 變更待執行指令(2026-12-08)

對應分支 `feat/status-filter-and-drive-file`、需求文件 `docs/todo-2026-12-08.md`(T2)。

此專案為 DB-first。以下指令請於目標資料庫(`DB_25_0507`)手動執行。
**程式上線前務必先完成此變更**,否則 EF 查詢 `TCSTA` 會因找不到 `TA007` 欄位而全部失敗
(受訓紀錄頁無法載入)。

```sql
USE DB_25_0507;
GO

-- TCSTA 新增 TA007:Google Drive 檔案 ID(證照 PDF),可為 NULL
-- 只存 ID;網址由程式組成 https://drive.google.com/file/d/{ID}/view
IF COL_LENGTH('TCSTA', 'TA007') IS NULL
BEGIN
    ALTER TABLE TCSTA ADD TA007 varchar(64) NULL;
    PRINT 'Added TCSTA.TA007';
END
ELSE
    PRINT 'TCSTA.TA007 already exists.';
GO
```

## 驗證

```sql
-- 應回傳一列:type_name = varchar、max_length = 64、is_nullable = 1
SELECT c.name, t.name AS type_name, c.max_length, c.is_nullable
FROM sys.columns c
JOIN sys.types t ON t.user_type_id = c.user_type_id
WHERE c.object_id = OBJECT_ID('TCSTA') AND c.name = 'TA007';
```

## 另需於 ERP 端設定

- 權限設定新增動作 **`檢視附件`**(字樣須完全一致),並確認登入憑證的 `action` 會帶出此名稱。
- 未設定前,所有人都看不到「開啟檔案」按鈕、證照檔案欄位與篩選條件,其餘功能不受影響。
