# TaxiETL

A C# console application that extracts taxi trip data from a CSV file, transforms it (cleaning, deduplication, timezone conversion), and loads it into Microsoft SQL Server via efficient bulk insertion.

## Getting Started

### Prerequisites

- [.NET 10.0 SDK](https://dotnet.microsoft.com/download)
- Microsoft SQL Server instance (local or remote)

### Run

```bash
dotnet restore
dotnet run
```

By default, the app looks for `sample-cab-data.csv` in the working directory and connects to the local SQL Server with Windows Authentication. Both can be overridden via CLI arguments:

```bash
dotnet run -- "C:\data\trips.csv" "Server=myserver;Database=TaxiETL;User Id=sa;Password=***;TrustServerCertificate=True;"
```

Show CLI help:

```bash
dotnet run -- --help
```

The application will:

1. Parse and validate the CSV.
2. Clean text fields, convert flags, remove duplicates.
3. Create the `TaxiETL` database and `TaxiTrips` table if they don't exist.
4. Truncate the table and bulk-insert processed records in fixed-size batches.
5. Report the final row count.

---

## Deliverables

### Row count after import

| Metric             | Count      |
|--------------------|------------|
| Total rows in CSV  | 30,000     |
| Duplicates removed | 111        |
| **Rows in table**  | **29,889** |

### SQL scripts

Schema setup is managed through SQL file-based migrations:

- all `Scripts/Migrations/*.sql` files are applied in filename order.
- each migration is tracked in `dbo.SchemaMigrations` to avoid re-applying the same migration.

For review/demo, run query checks from:

- [`Scripts/RunValidationQueries.sql`](Scripts/RunValidationQueries.sql)

---

## How Each Objective Is Addressed

### 1 — Column selection

Only the 9 required columns are extracted from the 18-column CSV. The parser reads fields by explicit header names and ignores all non-required columns.

### 2 — Database setup

The application creates the `TaxiETL` database on the fly if it doesn't exist (using `DB_ID()` check + `QUOTENAME` for safe DDL). No manual setup is required — just point it at a SQL Server instance.
Schema objects are then applied from versioned SQL migration files, which keeps SQL out of C# code and makes changes auditable.

### 3 — Data types

| Column              | SQL Type              | Rationale                                                             |
|---------------------|-----------------------|-----------------------------------------------------------------------|
| PickupDateTimeUtc   | `DATETIME2(0)`        | Second precision matches the source data; 6 bytes vs 8 for `DATETIME` |
| DropoffDateTimeUtc  | `DATETIME2(0)`        | Same as above                                                         |
| PassengerCount      | `INT NULL`            | Nullable because 49 rows in the dataset have empty values             |
| TripDistance        | `DECIMAL(10,2)`       | Exact numeric; avoids floating-point rounding on distance             |
| StoreAndFwdFlag     | `VARCHAR(3)`          | Stores "Yes" (3 chars) or "No" (2 chars) after conversion             |
| PULocationID        | `INT`                 | Integer location code                                                 |
| DOLocationID        | `INT`                 | Integer location code                                                 |
| FareAmount          | `DECIMAL(10,2)`       | Exact numeric for monetary values                                     |
| TipAmount           | `DECIMAL(10,2)`       | Exact numeric for monetary values                                     |
| TripDurationSeconds | Computed, `PERSISTED` | `DATEDIFF(SECOND, Pickup, Dropoff)` -- materialized for index support |

### 4 — Query optimization

Each expected query pattern has a dedicated index:

| Query                                          | Index                                                | Why it helps                                                                                                                           |
|------------------------------------------------|------------------------------------------------------|----------------------------------------------------------------------------------------------------------------------------------------|
| Highest average `tip_amount` by `PULocationID` | `IX_PULocationID (PULocationID) INCLUDE (TipAmount)` | Covering index: the engine can compute `AVG(TipAmount) GROUP BY PULocationID` entirely from the index without touching the base table. |
| Top 100 by `trip_distance`                     | `IX_TripDistance (TripDistance DESC)`                | Descending key lets `SELECT TOP 100 ... ORDER BY TripDistance DESC` scan at most 100 index entries.                                    |
| Top 100 by time spent traveling                | `IX_TripDuration (TripDurationSeconds DESC)`         | Same pattern, but on the persisted computed column so the engine doesn't re-evaluate `DATEDIFF` per row.                               |
| Searches filtered by `PULocationID`            | `IX_PULocationID`                                    | Already covered by the first index -- a seek on `PULocationID` satisfies equality/range predicates.                                    |

### 5 — Efficient bulk insertion

Records are inserted via `SqlBulkCopy` (the .NET wrapper over the TDS bulk-insert protocol). It bypasses row-by-row `INSERT` overhead entirely. The app streams the CSV and inserts in 10,000-row batches, which keeps memory usage stable even as file size grows.

### 6 — Deduplication

Duplicate detection key: `(tpep_pickup_datetime, tpep_dropoff_datetime, passenger_count)`.

The first occurrence is kept; all subsequent matches are written to `duplicates.csv` in the project directory as they are encountered. Duplicates are written using the original CSV values (trimmed, but not UTC-converted) so the file can be audited directly against the source input. An in-memory `HashSet<(DateTime, DateTime, int?)>` tracks seen keys in a single pass, so the CSV is read only once.

Result: **111 duplicates removed**, **29,889 unique records inserted**.

### 7 — Flag normalization

`store_and_fwd_flag` values are normalized case-insensitively:

- `"N"` / `"n"` &rarr; `"No"`
- `"Y"` / `"y"` &rarr; `"Yes"`
- Empty/other values are preserved as-is (49 rows in the dataset have blank flags).

### 8 — Whitespace trimming

CsvHelper is configured with `TrimOptions.Trim`, which strips leading and trailing whitespace from every field *before* type conversion. This covers all text-based fields automatically.

### 9 — Scaling to a 10 GB file

For a 10 GB input file, I would implement staging table + SQL-side dedup. An in-memory `HashSet` for deduplication won't fit at 10 GB scale. Instead, bulk-insert everything into a staging table first, then run a single `DELETE` using `ROW_NUMBER() OVER (PARTITION BY Pickup, Dropoff, PassengerCount ORDER BY Id)` to remove duplicates, and export them to `duplicates.csv` via `SqlDataReader` before dropping the staging data.

### 10 — Timezone conversion (EST &rarr; UTC)

All `tpep_pickup_datetime` and `tpep_dropoff_datetime` values are converted from Eastern Time to UTC before insertion. The conversion uses `TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time")` on Windows, which automatically handles EST/EDT transitions (the January 2020 data falls in EST, UTC-5). Datetimes are stored in the `PickupDateTimeUtc` / `DropoffDateTimeUtc` columns to make the timezone explicit.

---

## Project Structure

```text
TaxiETL/
  Program.cs                   -- Entry point; orchestrates the ETL pipeline
  TaxiTripRecord.cs            -- Data model
  TripEtlContracts.cs          -- ETL contracts and pipeline result models
  TripEtlService.cs            -- ETL orchestration
  CsvTripRecordParser.cs       -- CSV parser + input validation
  TripRecordTransformer.cs     -- business transformations (flag + UTC)
  DuplicateDetector.cs         -- duplicate key tracking
  DuplicateCsvRecordWriter.cs  -- duplicates.csv writer
  DatabaseService.cs           -- IDatabaseService + migrations + SqlBulkCopy + row count
  TaxiETL.csproj               -- Project file (.NET 10, CsvHelper, Microsoft.Data.SqlClient)
  Scripts/
    RunValidationQueries.sql    -- Demo query checks
    Migrations/
      001_create_taxi_trips.sql -- Versioned schema migration applied by app
  sample-cab-data.csv           -- Input data
  duplicates.csv                -- Generated: removed duplicate records
  README.md
```

## Assumptions

1. The CSV uses US date format (`MM/dd/yyyy hh:mm:ss tt`), parsed with `CultureInfo.InvariantCulture`.
2. Deduplication uses the original (pre-UTC-conversion) datetime values, since the dedup key should reflect source-level identity.
3. The table is truncated before each run, making the import idempotent. Running the tool twice produces the same result.
4. `PassengerCount` is nullable to gracefully handle the 49 rows where the value is missing.
5. `DATETIME2(0)` is chosen over `DATETIME` for its higher date range, smaller storage (6 bytes vs. 8), and because the source has second-level precision only.
6. Records with blank `store_and_fwd_flag` are not rejected — the field is stored as an empty string. In a production setting I would clarify with the data owner whether these should default to `"No"` or be flagged for review.
7. The data originates from an untrusted source. Safety is ensured via: `SqlBulkCopy` (no SQL string concatenation), parameterized DDL queries, `QUOTENAME` for dynamic object names, and type-safe parsing which rejects malformed values at read time.
8. Integrity is enforced at the database layer with `CHECK` constraints (`Dropoff >= Pickup`, non-negative distance/fare/tip, and allowed `StoreAndFwdFlag` values).

## Dependencies

| Package                                                         | Version | Purpose                                   |
|-----------------------------------------------------------------|---------|-------------------------------------------|
| [CsvHelper](https://joshclose.github.io/CsvHelper/)             | 33.1.0  | Fast, configurable CSV parsing            |
| [Microsoft.Data.SqlClient](https://github.com/dotnet/SqlClient) | 6.1.4   | SQL Server connectivity and `SqlBulkCopy` |
