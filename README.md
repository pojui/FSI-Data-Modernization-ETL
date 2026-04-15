# FSI Data Modernization ETL

A high-performance .NET 8 command-line tool designed for **Financial Services Industry (FSI)** environments to modernize legacy relational databases (e.g., DB2, Oracle, MS SQL) by extracting data into columnar **Parquet** format.

This utility serves as the critical "Extraction" worker component in a modern **AWS Data Lake** architecture, enabling on-premises data to be efficiently compressed, uploaded to Amazon S3, and immediately queryable via Amazon Athena / AWS Glue.

## 🏗️ AWS Data Lake Architecture

```mermaid
graph TD
    subgraph "On-Premises / Corporate Data Center"
        A[(Legacy DB2/Mainframe)] 
        B[ETL Worker Server]
        A -->|ODBC Connection| B
    end
    
    subgraph "AWS FSI Cloud"
        C[(Amazon S3 Data Lake)]
        D[AWS Glue Data Catalog]
        E[Amazon Athena]
        
        B -.->|Upload Parquet| C
        C -->|Schema Crawl| D
        D -->|Metadata| E
        C -->|Standard SQL| E
    end

    style A fill:#007D8C,stroke:#000,color:#fff
    style B fill:#333333,stroke:#000,color:#fff
    style C fill:#3F8624,stroke:#000,color:#fff
    style D fill:#693CC5,stroke:#000,color:#fff
    style E fill:#693CC5,stroke:#000,color:#fff
```

## ✨ Key Features & Cloud Optimization

- **High-Performance Parquet Generation**: Utilizes `ParquetSharp` to directly map ADO.NET DataReaders to columnar structures.
- **Zstd Compression Optimization**: Configurable Zstd compression (levels 1-22) significantly reduces Amazon S3 storage costs and accelerates network transfer times.
- **Batched Processing**: Strictly bounds memory consumption making it ideal for containerized execution in **AWS Fargate** or **AWS Batch**.
- **Dynamic Schema Inference**: Automatically maps legacy RDBMS data types to Parquet native types (e.g., mapping `DECIMAL` to optimal double/bytearrays to prevent precision loss).

## 🚀 Installation & Build

Build the project using the .NET 8 SDK:

```bash
dotnet build -c Release
```

### Self-Contained Deployment (No .NET Runtime Required)

For legacy worker nodes where installing the .NET runtime is impossible, compile a single executable binary:

```bash
# Windows x64 (Single Executable)
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true

# Linux x64 (For AWS Fargate / EC2)
dotnet publish -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true
```

## 🛠️ Usage Example

Execute the ETL process to generate standard `.parquet` files:

```bash
FsiDataModernizationEtl.exe <OdbcDsn> <SqlQueryFilePath> <OutputParquetPath> [Options]
```

### Required Parameters
| Parameter | Description |
|-----------|-------------|
| `OdbcDsn` | System ODBC Data Source Name (DSN) for the legacy database |
| `SqlQueryFilePath` | Absolute/relative path to the SQL query to execute |
| `OutputParquetPath` | Target path where the compressed Parquet file will be saved |

### Advanced Options (Cloud Cost Management)
| Parameter | Default | AWS Impact |
|-----------|---------|------------|
| `RowsPerBatch=N` | 10000 | Controls Memory footprint constraint for ECS Task Sizing. |
| `CompressionLevel=N` | 3 | Zstd level (1-22). Higher compression = Lower S3 storage / Higher CPU. |
| `ProgressReportPeriod=N`| 10000 | stdout intervals for CloudWatch logging aggregation. |

**Example:**
```bash
FsiDataModernizationEtl.exe "FSI_CORE_ODBC" query.sql output.parquet RowsPerBatch=25000 CompressionLevel=5
```

## 🔄 Schema Type Mapping Strategy

Consistent type-mapping is critical for AWS Glue Crawlers. This tool natively handles standard legacy types:

| Legacy DB / ODBC Type | Parquet Logical Type | Athena Compatibility |
|---------------------|----------------------|----------------------|
| `VARCHAR`, `CHAR` | `String` | `string` |
| `INTEGER`, `SMALLINT`| `Int32` | `int` |
| `BIGINT` | `Int64` | `bigint` |
| `DECIMAL`, `NUMERIC` | `Double` | `double` |
| `DATE`, `TIMESTAMP` | `Timestamp (Micros)` | `timestamp` |
| `BLOB` | `ByteArray` | `binary` |

## 🛡️ FSI Security & Compliance
- **No Credentials Stored**: Connects strictly via System DSN configurations to abstract IAM/Authentication away from the application code.
- **Read-Only Operation**: This is an extraction tool designed to run in a Least-Privilege environment.

## 📦 Dependencies
- [ParquetSharp](https://github.com/G-Research/ParquetSharp) v16.1.0 (Apache 2.0)
- System.Data.Odbc v8.0.1 (MIT)
