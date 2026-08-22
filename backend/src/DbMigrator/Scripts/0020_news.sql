CREATE TABLE IF NOT EXISTS `news` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `Title` varchar(200) NOT NULL,
  `Body` text NOT NULL,
  `CreatedTs` datetime(6) NOT NULL,
  PRIMARY KEY (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

-- The public /news list orders by CreatedTs descending (newest first). Guarded the same way
-- 0010 is: this table's own creation above is already safely re-runnable (IF NOT EXISTS), but a
-- deploy that died between the two statements in this script would otherwise make every retry
-- fail on this CREATE INDEX with "Duplicate key name", since DbUp only journals a script once it
-- completes in full.
SET @exists := (SELECT COUNT(1) FROM INFORMATION_SCHEMA.STATISTICS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'news' AND INDEX_NAME = 'IX_News_CreatedTs');
SET @sql := IF(@exists = 0, 'CREATE INDEX `IX_News_CreatedTs` ON `news` (`CreatedTs`)', 'DO 0');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;
