using System.Globalization;
using CsvHelper;

namespace TaxiETL;

internal sealed class DuplicateCsvRecordWriter : IDuplicateRecordWriter
{
	private readonly StreamWriter _writer;
	private readonly CsvWriter _csv;

	public DuplicateCsvRecordWriter(string duplicatesPath)
	{
		_writer = new StreamWriter(duplicatesPath);
		_csv = new CsvWriter(_writer, CultureInfo.InvariantCulture);
	}

	public void WriteHeader()
	{
		_csv.WriteField("tpep_pickup_datetime");
		_csv.WriteField("tpep_dropoff_datetime");
		_csv.WriteField("passenger_count");
		_csv.WriteField("trip_distance");
		_csv.WriteField("store_and_fwd_flag");
		_csv.WriteField("PULocationID");
		_csv.WriteField("DOLocationID");
		_csv.WriteField("fare_amount");
		_csv.WriteField("tip_amount");
		_csv.NextRecord();
	}

	public void Write(DuplicateCsvRow row)
	{
		_csv.WriteField(row.PickupDateTime);
		_csv.WriteField(row.DropoffDateTime);
		_csv.WriteField(row.PassengerCount);
		_csv.WriteField(row.TripDistance);
		_csv.WriteField(row.StoreAndFwdFlag);
		_csv.WriteField(row.PULocationID);
		_csv.WriteField(row.DOLocationID);
		_csv.WriteField(row.FareAmount);
		_csv.WriteField(row.TipAmount);
		_csv.NextRecord();
	}

	public async ValueTask DisposeAsync()
	{
		await _csv.DisposeAsync();
		await _writer.DisposeAsync();
	}
}
