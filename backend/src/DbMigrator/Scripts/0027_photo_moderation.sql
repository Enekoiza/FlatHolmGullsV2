-- Photos are published straight away and moderated afterwards. IsHidden takes a photo out of
-- every public listing and download; ReviewedAt is set once an administrator has looked at it;
-- ReportCount / LastReportedAt record anonymous reports sent to POST /photos/{id}/report.
SET @missing := (SELECT COUNT(1) = 0 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'photo' AND COLUMN_NAME = 'IsHidden');
SET @sql := IF(@missing, 'ALTER TABLE `photo` ADD COLUMN `IsHidden` tinyint(1) NOT NULL DEFAULT 0, ADD COLUMN `ReviewedAt` datetime(6) NULL, ADD COLUMN `ReportCount` int NOT NULL DEFAULT 0, ADD COLUMN `LastReportedAt` datetime(6) NULL', 'DO 0');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

-- Every photo that exists before moderation is used counts as already reviewed. The check is on
-- the data rather than on whether the ALTER just ran: DbUp runs scripts outside a transaction and
-- MySQL DDL commits implicitly, so a run that added the columns but stopped before this UPDATE (or
-- before the journal entry) must still back-fill when it is re-run. Once any photo has been
-- reviewed, hidden or reported, moderation is in use and nothing is back-filled.
SET @untouched := (SELECT COUNT(1) = 0 FROM `photo` WHERE `ReviewedAt` IS NOT NULL OR `IsHidden` = 1 OR `ReportCount` > 0);
SET @sql := IF(@untouched, 'UPDATE `photo` SET `ReviewedAt` = UTC_TIMESTAMP(6)', 'DO 0');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;
