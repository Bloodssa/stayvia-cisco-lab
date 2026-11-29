-- Seed script for rooms (SQL Server, database: stayvia)
-- Safe to re-run; preserves exact room_id values for mock reservations.

IF EXISTS (SELECT 1 FROM room_types)
BEGIN
    SET IDENTITY_INSERT rooms ON;

    IF NOT EXISTS (SELECT 1 FROM rooms WHERE room_id = 1)
        INSERT INTO rooms (room_id, room_type_id, room_number, floor_number, [status]) VALUES (1, 1, '101', 1, 'Vacant');
    IF NOT EXISTS (SELECT 1 FROM rooms WHERE room_id = 2)
        INSERT INTO rooms (room_id, room_type_id, room_number, floor_number, [status]) VALUES (2, 1, '102', 1, 'Occupied');
    IF NOT EXISTS (SELECT 1 FROM rooms WHERE room_id = 3)
        INSERT INTO rooms (room_id, room_type_id, room_number, floor_number, [status]) VALUES (3, 2, '103', 1, 'Vacant');
    IF NOT EXISTS (SELECT 1 FROM rooms WHERE room_id = 4)
        INSERT INTO rooms (room_id, room_type_id, room_number, floor_number, [status]) VALUES (4, 2, '104', 1, 'Maintenance');
    IF NOT EXISTS (SELECT 1 FROM rooms WHERE room_id = 5)
        INSERT INTO rooms (room_id, room_type_id, room_number, floor_number, [status]) VALUES (5, 2, '201', 2, 'Occupied');
    IF NOT EXISTS (SELECT 1 FROM rooms WHERE room_id = 6)
        INSERT INTO rooms (room_id, room_type_id, room_number, floor_number, [status]) VALUES (6, 2, '202', 2, 'Vacant');
    IF NOT EXISTS (SELECT 1 FROM rooms WHERE room_id = 7)
        INSERT INTO rooms (room_id, room_type_id, room_number, floor_number, [status]) VALUES (7, 3, '203', 2, 'Occupied');
    IF NOT EXISTS (SELECT 1 FROM rooms WHERE room_id = 8)
        INSERT INTO rooms (room_id, room_type_id, room_number, floor_number, [status]) VALUES (8, 3, '204', 2, 'Vacant');
    IF NOT EXISTS (SELECT 1 FROM rooms WHERE room_id = 9)
        INSERT INTO rooms (room_id, room_type_id, room_number, floor_number, [status]) VALUES (9, 3, '301', 3, 'Occupied');
    IF NOT EXISTS (SELECT 1 FROM rooms WHERE room_id = 10)
        INSERT INTO rooms (room_id, room_type_id, room_number, floor_number, [status]) VALUES (10, 3, '302', 3, 'Vacant');
    IF NOT EXISTS (SELECT 1 FROM rooms WHERE room_id = 11)
        INSERT INTO rooms (room_id, room_type_id, room_number, floor_number, [status]) VALUES (11, 4, '303', 3, 'Occupied');
    IF NOT EXISTS (SELECT 1 FROM rooms WHERE room_id = 12)
        INSERT INTO rooms (room_id, room_type_id, room_number, floor_number, [status]) VALUES (12, 4, '304', 3, 'Maintenance');

    SET IDENTITY_INSERT rooms OFF;
END
GO

