-- Seed script for seasonal_rates (SQL Server, database: stayvia)
-- Safe to re-run; preserves exact seasonal_rate_id values.

IF EXISTS (SELECT 1 FROM room_types)
BEGIN
    SET IDENTITY_INSERT seasonal_rates ON;

    IF NOT EXISTS (SELECT 1 FROM seasonal_rates WHERE seasonal_rate_id = 1)
        INSERT INTO seasonal_rates (seasonal_rate_id, room_type_id, [name], start_date, end_date, rate_multiplier)
        VALUES (1, 3, N'Holiday Peak Season', '2026-11-25', '2027-01-04', 1.25);

    IF NOT EXISTS (SELECT 1 FROM seasonal_rates WHERE seasonal_rate_id = 2)
        INSERT INTO seasonal_rates (seasonal_rate_id, room_type_id, [name], start_date, end_date, rate_multiplier)
        VALUES (2, 4, N'Summer Getaway', '2027-01-14', '2027-02-28', 1.20);

    SET IDENTITY_INSERT seasonal_rates OFF;
END
GO

