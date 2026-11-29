-- Seed script for services (SQL Server, database: stayvia)
-- Safe to re-run; preserves exact service_id values for mock reservation_services.

SET IDENTITY_INSERT services ON;

IF NOT EXISTS (SELECT 1 FROM services WHERE service_id = 1)
    INSERT INTO services (service_id, [name], price) VALUES (1, N'Breakfast Buffet', 450.00);
IF NOT EXISTS (SELECT 1 FROM services WHERE service_id = 2)
    INSERT INTO services (service_id, [name], price) VALUES (2, N'Laundry Express', 350.00);
IF NOT EXISTS (SELECT 1 FROM services WHERE service_id = 3)
    INSERT INTO services (service_id, [name], price) VALUES (3, N'Airport Transfer', 1200.00);
IF NOT EXISTS (SELECT 1 FROM services WHERE service_id = 4)
    INSERT INTO services (service_id, [name], price) VALUES (4, N'Signature Spa Massage', 1600.00);

SET IDENTITY_INSERT services OFF;
GO

