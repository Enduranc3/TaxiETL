using System.Data;
using Microsoft.Data.SqlClient;

namespace TaxiETL;

public interface IDatabaseService
{
	Task EnsureDatabaseAndTableAsync();
	Task TruncateTableAsync();
	Task BulkInsertAsync(IReadOnlyList<TaxiTripRecord> records);
	Task<int> GetRowCountAsync();
}

public class DatabaseService(string connectionString) : IDatabaseService
{
	public async Task EnsureDatabaseAndTableAsync()
	{
		var builder = new SqlConnectionStringBuilder(connectionString);
		var dbName = builder.InitialCatalog;
		builder.InitialCatalog = "master";

		await using var masterConn = new SqlConnection(builder.ToString());
		await masterConn.OpenAsync();

		await using var checkCmd = masterConn.CreateCommand();
		checkCmd.CommandText = @"
            IF DB_ID(@dbName) IS NULL
            BEGIN
                DECLARE @sql NVARCHAR(500) = N'CREATE DATABASE ' + QUOTENAME(@dbName);
                EXEC sp_executesql @sql;
            END";
		checkCmd.Parameters.AddWithValue("@dbName", dbName);
		await checkCmd.ExecuteNonQueryAsync();

		await using var conn = new SqlConnection(connectionString);
		await conn.OpenAsync();

		await EnsureMigrationTableAsync(conn);
		await ApplyPendingMigrationsAsync(conn);
	}

	public async Task TruncateTableAsync()
	{
		await using var conn = new SqlConnection(connectionString);
		await conn.OpenAsync();
		await using var cmd = conn.CreateCommand();
		cmd.CommandText = "TRUNCATE TABLE dbo.TaxiTrips";
		await cmd.ExecuteNonQueryAsync();
	}

	public async Task BulkInsertAsync(IReadOnlyList<TaxiTripRecord> records)
	{
		using var table = new DataTable();
		table.Columns.Add("PickupDateTimeUtc", typeof(DateTime));
		table.Columns.Add("DropoffDateTimeUtc", typeof(DateTime));
		table.Columns.Add("PassengerCount", typeof(int)).AllowDBNull = true;
		table.Columns.Add("TripDistance", typeof(decimal));
		table.Columns.Add("StoreAndFwdFlag", typeof(string));
		table.Columns.Add("PULocationID", typeof(int));
		table.Columns.Add("DOLocationID", typeof(int));
		table.Columns.Add("FareAmount", typeof(decimal));
		table.Columns.Add("TipAmount", typeof(decimal));

		foreach (var r in records)
		{
			table.Rows.Add(
				r.PickupDateTime,
				r.DropoffDateTime,
				(object?)r.PassengerCount ?? DBNull.Value,
				r.TripDistance,
				r.StoreAndFwdFlag,
				r.PULocationID,
				r.DOLocationID,
				r.FareAmount,
				r.TipAmount
			);
		}

		await using var conn = new SqlConnection(connectionString);
		await conn.OpenAsync();

		using var bulkCopy = new SqlBulkCopy(conn, SqlBulkCopyOptions.TableLock, null);
		bulkCopy.DestinationTableName = "dbo.TaxiTrips";
		bulkCopy.BatchSize = 10_000;
		bulkCopy.BulkCopyTimeout = 600;

		bulkCopy.ColumnMappings.Add("PickupDateTimeUtc", "PickupDateTimeUtc");
		bulkCopy.ColumnMappings.Add("DropoffDateTimeUtc", "DropoffDateTimeUtc");
		bulkCopy.ColumnMappings.Add("PassengerCount", "PassengerCount");
		bulkCopy.ColumnMappings.Add("TripDistance", "TripDistance");
		bulkCopy.ColumnMappings.Add("StoreAndFwdFlag", "StoreAndFwdFlag");
		bulkCopy.ColumnMappings.Add("PULocationID", "PULocationID");
		bulkCopy.ColumnMappings.Add("DOLocationID", "DOLocationID");
		bulkCopy.ColumnMappings.Add("FareAmount", "FareAmount");
		bulkCopy.ColumnMappings.Add("TipAmount", "TipAmount");

		await bulkCopy.WriteToServerAsync(table);
	}

	public async Task<int> GetRowCountAsync()
	{
		await using var conn = new SqlConnection(connectionString);
		await conn.OpenAsync();
		await using var cmd = conn.CreateCommand();
		cmd.CommandText = "SELECT COUNT(*) FROM dbo.TaxiTrips";
		return (int)(await cmd.ExecuteScalarAsync())!;
	}

	private static async Task EnsureMigrationTableAsync(SqlConnection connection)
	{
		await using var cmd = connection.CreateCommand();
		cmd.CommandText = @"
            IF OBJECT_ID(N'dbo.SchemaMigrations', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.SchemaMigrations
                (
                    MigrationId VARCHAR(100) NOT NULL PRIMARY KEY,
                    AppliedAtUtc DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME()
                );
            END;";
		await cmd.ExecuteNonQueryAsync();
	}

	private static async Task ApplyPendingMigrationsAsync(SqlConnection connection)
	{
		var migrationsDirectory = ResolveMigrationsDirectory();
		var migrationFiles = Directory.GetFiles(migrationsDirectory, "*.sql", SearchOption.TopDirectoryOnly)
			.OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
			.ToArray();

		foreach (var filePath in migrationFiles)
		{
			var migrationId = Path.GetFileNameWithoutExtension(filePath);
			await ApplyMigrationIfNeededAsync(connection, migrationId, filePath);
		}
	}

	private static async Task ApplyMigrationIfNeededAsync(SqlConnection connection, string migrationId,
		string scriptPath)
	{
		await using var existsCmd = connection.CreateCommand();
		existsCmd.CommandText = "SELECT COUNT(*) FROM dbo.SchemaMigrations WHERE MigrationId = @migrationId";
		existsCmd.Parameters.AddWithValue("@migrationId", migrationId);
		var alreadyApplied = (int)(await existsCmd.ExecuteScalarAsync())! > 0;
		if (alreadyApplied)
		{
			return;
		}

		var sql = await File.ReadAllTextAsync(scriptPath);

		await using var tx = (SqlTransaction)await connection.BeginTransactionAsync();

		await using (var migrationCmd = connection.CreateCommand())
		{
			migrationCmd.Transaction = tx;
			migrationCmd.CommandText = sql;
			await migrationCmd.ExecuteNonQueryAsync();
		}

		await using (var markAppliedCmd = connection.CreateCommand())
		{
			markAppliedCmd.Transaction = tx;
			markAppliedCmd.CommandText = @"
                INSERT INTO dbo.SchemaMigrations (MigrationId)
                VALUES (@migrationId);";
			markAppliedCmd.Parameters.AddWithValue("@migrationId", migrationId);
			await markAppliedCmd.ExecuteNonQueryAsync();
		}

		await tx.CommitAsync();
	}

	private static string ResolveMigrationsDirectory()
	{
		var relativeDirectory = Path.Combine("Scripts", "Migrations");
		var fromCurrentDirectory = Path.Combine(Directory.GetCurrentDirectory(), relativeDirectory);
		if (Directory.Exists(fromCurrentDirectory))
		{
			return fromCurrentDirectory;
		}

		var fromBaseDirectory = Path.Combine(AppContext.BaseDirectory, relativeDirectory);
		return Directory.Exists(fromBaseDirectory)
			? fromBaseDirectory
			: throw new DirectoryNotFoundException($"Migrations directory not found: {relativeDirectory}");
	}
}
