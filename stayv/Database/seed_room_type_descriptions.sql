-- Seed descriptions for the four standard room types
UPDATE room_types
SET [description] = N'A quiet, comfortable room for solo travelers or couples.
Queen-size bed with crisp cotton linens
Split-type air conditioning and blackout curtains
Private bathroom with hot & cold rain shower
Dedicated work desk and high-speed Wi-Fi'
WHERE LOWER([name]) LIKE '%standard%' OR LOWER([name]) LIKE '%single%';

UPDATE room_types
SET [description] = N'Extra space and natural light, ideal for weekend stays and business trips.
Queen or twin beds with pillow-top mattress
Private balcony overlooking Lahug
43-inch Smart TV, mini-fridge, and coffee station
Private bathroom with hot rain shower and bath amenities'
WHERE LOWER([name]) LIKE '%deluxe%' OR LOWER([name]) LIKE '%double%';

UPDATE room_types
SET [description] = N'Built for families and small groups who want to stay together comfortably.
Two queen beds with extra pillows on request
Spacious seating nook and dining table
Split-type air conditioning and 43-inch Smart TV
En-suite bathroom with hot shower and hair dryer'
WHERE LOWER([name]) LIKE '%family%';

UPDATE room_types
SET [description] = N'Our largest room with a separate living area for extended stays or special occasions.
King-size bed with premium linens
Separate lounge area with sofa and dining table
Private balcony, Smart TV, and espresso/coffee bar
Spacious bathroom with rain shower and bathtub'
WHERE LOWER([name]) LIKE '%suite%';

