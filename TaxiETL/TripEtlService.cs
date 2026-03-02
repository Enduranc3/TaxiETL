using CsvHelper;

namespace TaxiETL;

internal sealed class TripEtlService(
	ICsvTripRecordParser parser,
	ITripRecordTransformer transformer,
	IDuplicateDetector duplicateDetector) : ITripEtlService
{
	public async Task<CsvProcessingResult> ProcessInBatchesAsync(
		string csvPath,
		string duplicatesPath,
		int batchSize,
		Func<IReadOnlyList<TaxiTripRecord>, Task> insertBatchAsync)
	{
		if (batchSize <= 0)
		{
			throw new ArgumentOutOfRangeException(nameof(batchSize), "Batch size must be greater than zero.");
		}

		var batch = new List<TaxiTripRecord>(batchSize);
		long uniqueRecords = 0;
		long duplicateRecords = 0;
		long invalidRecords = 0;

		using var reader = new StreamReader(csvPath);
		using var csv = new CsvReader(reader, parser.CreateConfiguration());
		await using var duplicateWriter = new DuplicateCsvRecordWriter(duplicatesPath);
		duplicateWriter.WriteHeader();

		if (!await csv.ReadAsync() || !csv.ReadHeader())
		{
			return new CsvProcessingResult(0, 0, 0);
		}

		parser.ValidateHeaders(csv.HeaderRecord ?? []);

		while (await csv.ReadAsync())
		{
			if (!parser.TryParse(csv, out var record, out var duplicateRow) ||
			    record.DropoffDateTime < record.PickupDateTime)
			{
				invalidRecords++;
				continue;
			}

			if (duplicateDetector.IsDuplicate(record))
			{
				duplicateRecords++;
				duplicateWriter.Write(duplicateRow);
				continue;
			}

			transformer.Transform(record);
			batch.Add(record);
			uniqueRecords++;

			if (batch.Count < batchSize)
			{
				continue;
			}

			await insertBatchAsync(batch);
			batch.Clear();
		}

		if (batch.Count > 0)
		{
			await insertBatchAsync(batch);
		}

		return new CsvProcessingResult(uniqueRecords, duplicateRecords, invalidRecords);
	}
}
