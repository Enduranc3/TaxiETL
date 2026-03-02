namespace TaxiETL;

internal sealed class DuplicateDetector : IDuplicateDetector
{
	private readonly HashSet<(DateTime Pickup, DateTime Dropoff, int? Passengers)> _seen = [];

	public bool IsDuplicate(TaxiTripRecord record)
	{
		var key = (record.PickupDateTime, record.DropoffDateTime, record.PassengerCount);
		return !_seen.Add(key);
	}
}
