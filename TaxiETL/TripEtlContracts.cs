using CsvHelper;
using CsvHelper.Configuration;

namespace TaxiETL;

public sealed record CsvProcessingResult(long UniqueRecords, long DuplicateRecords, long InvalidRecords);

internal sealed record DuplicateCsvRow(
	string PickupDateTime,
	string DropoffDateTime,
	string PassengerCount,
	string TripDistance,
	string StoreAndFwdFlag,
	string PULocationID,
	string DOLocationID,
	string FareAmount,
	string TipAmount);

public interface ITripEtlService
{
	Task<CsvProcessingResult> ProcessInBatchesAsync(
		string csvPath,
		string duplicatesPath,
		int batchSize,
		Func<IReadOnlyList<TaxiTripRecord>, Task> insertBatchAsync);
}

internal interface ICsvTripRecordParser
{
	CsvConfiguration CreateConfiguration();
	void ValidateHeaders(string[] headers);
	bool TryParse(CsvReader csv, out TaxiTripRecord record, out DuplicateCsvRow duplicateRow);
}

internal interface ITripRecordTransformer
{
	void Transform(TaxiTripRecord record);
}

internal interface IDuplicateDetector
{
	bool IsDuplicate(TaxiTripRecord record);
}

internal interface IDuplicateRecordWriter : IAsyncDisposable
{
	void WriteHeader();
	void Write(DuplicateCsvRow row);
}
