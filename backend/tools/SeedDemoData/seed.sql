-- Fake demo data for the flatholmgulls_test database, used only to populate the public
-- pages (home, /tracking, /bird/:ring, /statistics, /news) for a local demo recording.
-- Safe to re-run: every INSERT is guarded so it only fires if the row doesn't already exist.

INSERT INTO `birdbto` (`MetalRing`, `Sex`, `Specie`, `Alive`, `Age`, `ColourRingCode`, `ColourRingColour`, `ColourRingPosition`, `Longitude`, `Latitude`, `GridRef`, `PlaceName`, `Ts`, `PublicId`)
SELECT * FROM (SELECT
  'GJ1001' AS MetalRing, 'Female' AS Sex, 'Lesser Black-backed Gull' AS Specie, 1 AS Alive, 'Adult' AS Age,
  'J64' AS ColourRingCode, 'White' AS ColourRingColour, 'Left' AS ColourRingPosition,
  -3.1290 AS Longitude, 51.3820 AS Latitude, 'ST 216 651' AS GridRef, 'Flat Holm' AS PlaceName,
  '2013-06-02' AS Ts, SUBSTRING(SHA2(UUID(), 256), 1, 16) AS PublicId
) AS tmp WHERE NOT EXISTS (SELECT 1 FROM `birdbto` WHERE `MetalRing` = 'GJ1001');

INSERT INTO `birdbto` (`MetalRing`, `Sex`, `Specie`, `Alive`, `Age`, `ColourRingCode`, `ColourRingColour`, `ColourRingPosition`, `Longitude`, `Latitude`, `GridRef`, `PlaceName`, `Ts`, `PublicId`)
SELECT * FROM (SELECT
  'GJ1002', 'Male', 'Herring Gull', 1, 'Adult',
  'K12', 'Yellow', 'Right',
  -3.1290, 51.3820, 'ST 216 651', 'Flat Holm',
  '2015-06-10', SUBSTRING(SHA2(UUID(), 256), 1, 16)
) AS tmp WHERE NOT EXISTS (SELECT 1 FROM `birdbto` WHERE `MetalRing` = 'GJ1002');

INSERT INTO `birdbto` (`MetalRing`, `Sex`, `Specie`, `Alive`, `Age`, `ColourRingCode`, `ColourRingColour`, `ColourRingPosition`, `Longitude`, `Latitude`, `GridRef`, `PlaceName`, `Ts`, `PublicId`)
SELECT * FROM (SELECT
  'GJ1003', 'Unknown', 'Lesser Black-backed Gull', 1, 'Adult',
  'L45', 'Orange', 'Left',
  -3.1290, 51.3820, 'ST 216 651', 'Flat Holm',
  '2018-06-05', SUBSTRING(SHA2(UUID(), 256), 1, 16)
) AS tmp WHERE NOT EXISTS (SELECT 1 FROM `birdbto` WHERE `MetalRing` = 'GJ1003');

INSERT INTO `birdbto` (`MetalRing`, `Sex`, `Specie`, `Alive`, `Age`, `ColourRingCode`, `ColourRingColour`, `ColourRingPosition`, `Longitude`, `Latitude`, `GridRef`, `PlaceName`, `Ts`, `PublicId`)
SELECT * FROM (SELECT
  'GJ1004', 'Female', 'Herring Gull', 1, 'Adult',
  'M78', 'Green', 'Right',
  -3.1290, 51.3820, 'ST 216 651', 'Flat Holm',
  '2020-06-08', SUBSTRING(SHA2(UUID(), 256), 1, 16)
) AS tmp WHERE NOT EXISTS (SELECT 1 FROM `birdbto` WHERE `MetalRing` = 'GJ1004');

INSERT INTO `birdbto` (`MetalRing`, `Sex`, `Specie`, `Alive`, `Age`, `ColourRingCode`, `ColourRingColour`, `ColourRingPosition`, `Longitude`, `Latitude`, `GridRef`, `PlaceName`, `Ts`, `PublicId`)
SELECT * FROM (SELECT
  'GJ1005', 'Male', 'Lesser Black-backed Gull', 0, 'Adult',
  'N23', 'Blue', 'Left',
  -3.1290, 51.3820, 'ST 216 651', 'Flat Holm',
  '2011-06-01', SUBSTRING(SHA2(UUID(), 256), 1, 16)
) AS tmp WHERE NOT EXISTS (SELECT 1 FROM `birdbto` WHERE `MetalRing` = 'GJ1005');

INSERT INTO `birdbto` (`MetalRing`, `Sex`, `Specie`, `Alive`, `Age`, `ColourRingCode`, `ColourRingColour`, `ColourRingPosition`, `Longitude`, `Latitude`, `GridRef`, `PlaceName`, `Ts`, `PublicId`)
SELECT * FROM (SELECT
  'GJ1006', 'Unknown', 'Herring Gull', 1, 'Juvenile',
  'P56', 'Red', 'Right',
  -3.1290, 51.3820, 'ST 216 651', 'Flat Holm',
  '2023-06-12', SUBSTRING(SHA2(UUID(), 256), 1, 16)
) AS tmp WHERE NOT EXISTS (SELECT 1 FROM `birdbto` WHERE `MetalRing` = 'GJ1006');

-- Resightings (spotlog) — spread across several coastal towns around the Bristol Channel and
-- several years, so the /statistics "sightings by year" chart and /bird/:ring maps have content.

INSERT INTO `spotlog` (`Ts`, `SubmissionTs`, `Longitude`, `Latitude`, `Email`, `PlaceName`, `Age`, `MetalRing`, `IsAlive`) VALUES
('2019-07-15', '2019-07-16', -2.9780, 51.3460, NULL, 'Weston-super-Mare', 'Adult', 'GJ1001', 1),
('2021-08-02', '2021-08-02', -3.2690, 51.3970, 'demo.visitor@example.com', 'Barry Island', 'Adult', 'GJ1001', 1),
('2024-05-20', '2024-05-21', -3.1650, 51.4640, NULL, 'Cardiff Bay', 'Adult', 'GJ1001', 1),
('2026-07-01', '2026-07-01', -3.1290, 51.3820, NULL, 'Flat Holm', 'Adult', 'GJ1001', 1),

('2020-06-01', '2020-06-02', -3.7020, 51.4780, NULL, 'Porthcawl', 'Adult', 'GJ1002', 1),
('2022-09-10', '2022-09-10', -4.1130, 51.2110, NULL, 'Ilfracombe', 'Adult', 'GJ1002', 1),
('2025-06-18', '2025-06-18', -2.9780, 51.3460, 'demo.visitor2@example.com', 'Weston-super-Mare', 'Adult', 'GJ1002', 1),

('2019-08-22', '2019-08-23', -2.7600, 51.4830, NULL, 'Portishead', 'Adult', 'GJ1003', 1),
('2023-07-04', '2023-07-04', -3.1650, 51.4640, NULL, 'Cardiff Bay', 'Adult', 'GJ1003', 1),
('2026-06-30', '2026-06-30', -3.2690, 51.3970, NULL, 'Barry Island', 'Adult', 'GJ1003', 1),

('2021-09-01', '2021-09-02', -2.9780, 51.3460, NULL, 'Weston-super-Mare', 'Adult', 'GJ1004', 1),
('2024-08-15', '2024-08-15', -3.7020, 51.4780, NULL, 'Porthcawl', 'Adult', 'GJ1004', 1),
('2026-07-10', '2026-07-10', -3.1290, 51.3820, NULL, 'Flat Holm', 'Adult', 'GJ1004', 1),

('2015-07-01', '2015-07-02', -3.1650, 51.4640, NULL, 'Cardiff Bay', 'Adult', 'GJ1005', 1),
('2019-06-11', '2019-06-11', -3.2690, 51.3970, NULL, 'Barry Island', 'Adult', 'GJ1005', 1),
('2022-03-01', '2022-03-02', -3.1290, 51.3820, NULL, 'Flat Holm', 'Adult', 'GJ1005', 0),

('2024-07-22', '2024-07-22', -4.1130, 51.2110, NULL, 'Ilfracombe', 'Juvenile', 'GJ1006', 1),
('2025-08-05', '2025-08-05', -2.7600, 51.4830, NULL, 'Portishead', 'Sub-adult', 'GJ1006', 1),
('2026-08-01', '2026-08-01', -2.9780, 51.3460, NULL, 'Weston-super-Mare', 'Sub-adult', 'GJ1006', 1);

-- News posts for the public /news feed.

INSERT INTO `news` (`Title`, `Body`, `CreatedTs`) VALUES
('Welcome to the new Flat Holm Gulls website', '<p>We are delighted to launch our new website for the Flat Holm Colour Ringing Project. You can now report a colour-ringed gull sighting, track an individual bird''s history, and browse project statistics, all from your phone or computer.</p>', '2025-03-10 09:00:00'),
('Record number of resightings in 2025', '<p>Thanks to the sharp eyes of birdwatchers around the Bristol Channel, 2025 was our best year yet for resighting reports. Several of our colour-ringed gulls were spotted as far afield as Ilfracombe and Portishead.</p>', '2025-11-20 10:30:00'),
('2026 ringing season under way', '<p>Our volunteer team is back on Flat Holm for the 2026 ringing season, fitting new colour rings to this year''s chicks. Keep an eye out and let us know if you spot one!</p>', '2026-06-15 08:15:00');

-- Visitor rows, used by the /statistics country-of-origin chart.

INSERT INTO `visitor` (`Ip`, `Country`, `City`, `Ts`, `IsMobile`, `IsDataSubmitted`, `IsPhotoSubmitted`, `IsEmailSubmitted`) VALUES
('203.0.113.1', 'United Kingdom', 'Cardiff', '2025-09-02 10:00:00', 1, 1, 0, 0),
('203.0.113.2', 'United Kingdom', 'Bristol', '2025-09-14 11:00:00', 0, 1, 1, 0),
('203.0.113.3', 'United Kingdom', 'Weston-super-Mare', '2025-10-05 12:00:00', 1, 0, 0, 0),
('203.0.113.4', 'Ireland', 'Cork', '2025-10-21 09:30:00', 0, 1, 0, 1),
('203.0.113.5', 'United Kingdom', 'Swansea', '2025-11-11 14:00:00', 1, 1, 1, 1),
('203.0.113.6', 'France', 'Brest', '2025-11-28 16:20:00', 0, 0, 0, 0),
('203.0.113.7', 'United Kingdom', 'Cardiff', '2025-12-09 08:45:00', 1, 1, 0, 0),
('203.0.113.8', 'Germany', 'Hamburg', '2026-01-06 13:10:00', 0, 0, 0, 0),
('203.0.113.9', 'United Kingdom', 'Barry', '2026-01-19 17:00:00', 1, 1, 1, 0),
('203.0.113.10', 'United States', 'Boston', '2026-02-02 10:40:00', 0, 0, 0, 0),
('203.0.113.11', 'United Kingdom', 'Cardiff', '2026-02-15 09:15:00', 1, 1, 0, 1),
('203.0.113.12', 'Netherlands', 'Rotterdam', '2026-03-03 11:50:00', 0, 0, 0, 0),
('203.0.113.13', 'United Kingdom', 'Newport', '2026-03-20 15:30:00', 1, 1, 0, 0),
('203.0.113.14', 'Spain', 'Bilbao', '2026-04-04 12:25:00', 0, 0, 0, 0),
('203.0.113.15', 'United Kingdom', 'Bristol', '2026-04-18 10:05:00', 1, 1, 1, 1),
('203.0.113.16', 'United Kingdom', 'Cardiff', '2026-05-06 09:00:00', 0, 1, 0, 0),
('203.0.113.17', 'Ireland', 'Dublin', '2026-05-22 14:40:00', 1, 0, 0, 0),
('203.0.113.18', 'United Kingdom', 'Swansea', '2026-06-10 11:15:00', 0, 1, 1, 0),
('203.0.113.19', 'United Kingdom', 'Weston-super-Mare', '2026-07-01 13:00:00', 1, 1, 0, 0),
('203.0.113.20', 'United Kingdom', 'Cardiff', '2026-08-10 09:50:00', 0, 1, 1, 1);
