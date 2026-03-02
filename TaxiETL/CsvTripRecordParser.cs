using System.Globalization;
using CsvHelper;
using CsvHelper.Configuration;

namespace TaxiETL;

internal sealed class CsvTripRecordParser : ICsvTripRecordParser
{
	private static readonly string[] RequiredHeaders =
	[
		"tpep_pickup_datetime",
		"tpep_dropoff_datetime",
		"passenger_count",
		"trip_distance",
		"store_and_fwd_flag",
		"PULocationID",
		"DOLocationID",
		"fare_amount",
		"tip_amount"
	];

	private static readonly string[] DateFormats =
	[
		"M/d/yyyy h:mm:ss tt",
		"MM/dd/yyyy hh:mm:ss tt",
		"M/d/yyyy H:mm:ss",
		"MM/dd/yyyy HH:mm:ss"
	];

	public CsvConfiguration CreateConfiguration()
	{
		return new CsvConfiguration(CultureInfo.InvariantCulture)
		{
			HasHeaderRecord = true,
			TrimOptions = TrimOptions.Trim,
			DetectColumnCountChanges = false,
			MissingFieldFound = null,
			HeaderValidated = null,
			BadDataFound = args =>
				Console.Error.WriteLine($"  Warning: Bad data at row {args.Context.Parser?.Row}: {args.RawRecord}")
		};
	}

	public void ValidateHeaders(string[] headers)
	{
		var available = new HashSet<string>(headers, StringComparer.OrdinalIgnoreCase);
		var missing = RequiredHeaders.Where(h => !available.Contains(h)).ToArray();

		if (missing.Length > 0)
		{
			throw new InvalidDataException($"Missing required CSV headers: {string.Join(", ", missing)}");
		}
	}

	public bool TryParse(CsvReader csv, out TaxiTripRecord record, out DuplicateCsvRow duplicateRow)
	{
		record = new TaxiTripRecord();
		duplicateRow = new DuplicateCsvRow(string.Empty, string.Empty, string.Empty, string.Empty, string.Empty,
			string.Empty, string.Empty, string.Empty, string.Empty);

		var pickupRaw = csv.GetField("tpep_pickup_datetime")?.Trim() ?? string.Empty;
		var dropoffRaw = csv.GetField("tpep_dropoff_datetime")?.Trim() ?? string.Empty;
		var passengerRaw = csv.GetField("passenger_count")?.Trim() ?? string.Empty;
		var tripDistanceRaw = csv.GetField("trip_distance")?.Trim() ?? string.Empty;
		var storeAndFwdRaw = csv.GetField("store_and_fwd_flag")?.Trim() ?? string.Empty;
		var puLocationRaw = csv.GetField("PULocationID")?.Trim() ?? string.Empty;
		var doLocationRaw = csv.GetField("DOLocationID")?.Trim() ?? string.Empty;
		var fareAmountRaw = csv.GetField("fare_amount")?.Trim() ?? string.Empty;
		var tipAmountRaw = csv.GetField("tip_amount")?.Trim() ?? string.Empty;

		if (!DateTime.TryParseExact(pickupRaw, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None,
			    out var pickup))
		{
			return false;
		}

		if (!DateTime.TryParseExact(dropoffRaw, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None,
			    out var dropoff))
		{
			return false;
		}

		int? passengerCount = null;
		if (!string.IsNullOrWhiteSpace(passengerRaw))
		{
			if (!int.TryParse(passengerRaw, NumberStyles.Integer, CultureInfo.InvariantCulture,
				    out var parsedPassengerCount))
			{
				return false;
			}

			passengerCount = parsedPassengerCount;
		}

		if (!decimal.TryParse(tripDistanceRaw, NumberStyles.Number, CultureInfo.InvariantCulture, out var tripDistance))
		{
			return false;
		}

		if (!int.TryParse(puLocationRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var puLocationId))
		{
			return false;
		}

		if (!int.TryParse(doLocationRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var doLocationId))
		{
			return false;
		}

		if (!decimal.TryParse(fareAmountRaw, NumberStyles.Number, CultureInfo.InvariantCulture, out var fareAmount))
		{
			return false;
		}

		if (!decimal.TryParse(tipAmountRaw, NumberStyles.Number, CultureInfo.InvariantCulture, out var tipAmount))
		{
			return false;
		}

		if (tripDistance < 0 || fareAmount < 0 || tipAmount < 0)
		{
			return false;
		}

		record = new TaxiTripRecord
		{
			PickupDateTime = pickup,
			DropoffDateTime = dropoff,
			PassengerCount = passengerCount,
			TripDistance = tripDistance,
			StoreAndFwdFlag = storeAndFwdRaw,
			PULocationID = puLocationId,
			DOLocationID = doLocationId,
			FareAmount = fareAmount,
			TipAmount = tipAmount
		};

		duplicateRow = new DuplicateCsvRow(
			pickupRaw,
			dropoffRaw,
			passengerRaw,
			tripDistanceRaw,
			storeAndFwdRaw,
			puLocationRaw,
			doLocationRaw,
			fareAmountRaw,
			tipAmountRaw);

		return true;
	}
}
