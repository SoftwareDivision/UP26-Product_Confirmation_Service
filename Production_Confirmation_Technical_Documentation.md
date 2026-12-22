# Haldiram Production Confirmation System
## Comprehensive Enterprise-Grade Technical Documentation
**Version**: 1.0.0  
**Target Audience**: Software Developers, System Architects, DevOps Engineers, QA Engineers, Support Teams  
**Environment**: Production  

---

## 1. Executive Summary

### Project Name
Haldiram Production Confirmation & Schedule Integration System

### Purpose
The **Haldiram Production Confirmation System** is an enterprise-grade middleware integration solution designed to bridge the gap between floor-level barcode scanning systems and the central SAP ERP system. It automates the extraction, aggregation, validation, and posting of physical production barcodes to SAP, ensuring real-time inventory reconciliation, order tracking, and automated email reporting.

### Business Objectives
- **Automated SAP Postings**: Eliminate manual data entry of production confirmations into SAP, saving hundreds of administrative hours.
- **Double Posting Prevention**: Enforce strict validation rules (serial numbers, quantities) to prevent duplicate transactions.
- **Over-Delivery Controls**: Enforce order limits to ensure scanned physical items do not exceed authorized production limits.
- **Real-Time Visibility**: Provide stakeholders with instant email summaries, Excel sheets of successfully posted orders, and immediate alerts for system failures or quantity inconsistencies.

### Key Features
- **Background Synchronization Engine**: A Windows Service running continuously (5-second polls) or periodically, checking configurations to activate sync runs.
- **Smart Grouping & Serial Generation**: Automatically aggregates raw individual scans from packaging lines by Order, Material, Batch, and Unit, mapping them to structured process order groups with sequential, unique C#-calculated serial keys.
- **SAP ERP Integration**: Connects via secure HTTPS endpoints to fetch production orders and post scanned barcode counts.
- **Automated closedXML Excel Reporting**: Generates detailed, color-coded spreadsheet reports containing successes, errors, and inconsistencies.
- **Targeted Notification Roster**: Broadcasts reports to plant managers, head office operations, and software support teams based on status outcomes.
- **Manual Sync Utility**: A Windows Forms desktop client enabling supervisors to manually pull production schedules for active plants.

### Technology Stack
- **Framework**: .NET Framework 4.8
- **Language**: C# 10
- **Database Engine**: Microsoft SQL Server
- **Data Access**: ADO.NET (SqlConnection, SqlCommand, SqlDataReader, SqlParameter)
- **JSON Serialization**: `System.Text.Json` (v9.0.7)
- **Excel Processor**: `ClosedXML` (v0.105.0) & `DocumentFormat.OpenXml` (v3.1.1)
- **Integration Protocols**: HTTP POST, Basic Access Authentication
- **Reporting Protocol**: SMTP / MIME Mail

---

## 2. System Architecture

### Architecture Pattern
The system is built on a **Modular N-Tier Integration Middleware** pattern. It uses a decoupled architectural layout where operational databases act as a message broker between hardware scanning stations and background sync components.

```mermaid
graph TD
    subgraph Packaging Floor
        ScanStation[Barcode Scanning Stations] -->|Insert raw scans| DB_BP[(Table: BarcodePrint)]
    end

    subgraph Integration Database
        DB_BP
        DB_POD[(Table: ProcessOrderData)]
        DB_SR[(Table: SapResponses)]
        DB_PO[(Table: ProductionOrder)]
    end

    subgraph Middleware Applications
        WinForms[WinForms Sync Utility] -->|Fetch Orders| SAP_Order_API[SAP Production Order API]
        WinForms -->|Insert Orders| DB_PO
        
        Service[ProductionConfirmationService] -->|Gather Scans| DB_BP
        Service -->|Group & Create Serial| DB_POD
        Service -->|Check Limits| DB_PO
        Service -->|Post Counts| SAP_Confirm_API[SAP Confirmation API]
        Service -->|Log Outcome| DB_SR
        Service -->|Generate Excel| ClosedXML[ClosedXML Engine]
        ClosedXML -->|Send Email Reports| SMTP[SMTP Gateway]
    end

    subgraph SAP ERP
        SAP_Order_API
        SAP_Confirm_API
    end
```

### Component Overview
1. **Integration Database**: Stores configuration tables, staging queues, and audit tables.
2. **Windows Forms Utility (Haldiram Production Schedule)**: Supervisor tool to sync order schedules from SAP.
3. **Windows Service (ProductionConfirmationService)**: Background processing system handling grouping, posting, and reporting.

### Layer Responsibilities
- **Data Presentation Layer**: Windows Forms UI (`Form1.cs`) with progress tracking and execution loggers.
- **Business Logic Layer**: Grouping logic, limit compliance checks, retry loops, SMTP configuration builders, and Excel spreadsheet mappers.
- **API Communication Layer**: `ExternalBarcodeApiService` and `ExternalApiServiceProductionOrder` translating objects to JSON strings and posting to SAP gateways.
- **Data Access Layer**: `DBHelper.cs` wrapping SQL connection pools, handling transactions, timeouts, and logging query failures.

### Data Flow
1. Barcodes from packaging lines are written to `BarcodePrint` with `SapFlag = '0'`.
2. `ProductionConfirmationService` aggregates these records, maps them to `ProcessOrderData` with status `N` (New), and marks `BarcodePrint` rows as `1` (Processed).
3. The Service verifies that the scanned volume does not exceed the order's allowed quantity in `ProductionOrder`.
4. The service posts validated batches to the SAP ERP API.
5. The API response status is saved in `SapResponses` and `ProcessOrderData` is updated (`S` = success, `E` = error, `I` = inconsistent).
6. SMTP mail reports are dispatched with ClosedXML Excel spreadsheets.

---

## 3. Solution Structure

### Hierarchical Tree Structure
```
Production Confirmation/
├── Haldiram Production Schedule/
│   └── WindowsFormsApp4/
│       ├── WindowsFormsApp4.sln
│       ├── packages/
│       └── WindowsFormsApp4/
│           ├── Properties/
│           │   ├── AssemblyInfo.cs
│           │   ├── Resources.Designer.cs
│           │   └── Settings.Designer.cs
│           ├── App.config
│           ├── DBHelper.cs
│           ├── ExternalApiServiceProductionOrder.cs
│           ├── Form1.cs
│           ├── Form1.Designer.cs
│           ├── ProductionOrderProcessor.cs (Stub)
│           ├── Program.cs
│           ├── WindowsFormsApp4.csproj
│           └── packages.config
└── ProductionConfirmationService/
    ├── ProductionConfirmationService.sln
    ├── packages/
    └── ProductionConfirmationService/
        ├── Properties/
        │   └── AssemblyInfo.cs
        ├── App.config
        ├── DBHelper.cs
        ├── ExternalBarcodeApiService.cs
        ├── Install.cmd
        ├── ProductionConfirmationService.csproj
        ├── Program.cs
        ├── ProjectInstaller.cs
        ├── ProjectInstaller.Designer.cs
        ├── Service1.cs
        ├── Service1.Designer.cs
        └── packages.config
```

### Folder Purposes & Responsibilities
- **`Haldiram Production Schedule`**: Houses the desktop application used by operators to download and sync SAP production order sheets into the local database.
- **`ProductionConfirmationService`**: Houses the background process scheduling, barcode grouping, SAP API posting, and email reporting logic.
- **`Properties`**: Manages assembly attributes, visual resources, and default settings.

---

## 4. Technology Stack Analysis

### Programming Languages
- **C# 10** (.NET Framework 4.8)

### Frameworks & Libraries
- **ADO.NET**: For direct, raw SQL connections and low-latency database queries.
- **System.Text.Json (v9.0.7)**: Configured with custom converters for robust string-to-int parsing.
- **ClosedXML (v0.105.0)**: Built on OpenXML to create spreadsheet reports directly in memory.

### NuGet Packages
```xml
<packages>
  <package id="ClosedXML" version="0.105.0" targetFramework="net48" />
  <package id="ClosedXML.Parser" version="2.0.0" targetFramework="net48" />
  <package id="DocumentFormat.OpenXml" version="3.1.1" targetFramework="net48" />
  <package id="ExcelNumberFormat" version="1.1.0" targetFramework="net48" />
  <package id="System.Text.Json" version="9.0.7" targetFramework="net48" />
  <package id="SixLabors.Fonts" version="1.0.0" targetFramework="net48" />
</packages>
```

### Database Technologies
- **Microsoft SQL Server**: Handles relational schema, locks, and transactional processing.

### Authentication & Security
- **Basic Access Authentication**: Configured with encoded headers (`Authorization: Basic MDM_OP:Order@123`) over secure HTTPS.
- **Parameterized SQL**: Protects database interactions against SQL injection attacks.

---

## 5. Database Documentation

### Entity Relationship Diagram (ERD)
```mermaid
erDiagram
    ProductionConfirmation {
        string Plant PK
        string Code
        bit IsActive
        bit ApiIsActive
    }
    BarcodePrint {
        string NewPlant FK
        string SapFlag
        string NewBarcode
        int OrderNo
        string OldSapCode
        string NewBatchNo
        string unit
        datetime EntryDate
    }
    ProcessOrderData {
        int srno PK
        string Plant FK
        string SerialNumber
        string Material
        datetime PA_Date
        time PA_Time
        datetime PostingDate
        string SalesUnit
        datetime SecondScanDate
        time SecondScanTime
        datetime RecordSendingDate
        time RecordSendingTime
        string Username
        string ProcessOrder FK
        string OrderType
        int ScannedQuantity
        string UnityOfEntry
        string Batch
        datetime BatchMfgDate
        string SerialStatus
        string UnbinnedFlag
        string PI_Flag
        int genyear
        int genmonth
        datetime Genrdate
    }
    ProductionOrder {
        int Id PK
        int OrderNo PK
        string PlantCode FK
        string Material
        string MaterialDescription
        int OrderQty
        string UOM
        string Batch
        datetime BsDate
        int CurQTY
        int BalQTY
        string ComFlag
        datetime UploadDate
        string UploadTime
        datetime UpdateDate
        string UpdateTime
        decimal MRP
        decimal OverDelivery
        decimal UnderDelivery
    }
    SapResponses {
        int Id PK
        string Remarks
        string Plant FK
        string Serial_Number FK
        string Status
        string Orderno FK
        string Material
        string Batch
        int UpdatedQuantity
        time UpdatedTime
        date UpdatedDate
        datetime Created
        string ErrorRemarks
    }
    Miscellaneous {
        string KeyName PK
        string KeyValue
    }
    smtpdetails {
        string smtpHost
        int smtpPort
        string username
        string password
    }
    EmailRecipients {
        string EmailAddress PK
        string PlantCode FK
        bit IsActive
    }
    ServiceControl {
        string ServiceName PK
        bit IsActive
    }

    ProductionConfirmation ||--o{ BarcodePrint : "configures"
    BarcodePrint ||--o{ ProcessOrderData : "aggregates into"
    ProductionOrder ||--o{ ProcessOrderData : "defines limits for"
    ProcessOrderData ||--o{ SapResponses : "audits postings for"
    ProductionConfirmation ||--o{ EmailRecipients : "targets"
```

### Table Schema Details

#### Table: `ProductionConfirmation`
Stores active plants and their status codes.
- `Plant` (varchar(100), Primary Key)
- `Code` (varchar(20), Unique Code)
- `IsActive` (bit, active flag for Service)
- `ApiIsActive` (bit, active flag for WinForms Order Sync)

#### Table: `BarcodePrint`
Queue storing scanned barcodes from the production line.
- `NewPlant` (varchar(50), Plant code)
- `SapFlag` (char(1), Status flag: `'0'` = pending, `'1'` = processed)
- `NewBarcode` (varchar(100), Unique printed barcode)
- `OrderNo` (int, target production order)
- `OldSapCode` (varchar(50), material code)
- `NewBatchNo` (varchar(50), packaging batch)
- `unit` (varchar(10), unit of measurement)
- `EntryDate` (datetime, date scanned)

#### Table: `ProcessOrderData`
Grouped records mapped to serial numbers, staging for SAP upload.
- `srno` (int, Primary Key Identity)
- `Plant` (varchar(100), plant name)
- `SerialNumber` (varchar(30), unique sequence ID format `"A" + srno`)
- `Material` (varchar(50), SAP Material code)
- `PA_Date` / `PA_Time` (datetime / time, scan timestamp)
- `PostingDate` (datetime, posting execution date)
- `SalesUnit` (varchar(10))
- `Username` (varchar(50), configured user)
- `ProcessOrder` (varchar(20), target process order)
- `OrderType` (varchar(10), default `'YPI2'`)
- `ScannedQuantity` (int, total grouped items)
- `SerialStatus` (char(1), status: `'N'` = new, `'S'` = sent, `'E'` = error, `'I'` = inconsistent)

#### Table: `ProductionOrder`
Local cache of SAP production orders, indicating total allowed quantity.
- `OrderNo` (int, Primary Key)
- `PlantCode` (varchar(20))
- `Material` (varchar(50))
- `OrderQty` (int, total allowed order size)
- `UOM` (varchar(10))
- `BsDate` (datetime, order start date)

---

## 6. API Documentation

### 1. SAP Production Order Sync API (Fetch Order Master)
Used by the Windows Forms desktop application to retrieve authorized schedules.
- **HTTP Method**: POST
- **URL**: `https://aarkaygetporder.haldiram.com`
- **Headers**: `Authorization: Basic [Base64Credentials]`
- **Request Payload**:
```json
{
  "Request": [
    {
      "Plant": "HA",
      "Start_date": "20260713",
      "Order_type": "YPI2"
    }
  ]
}
```
- **Response Structure**:
```json
{
  "Response": [
    {
      "Plant": "HA",
      "Production_Order": "000001257540-0020",
      "Material": "FMCG123456",
      "Order_Type": "YPI2",
      "Creation_Date": 20260710,
      "Creation_Time": 143000,
      "Total_Quantity": "500.000",
      "Production_UOM": "BAG",
      "Order_Start_Date": 20260713,
      "Material_MRP": "100.00"
    }
  ]
}
```

### 2. SAP Serial Number Posting API (Post Confirmations)
Used by the background Windows service to write confirmation logs.
- **HTTP Method**: POST
- **URL**: `https://aarkaysnhr30.haldiram.com`
- **Headers**: `Authorization: Basic MDM_OP:Order@123`, `Content-Type: application/json`
- **Request Payload**:
```json
{
  "Request": {
    "Plant": "Noida Plant",
    "Serial_Number": "A0000000000001402",
    "Material": "FMCG123456",
    "PA_Date": "20260713",
    "PA_Time": "142852",
    "Posting_date": "20260713",
    "Sales_Unit": "BAG",
    "SecondScan_Date": "20260713",
    "SecondScan_Time": "142852",
    "RecordSending_Date": "20260713",
    "RecordSending_Time": "142852",
    "Username": "SYS_INTEGRATOR",
    "Process_Order": "000001257540",
    "Order_Type": "YPI2",
    "Quantity": "150",
    "UnityOf_Entry": "BAG",
    "Batch": "B130726",
    "BatchMFG_Date": "20260713",
    "Serial_Status": "N",
    "Unbinned_Flag": "",
    "PI_Flag": ""
  }
}
```
- **Response Structure**:
```json
{
  "Response": {
    "Remarks": "Success",
    "Plant": "Noida Plant",
    "Serial_Number": "A0000000000001402",
    "Status": "S",
    "OrderNo": "000001257540",
    "Material": "FMCG123456",
    "Batch": "B130726",
    "UpdatedQuantity": 150,
    "UpdatedTime": 142852,
    "UpdatedDate": 20260713
  }
}
```

---

## 7. Business Logic Documentation

### Raw Scans Aggregation Logic
1. The service queries all active plants from `ProductionConfirmation`.
2. For each plant code, it selects unprocessed scans:
   ```sql
   SELECT * FROM BarcodePrint WHERE NewPlant = @plant AND SapFlag = '0' ORDER BY SapFlag
   ```
3. It filters unique barcode records and groups them using LINQ:
   ```csharp
   var distinctRows = Barcoderesult.AsEnumerable()
       .GroupBy(row => row["NewBarcode"].ToString())
       .Select(group => group.First())
       .CopyToDataTable();
   ```
4. The records are grouped by: `NewPlant`, `OrderNo`, `OldSapCode`, `NewBatchNo`, and `unit`.
5. For each group, the system computes the next serial sequence using:
   ```sql
   SELECT ISNULL(MAX(SrNo), 0) + 1 AS NextSrNo FROM ProcessOrderData
   ```
6. The serial string is formatted as: `"A" + NextSrNo.ToString().PadLeft(16, '0')`.
7. The aggregated group is inserted into `ProcessOrderData` with `SerialStatus = 'N'`.
8. The service updates the corresponding rows in `BarcodePrint` to set `SapFlag = '1'` using a CTE with up to 3 retry attempts:
   ```sql
   WITH Top100 AS (
       SELECT TOP (@scannedcount) * FROM BarcodePrint 
       WHERE SapFlag = '0' AND NewPlant = @Plant AND Orderno = @Orderno AND Newbatchno = @newbatch AND oldsapcode = @oldsapcode 
       ORDER BY Newbarcode
   ) 
   UPDATE Top100 SET SapFlag = '1'
   ```

### SAP Posting Logic & Quantity Verification
1. The service reads all staging records with status `'N'`.
2. It fetches the allowed order quantity from `ProductionOrder` and computes the sum of scanned quantities already processed:
   ```sql
   SELECT SUM(ScannedQuantity) FROM ProcessOrderData WHERE ProcessOrder = @orderNo
   ```
3. **Validation Rule**:
   - If `totalScanned <= quantity`, the record is posted to the SAP API.
   - If `totalScanned > quantity`, the post is blocked, and the status in `ProcessOrderData` is updated to `'I'` (Inconsistent).
4. **API Responses**:
   - `Success`: Status in `ProcessOrderData` is set to `'S'`.
   - `Duplicate Serial Number`: Status is set to `'S'` if material and quantities match the existing record.
   - `Network Failures / Timeouts`: Status is set to `'E'` (Error) to queue the record for retry in the next cycle.

---

## 8. Code Documentation

### Key Classes

#### `DBHelper` (Shared)
Coordinates direct database access and connection lifetimes.
- `connectionString` / `commandTimeoutSeconds`: Configured via `App.config`.
- `ExecuteQueryAsync(string query, List<SqlParameter> params)`: Runs queries and returns a populated `DataTable`.
- `ExecuteNonQueryAsync(string query, List<SqlParameter> params)`: Runs updates/inserts and returns rows affected.
- `ExecuteScalarAsync(string query, List<SqlParameter> params)`: Runs scalars and returns the first column of the first row.

#### `Service1` (ProductionConfirmationService)
Manages the background threads and periodic tasks.
- `OnStart()`: Initializes the execution thread based on `IntervalMinutes` (0 = continuous run loop, -1 = aligned to top of hour, >0 = timer interval).
- `RunContinuously()`: Continuous execution loop checking `ServiceControl` and sleeping for 5 seconds between runs.
- `DoWork()`: Orchestrates scan grouping, quantity checks, SAP uploads, database updates, and email distributions.

#### `ExternalBarcodeApiService` (ProductionConfirmationService)
Coordinates API integrations with the SAP endpoint.
- `SetBasicAuthentication()`: Encodes credentials (`MDM_OP:Order@123`) into Basic Auth headers.
- `InsertDataIntoSap(ProcessOrderData data)`: Performs serialization, constructs the request payload, manages timeout/HTTP errors, and parses responses into `SapResponse` objects.

---

## 9. Authentication and Security

- **Integration Encryption**: All communications with SAP endpoints use TLS HTTPS.
- **API Credentials**: Configured with a static service account using Basic Authentication:
  - Account: `MDM_OP`
  - Passphrase: `Order@123`
- **Data Access Security**: All database interactions use parameter bindings to prevent SQL injection vulnerabilities.
- **No Direct Execution**: Execution of raw ad-hoc SQL strings is avoided; all operations use explicit parameter lists.

---

## 10. Configuration Documentation

### `App.config` (Service Settings)
```xml
<appSettings>
  <!-- 0 = continuous loop, -1 = top of the hour, >0 = timer interval in minutes -->
  <add key="IntervalMinutes" value="0" />
  <!-- Database Connection Timeout (0 = infinite wait) -->
  <add key="DbCommandTimeoutSeconds" value="0" />
</appSettings>
<connectionStrings>
  <add name="con" connectionString="Data Source=DHIRAJ-PC;Database=Haldiram_Barcode_Line;User Id=sa;Password=system;" />
</connectionStrings>
```

### Miscellaneous Setting Keys
Stored in the `Miscellaneous` database table:
- `User Name`: Default username used for SAP payloads.
- `Order_Type`: Default order type (e.g. `'YPI2'`) when missing from order masters.

---

## 11. Deployment Architecture

### Deployment Environment Setup
- **OS**: Windows Server 2016 or newer.
- **Framework**: .NET Framework 4.8.
- **Permissions**: Administrator privileges for Windows Service deployment.

### Service Installation
Deploy the service using the command line with Administrator privileges:
```cmd
:: Create the Windows Service
sc create "Haldiram_Data_Service" binPath= "D:\Services\ProductionConfirmationService\ProductionConfirmationService.exe" start= auto

:: Start the Service
sc start "Haldiram_Data_Service"
```

### Service Update Process
Use `Install.cmd` to update the service:
1. Stops the running service: `sc stop "Haldiram_Data_Service"`.
2. Copies the updated executable to the folder.
3. Restarts the service: `sc start "Haldiram_Data_Service"`.

---

## 12. Sequence and Flow Diagrams

### Complete Synchronization Lifecycle
```mermaid
sequenceDiagram
    autonumber
    participant LineScanner as Line Scanners
    participant DB as SQL Server Database
    participant Service as ProductionConfirmationService
    participant SAP as SAP ERP API Gateway
    participant Mail as SMTP Mail Server

    LineScanner->>DB: Insert scanned barcodes (SapFlag = '0')
    loop Background Thread Poll
        Service->>DB: Query IsActive plant codes
        DB-->>Service: Return Noida, Nagpur, etc.
        Service->>DB: Select raw scans where SapFlag = '0'
        DB-->>Service: Return scan records
        Service->>Service: Group by Order & Batch, compute Serial Number
        Service->>DB: Insert ProcessOrderData (SerialStatus = 'N')
        Service->>DB: Update BarcodePrint set SapFlag = '1'
        Service->>DB: Query OrderQty vs. Sum ScannedQuantity
        DB-->>Service: Return quantities
        alt Quantity is within limits
            Service->>SAP: HTTP POST to Confirmation API
            SAP-->>Service: Return Success (Remarks: "Success")
            Service->>DB: Update ProcessOrderData set SerialStatus = 'S'
            Service->>DB: Write log to SapResponses
        else Quantity exceeds limits
            Service->>DB: Update ProcessOrderData set SerialStatus = 'I' (Inconsistent)
        end
        Service->>Service: Generate Excel report using ClosedXML
        Service->>DB: Query SMTP settings & EmailRecipients
        DB-->>Service: Return credentials & addresses
        Service->>Mail: Send run summaries and Excel sheets
    end
```

---

## 13. Performance Analysis

### Database Lock Issues
- **Problem**: Large transactions on `BarcodePrint` updates can lead to database page locks.
- **Mitigation**: The update query uses a CTE (`WITH Top100 AS ...`) to process records in small batches, reducing lock durations.

### ClosedXML Memory Footprint
- **Problem**: Building large spreadsheets in memory can cause memory spikes.
- **Mitigation**: The service generates Excel sheets only for the current run's processed items, avoiding large historical queries.

### Async/Await Optimizations
- **Problem**: Thread blocking on heavy operations.
- **Mitigation**: Database and network operations use asynchronous calls (`ExecuteQueryAsync`, `PostAsync`), keeping the execution threads responsive.

---

## 14. Error Handling and Logging

### Logging Strategy
All exceptions are logged to the file system.
- Logs are written to the application's base directory under a `/Logs` subdirectory.
- The system automatically creates daily rolling log files named: `YYYY-MM-DD.txt`.

### Database Connection Failures
- The `DBHelper` wraps operations in `try-catch` blocks and logs errors to `db_error_log.txt`.
- Failed operations return empty `DataTable` objects, preventing the service from crashing.

---

## 15. Testing Documentation

### Unit Testing Scope
- **Serialization Tests**: Verify that JSON payloads are correctly serialized/deserialized, testing custom converters.
- **Validation Tests**: Verify the quantity limit checker using mock production orders.

### Integration Testing Scope
- **API Tests**: Verify request payloads using mock SAP endpoints.
- **Database Tests**: Verify transactional consistency for barcode updates and sequence allocations.

---

## 16. External Integrations

1. **SAP API Interface**: HTTPS JSON interface for order fetching and barcode postings.
2. **SMTP Relay**: Connects to the local SMTP server for report delivery.

---

## 17. Troubleshooting Guide

| Issue | Root Cause | Resolution |
| :--- | :--- | :--- |
| **Duplicate Serial Number in SAP** | Staging record was re-sent | Verify status in `SapResponses`. If quantities match, update `ProcessOrderData` to `'S'`. |
| **API Timeout Errors** | Network issues or SAP endpoint is down | Check logs in `Logs/YYYY-MM-DD.txt`. The service will automatically retry in the next run. |
| **No Mail Dispatched** | Incorrect SMTP credentials or ports | Verify values in `smtpdetails` table. Ensure SSL settings match. |
| **High Database CPU usage** | Missing database indexes on lookup columns | Create indexes on `BarcodePrint(SapFlag, NewPlant)` and `ProcessOrderData(SerialStatus)`. |

---

## 18. Developer Onboarding Guide

### Prerequisites
- Install **Visual Studio 2022** with the `.NET Desktop Development` workload.
- Install **SQL Server Express** or Developer Edition.

### Setup Steps
1. Clone the repository to your local workspace.
2. Open the solution file `ProductionConfirmationService.sln` in Visual Studio.
3. Restore all NuGet packages using NuGet Package Manager.
4. Execute the database script to create the necessary tables (`BarcodePrint`, `ProcessOrderData`, etc.).
5. Update the connection string in `App.config` to point to your local SQL Server instance.
6. Build the solution and run the service or the WinForms app in debug mode.

---

## 19. Maintenance Guide

### Log Maintenance
- Set up a scheduled task to archive or delete log files older than 30 days.

### Database Index Maintenance
Run index rebuilds monthly to ensure query performance:
```sql
ALTER INDEX ALL ON BarcodePrint REBUILD;
ALTER INDEX ALL ON ProcessOrderData REBUILD;
```

---

## 20. Code Quality Review

### SOLID Analysis
- **Single Responsibility**: `DBHelper` is responsible only for database operations. `ExternalBarcodeApiService` handles only API calls.
- **Open/Closed**: The helper classes are open for extension but closed for modification.

### Code Improvement Opportunity (WinForms App)
- **Problem**: The Windows Forms application `Form1.cs` fails to compile because the `repo` variable is undefined on line 182.
- **Resolution**: Define and initialize `repo` or replace the call with database execution:
  ```csharp
  // Suggested fix in Form1.cs:
  DBHelper db = new DBHelper();
  // Insert logic directly using SQL parameters
  ```
