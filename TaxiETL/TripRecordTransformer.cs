namespace TaxiETL;

internal sealed class TripRecordTransformer : ITripRecordTransformer
{
	private readonly TimeZoneInfo _easternTimeZone = ResolveEasternTimeZone();

	public void Transform(TaxiTripRecord record)
	{
		record.StoreAndFwdFlag = NormalizeFlag(record.StoreAndFwdFlag);
		record.PickupDateTime = TimeZoneInfo.ConvertTimeToUtc(record.PickupDateTime, _easternTimeZone);
		record.DropoffDateTime = TimeZoneInfo.ConvertTimeToUtc(record.DropoffDateTime, _easternTimeZone);
	}

	private static string NormalizeFlag(string? value)
	{
		return value?.Trim().ToUpperInvariant() switch
		{
			"N" => "No",
			"Y" => "Yes",
			_ => value?.Trim() ?? string.Empty
		};
	}

	private static TimeZoneInfo ResolveEasternTimeZone()
	{
		string[] possibleIds = ["Eastern Standard Time", "America/New_York"];
		foreach (var id in possibleIds)
		{
			if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var tz))
			{
				return tz;
			}
		}

		throw new TimeZoneNotFoundException("Could not resolve Eastern timezone on this system.");
	}
}
