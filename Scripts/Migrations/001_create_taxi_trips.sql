IF OBJECT_ID(N'dbo.TaxiTrips', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.TaxiTrips (
        Id                  INT IDENTITY(1,1) NOT NULL,
        PickupDateTimeUtc   DATETIME2(0)      NOT NULL,
        DropoffDateTimeUtc  DATETIME2(0)      NOT NULL,
        PassengerCount      INT                NULL,
        TripDistance         DECIMAL(10,2)     NOT NULL,
        StoreAndFwdFlag     VARCHAR(3)         NOT NULL,
        PULocationID        INT                NOT NULL,
        DOLocationID        INT                NOT NULL,
        FareAmount          DECIMAL(10,2)      NOT NULL,
        TipAmount           DECIMAL(10,2)      NOT NULL,
        TripDurationSeconds AS DATEDIFF(SECOND, PickupDateTimeUtc, DropoffDateTimeUtc) PERSISTED,
        CONSTRAINT CK_TaxiTrips_DropoffAfterPickup CHECK (DropoffDateTimeUtc >= PickupDateTimeUtc),
        CONSTRAINT CK_TaxiTrips_TripDistance_NonNegative CHECK (TripDistance >= 0),
        CONSTRAINT CK_TaxiTrips_FareAmount_NonNegative CHECK (FareAmount >= 0),
        CONSTRAINT CK_TaxiTrips_TipAmount_NonNegative CHECK (TipAmount >= 0),
        CONSTRAINT CK_TaxiTrips_StoreAndFwdFlag_Valid CHECK (StoreAndFwdFlag IN ('Yes', 'No', '')),
        CONSTRAINT PK_TaxiTrips PRIMARY KEY CLUSTERED (Id)
    );
END;

IF NOT EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = N'CK_TaxiTrips_DropoffAfterPickup'
      AND parent_object_id = OBJECT_ID(N'dbo.TaxiTrips')
)
BEGIN
    ALTER TABLE dbo.TaxiTrips
    ADD CONSTRAINT CK_TaxiTrips_DropoffAfterPickup
        CHECK (DropoffDateTimeUtc >= PickupDateTimeUtc);
END;

IF NOT EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = N'CK_TaxiTrips_TripDistance_NonNegative'
      AND parent_object_id = OBJECT_ID(N'dbo.TaxiTrips')
)
BEGIN
    ALTER TABLE dbo.TaxiTrips
    ADD CONSTRAINT CK_TaxiTrips_TripDistance_NonNegative
        CHECK (TripDistance >= 0);
END;

IF NOT EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = N'CK_TaxiTrips_FareAmount_NonNegative'
      AND parent_object_id = OBJECT_ID(N'dbo.TaxiTrips')
)
BEGIN
    ALTER TABLE dbo.TaxiTrips
    ADD CONSTRAINT CK_TaxiTrips_FareAmount_NonNegative
        CHECK (FareAmount >= 0);
END;

IF NOT EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = N'CK_TaxiTrips_TipAmount_NonNegative'
      AND parent_object_id = OBJECT_ID(N'dbo.TaxiTrips')
)
BEGIN
    ALTER TABLE dbo.TaxiTrips
    ADD CONSTRAINT CK_TaxiTrips_TipAmount_NonNegative
        CHECK (TipAmount >= 0);
END;

IF NOT EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = N'CK_TaxiTrips_StoreAndFwdFlag_Valid'
      AND parent_object_id = OBJECT_ID(N'dbo.TaxiTrips')
)
BEGIN
    ALTER TABLE dbo.TaxiTrips
    ADD CONSTRAINT CK_TaxiTrips_StoreAndFwdFlag_Valid
        CHECK (StoreAndFwdFlag IN ('Yes', 'No', ''));
END;

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_TaxiTrips_PULocationID'
      AND object_id = OBJECT_ID(N'dbo.TaxiTrips')
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_TaxiTrips_PULocationID
        ON dbo.TaxiTrips (PULocationID)
        INCLUDE (TipAmount);
END;

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_TaxiTrips_TripDistance'
      AND object_id = OBJECT_ID(N'dbo.TaxiTrips')
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_TaxiTrips_TripDistance
        ON dbo.TaxiTrips (TripDistance DESC);
END;

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_TaxiTrips_TripDuration'
      AND object_id = OBJECT_ID(N'dbo.TaxiTrips')
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_TaxiTrips_TripDuration
        ON dbo.TaxiTrips (TripDurationSeconds DESC);
END;
