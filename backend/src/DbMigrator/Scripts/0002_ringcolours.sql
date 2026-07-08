CREATE TABLE IF NOT EXISTS `ringcolours` (
  `Name` varchar(20) NOT NULL,
  `Enabled` tinyint(1) NOT NULL DEFAULT 1,
  `SortOrder` int NOT NULL DEFAULT 0,
  PRIMARY KEY (`Name`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

INSERT IGNORE INTO `ringcolours` (`Name`, `Enabled`, `SortOrder`) VALUES
  ('White', 1, 1),
  ('Yellow', 1, 2),
  ('Orange', 1, 3),
  ('Red', 1, 4),
  ('Green', 1, 5),
  ('Blue', 1, 6),
  ('Black', 1, 7);
