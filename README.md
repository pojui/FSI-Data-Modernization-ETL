# DB2 to Parquet Converter

.NET 8 命令列工具，透過 ODBC 將 DB2 資料轉換為 Parquet 格式（Zstd 壓縮）。

## 功能特色

- 使用 **ParquetSharp** 高效能寫入 Parquet
- **Zstd 壓縮**（可調整壓縮等級 1-22）
- 批次處理大量資料
- 進度回報
- 完整錯誤處理

## 安裝

```bash
dotnet build -c Release
```

### 獨立部署（不需安裝 .NET Runtime）

```bash
# Windows x64 獨立部署（單一檔案）
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true

# 含壓縮（更小的檔案大小）
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true
```

輸出位置：`bin\Release\net8.0\win-x64\publish\Db2ToParquet.exe`

| 平台 | Runtime Identifier |
|------|---------------------|
| Windows 64-bit | `win-x64` |
| Windows 32-bit | `win-x86` |
| Linux 64-bit | `linux-x64` |
| macOS Intel | `osx-x64` |
| macOS Apple Silicon | `osx-arm64` |

## 使用方式

```bash
Db2ToParquet.exe <OdbcDsn> <SqlQueryFilePath> <OutputParquetPath> [Options]
```

### 必要參數

| 參數 | 說明 |
|------|------|
| OdbcDsn | ODBC 資料來源名稱 |
| SqlQueryFilePath | SQL 查詢檔案路徑 |
| OutputParquetPath | 輸出 Parquet 檔案路徑 |

### 選用參數

| 參數 | 預設值 | 說明 |
|------|--------|------|
| RowsPerBatch | 10000 | 每批次處理的資料列數 |
| CompressionLevel | 3 | Zstd 壓縮等級（1-22） |
| ProgressReportPeriod | 10000 | 每隔幾筆資料回報進度 |

### 範例

```bash
# 基本用法
Db2ToParquet.exe MyDB2DSN query.sql output.parquet

# 自訂批次大小和壓縮等級
Db2ToParquet.exe MyDB2DSN query.sql output.parquet RowsPerBatch=5000 CompressionLevel=5
```

## 支援的資料型別

| DB2/ODBC 型別 | Parquet 型別 |
|--------------|--------------|
| VARCHAR, CHAR | String |
| INTEGER, SMALLINT | Int32 |
| BIGINT | Int64 |
| DECIMAL, NUMERIC | Double |
| DATE, TIMESTAMP | Timestamp |
| BLOB | ByteArray |

## 回傳碼

| 代碼 | 說明 |
|------|------|
| 0 | 成功 |
| -1 | 參數不足 |
| -2 | SQL 查詢檔案不存在 |
| -3 | ODBC 連線失敗 |
| -4 | SQL 執行失敗 |
| -5 | Parquet 寫入失敗 |
| -6 | 參數解析失敗 |

## 專案結構

```
├── Db2ToParquet.csproj   # 專案檔
├── Program.cs            # 主程式、CLI 參數解析
├── ParquetExporter.cs    # 核心轉換邏輯
├── ColumnMapper.cs       # 型別對應
├── Usage.txt             # 使用說明
└── README.md             # 本文件
```

## 相依套件

- [ParquetSharp](https://github.com/G-Research/ParquetSharp) v16.1.0
- System.Data.Odbc v8.0.1
