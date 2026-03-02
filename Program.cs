using System.Diagnostics;
using TaxiETL;

var stopwatch = Stopwatch.StartNew();

if (args.Any(a => string.Equals(a, "--help", StringComparison.OrdinalIgnoreCase) ||
                  string.Equals(a, "-h", StringComparison.OrdinalIgnoreCase)))
{
	Console.WriteLine("Usage:");
	Console.WriteLine("  dotnet run -- [csvPath] [connectionString]");
	Console.WriteLine();
	Console.WriteLine("Defaults:");
	Console.WriteLine("  csvPath: sample-cab-data.csv");
	Console.WriteLine(
		"  connectionString: Server=.;Database=TaxiETL;Trusted_Connection=True;TrustServerCertificate=True;");
	return 0;
}

var csvPath = args.Length > 0 ? args[0] : "sample-cab-data.csv";
var connectionString = args.Length > 1
	? args[1]
	: "Server=.;Database=TaxiETL;Trusted_Connection=True;TrustServerCertificate=True;";

Console.WriteLine("TaxiETL - CSV to SQL Server Import Tool");
Console.WriteLine(new string('-', 45));
Console.WriteLine($"Input: {Path.GetFullPath(csvPath)}");

if (!File.Exists(csvPath))
{
	Console.Error.WriteLine($"Error: CSV file not found: {csvPath}");
	return 1;
}

try
{
	var duplicatesDir = Path.GetDirectoryName(Path.GetFullPath(csvPath)) ?? ".";
	var duplicatesPath = Path.Combine(duplicatesDir, "duplicates.csv");
	var dbService = new DatabaseService(connectionString);
	var etlService = new TripEtlService(
		new CsvTripRecordParser(),
		new TripRecordTransformer(),
		new DuplicateDetector());

	Console.WriteLine("\n[1/3] Preparing database...");
	await dbService.EnsureDatabaseAndTableAsync();
	await dbService.TruncateTableAsync();
	Console.WriteLine("      Database and table ready.");

	Console.WriteLine("\n[2/3] Reading, processing, and inserting CSV in batches...");
	const int batchSize = 10_000;
	var result = await etlService.ProcessInBatchesAsync(
		csvPath,
		duplicatesPath,
		batchSize,
		records => dbService.BulkInsertAsync(records));
	Console.WriteLine($"      Unique records:     {result.UniqueRecords:N0}");
	Console.WriteLine($"      Duplicates removed: {result.DuplicateRecords:N0}");
	Console.WriteLine($"      Invalid rows skipped: {result.InvalidRecords:N0}");
	Console.WriteLine($"      Duplicates file:    {duplicatesPath}");

	Console.WriteLine("\n[3/3] Validating result...");
	var rowCount = await dbService.GetRowCountAsync();

	stopwatch.Stop();
	Console.WriteLine($"\nDone! Rows in table: {rowCount:N0} | Time: {stopwatch.Elapsed.TotalSeconds:F1}s");
	return 0;
}
catch (Exception ex)
{
	stopwatch.Stop();
	Console.Error.WriteLine($"\nETL failed after {stopwatch.Elapsed.TotalSeconds:F1}s: {ex.Message}");
	return 1;
}
