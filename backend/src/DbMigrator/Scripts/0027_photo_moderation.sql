-- Photos are published straight away and moderated afterwards. IsHidden takes a photo out of
-- every public listing and download; ReviewedAt is set once an administrator has looked at it;
-- ReportCount / LastReportedAt record reports made from the public site and the app.
SET @missing := (SELECT COUNT(1) = 0 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'photo' AND COLUMN_NAME = 'IsHidden');
SET @sql := IF(@missing, 'ALTER TABLE `photo` ADD COLUMN `IsHidden` tinyint(1) NOT NULL DEFAULT 0, ADD COLUMN `ReviewedAt` datetime(6) NULL, ADD COLUMN `ReportCount` int NOT NULL DEFAULT 0, ADD COLUMN `LastReportedAt` datetime(6) NULL', 'DO 0');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

-- Only when the columns were just added: every photo that exists today counts as already
-- reviewed. A re-run must not mark photos uploaded since as reviewed.
SET @sql := IF(@missing, 'UPDATE `photo` SET `ReviewedAt` = UTC_TIMESTAMP(6)', 'DO 0');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;
