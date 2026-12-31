-- Optional public accounts: the profile behind an Identity user, the single-use links that set a
-- password, and which account (if any) sent each sighting.
CREATE TABLE IF NOT EXISTS `userprofile` (
  `UserId` varchar(255) NOT NULL,
  `FirstName` varchar(100) NOT NULL,
  `Surname` varchar(100) NOT NULL,
  `RegisteredTs` datetime(6) NOT NULL,
  `LastLoginTs` datetime(6) NULL,
  `BannedTs` datetime(6) NULL,
  `BanReason` varchar(500) NULL,
  PRIMARY KEY (`UserId`),
  CONSTRAINT `FK_userprofile_user` FOREIGN KEY (`UserId`) REFERENCES `aspnetusers` (`Id`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

CREATE TABLE IF NOT EXISTS `accounttoken` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `UserId` varchar(255) NOT NULL,
  `TokenHash` char(64) NOT NULL,
  `CreatedTs` datetime(6) NOT NULL,
  `ExpiresTs` datetime(6) NOT NULL,
  PRIMARY KEY (`Id`),
  UNIQUE KEY `UX_accounttoken_hash` (`TokenHash`),
  CONSTRAINT `FK_accounttoken_user` FOREIGN KEY (`UserId`) REFERENCES `aspnetusers` (`Id`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

SET @exists := (SELECT COUNT(1) FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'spotlog' AND COLUMN_NAME = 'UserId');
SET @sql := IF(@exists = 0, 'ALTER TABLE `spotlog` ADD COLUMN `UserId` varchar(255) CHARACTER SET utf8mb4 COLLATE utf8mb4_general_ci NULL', 'DO 0');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

SET @exists := (SELECT COUNT(1) FROM INFORMATION_SCHEMA.TABLE_CONSTRAINTS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'spotlog' AND CONSTRAINT_NAME = 'FK_spotlog_user');
SET @sql := IF(@exists = 0, 'ALTER TABLE `spotlog` ADD CONSTRAINT `FK_spotlog_user` FOREIGN KEY (`UserId`) REFERENCES `aspnetusers` (`Id`) ON DELETE SET NULL', 'DO 0');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;
