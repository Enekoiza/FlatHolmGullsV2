CREATE TABLE IF NOT EXISTS `news` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `Title` varchar(200) NOT NULL,
  `Body` text NOT NULL,
  `CreatedTs` datetime(6) NOT NULL,
  PRIMARY KEY (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

-- The public /news list orders by CreatedTs descending (newest first).
CREATE INDEX `IX_News_CreatedTs` ON `news` (`CreatedTs`);
