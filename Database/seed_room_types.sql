-- Seed room_types matching UiMock IDs 1-4 (safe to re-run)
SET IDENTITY_INSERT room_types ON;

IF NOT EXISTS (SELECT 1 FROM room_types WHERE room_type_id = 1)
    INSERT INTO room_types (room_type_id, [name], base_week_day_rate, base_week_end_rate, max_occupancy)
    VALUES (1, N'Standard Single', 1800.00, 2200.00, 1);

IF NOT EXISTS (SELECT 1 FROM room_types WHERE room_type_id = 2)
    INSERT INTO room_types (room_type_id, [name], base_week_day_rate, base_week_end_rate, max_occupancy)
    VALUES (2, N'Double Classic', 2600.00, 3100.00, 2);

IF NOT EXISTS (SELECT 1 FROM room_types WHERE room_type_id = 3)
    INSERT INTO room_types (room_type_id, [name], base_week_day_rate, base_week_end_rate, max_occupancy)
    VALUES (3, N'Deluxe Queen', 3500.00, 4200.00, 3);

IF NOT EXISTS (SELECT 1 FROM room_types WHERE room_type_id = 4)
    INSERT INTO room_types (room_type_id, [name], base_week_day_rate, base_week_end_rate, max_occupancy)
    VALUES (4, N'Executive Suite', 5800.00, 6900.00, 4);

SET IDENTITY_INSERT room_types OFF;

