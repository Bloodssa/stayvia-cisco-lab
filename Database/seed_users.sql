-- Seed script for users (SQL Server, database: stayvia)
-- Safe to re-run; preserves exact user_id values for mock reservations/payments.

SET IDENTITY_INSERT users ON;

IF NOT EXISTS (SELECT 1 FROM users WHERE user_id = 1)
    INSERT INTO users (user_id, full_name, username, email, [password], [role], contact_number, [address], google_id)
    VALUES (1, N'Mateo Reyes', N'mreyes', N'mateo.reyes@stayvia.ph', 'SEED_LOCKED', 'Admin', '0917-555-0101', N'Makati City, Metro Manila', NULL);

IF NOT EXISTS (SELECT 1 FROM users WHERE user_id = 2)
    INSERT INTO users (user_id, full_name, username, email, [password], [role], contact_number, [address], google_id)
    VALUES (2, N'Clarissa Mendoza', N'cmendoza', N'clarissa.mendoza@stayvia.ph', 'SEED_LOCKED', 'FrontDesk', '0917-555-0102', N'Pasig City, Metro Manila', NULL);

IF NOT EXISTS (SELECT 1 FROM users WHERE user_id = 3)
    INSERT INTO users (user_id, full_name, username, email, [password], [role], contact_number, [address], google_id)
    VALUES (3, N'Paolo Villanueva', N'pvillanueva', N'paolo.villanueva@stayvia.ph', 'SEED_LOCKED', 'FrontDesk', '0917-555-0103', N'Quezon City, Metro Manila', NULL);

IF NOT EXISTS (SELECT 1 FROM users WHERE user_id = 4)
    INSERT INTO users (user_id, full_name, username, email, [password], [role], contact_number, [address], google_id)
    VALUES (4, N'Camille Santos', N'csantos', N'camille.santos@gmail.com', 'SEED_LOCKED', 'Guest', '0918-412-8831', N'14 Mabini St, San Juan, Metro Manila', NULL);

IF NOT EXISTS (SELECT 1 FROM users WHERE user_id = 5)
    INSERT INTO users (user_id, full_name, username, email, [password], [role], contact_number, [address], google_id)
    VALUES (5, N'Rafael Cruz', N'rcruz', N'rafael.cruz@yahoo.com', 'SEED_LOCKED', 'Guest', '0919-203-4410', N'88 Session Rd, Baguio City', NULL);

IF NOT EXISTS (SELECT 1 FROM users WHERE user_id = 6)
    INSERT INTO users (user_id, full_name, username, email, [password], [role], contact_number, [address], google_id)
    VALUES (6, N'Beatriz Aquino', N'baquino', N'beatriz.aquino@gmail.com', 'SEED_LOCKED', 'Guest', '0920-874-1129', N'22 Ayala Ave, Makati City', NULL);

IF NOT EXISTS (SELECT 1 FROM users WHERE user_id = 7)
    INSERT INTO users (user_id, full_name, username, email, [password], [role], contact_number, [address], google_id)
    VALUES (7, N'Lorenzo Bautista', N'lbautista', N'lorenzo.bautista@gmail.com', 'SEED_LOCKED', 'Guest', '0917-631-9045', N'5 Mango Ave, Cebu City', NULL);

IF NOT EXISTS (SELECT 1 FROM users WHERE user_id = 8)
    INSERT INTO users (user_id, full_name, username, email, [password], [role], contact_number, [address], google_id)
    VALUES (8, N'Isabel Navarro', N'inavarro', N'isabel.navarro@outlook.com', 'SEED_LOCKED', 'Guest', '0927-332-7741', N'41 Rizal Blvd, Dumaguete City', NULL);

IF NOT EXISTS (SELECT 1 FROM users WHERE user_id = 9)
    INSERT INTO users (user_id, full_name, username, email, [password], [role], contact_number, [address], google_id)
    VALUES (9, N'Gabriel Torres', N'gtorres', N'gabriel.torres@gmail.com', 'SEED_LOCKED', 'Guest', '0915-990-1284', N'19 Bonifacio St, Davao City', NULL);

IF NOT EXISTS (SELECT 1 FROM users WHERE user_id = 10)
    INSERT INTO users (user_id, full_name, username, email, [password], [role], contact_number, [address], google_id)
    VALUES (10, N'Sofia Mercado', N'smercado', N'sofia.mercado@gmail.com', 'SEED_LOCKED', 'Guest', '0916-745-3302', N'7 Burgos St, Iloilo City', NULL);

SET IDENTITY_INSERT users OFF;
GO

