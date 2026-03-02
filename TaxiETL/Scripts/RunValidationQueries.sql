/*
    TaxiETL - Validation Queries

    Run this after import to demonstrate the table supports all
    required query patterns from the assessment.
*/

USE TaxiETL;
GO

-- Row count after ETL run (deliverable metric).
SELECT COUNT(*) AS TotalRows
FROM dbo.TaxiTrips;
GO

-- 1) PULocationID with the highest average tip_amount.
SELECT TOP (1)
    PULocationID,
    AVG(TipAmount) AS AvgTipAmount
FROM dbo.TaxiTrips
GROUP BY PULocationID
ORDER BY AvgTipAmount DESC;
GO

-- 2) Top 100 longest fares by trip_distance.
SELECT TOP (100)
    Id,
    PickupDateTimeUtc,
    DropoffDateTimeUtc,
    PassengerCount,
    TripDistance,
    StoreAndFwdFlag,
    PULocationID,
    DOLocationID,
    FareAmount,
    TipAmount,
    TripDurationSeconds
FROM dbo.TaxiTrips
ORDER BY TripDistance DESC;
GO

-- 3) Top 100 longest fares by time spent traveling.
SELECT TOP (100)
    Id,
    PickupDateTimeUtc,
    DropoffDateTimeUtc,
    PassengerCount,
    TripDistance,
    StoreAndFwdFlag,
    PULocationID,
    DOLocationID,
    FareAmount,
    TipAmount,
    TripDurationSeconds
FROM dbo.TaxiTrips
ORDER BY TripDurationSeconds DESC;
GO

-- 4) Example search where condition includes PULocationID.
-- Replace 238 with any target pickup location.
DECLARE @TargetPULocationID INT = 238;

SELECT
    Id,
    PickupDateTimeUtc,
    DropoffDateTimeUtc,
    PassengerCount,
    TripDistance,
    StoreAndFwdFlag,
    PULocationID,
    DOLocationID,
    FareAmount,
    TipAmount,
    TripDurationSeconds
FROM dbo.TaxiTrips
WHERE PULocationID = @TargetPULocationID
ORDER BY PickupDateTimeUtc DESC;
GO
