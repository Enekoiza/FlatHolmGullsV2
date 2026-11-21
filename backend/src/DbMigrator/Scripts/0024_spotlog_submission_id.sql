-- Optional client-generated identifier for a public submission. A client that retries a request
-- whose response it never received (a flaky mobile connection, for example) sends the same value
-- again, and the API returns the sighting it already recorded instead of creating a second one.
-- Nullable: every pre-existing row, and any submission made without the Idempotency-Key header,
-- has no value. MySQL allows any number of NULLs in a unique index, so those rows never conflict.
SET @exists := (SELECT COUNT(1) FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'spotlog' AND COLUMN_NAME = 'SubmissionId');
SET @sql := IF(@exists = 0, 'ALTER TABLE `spotlog` ADD COLUMN `SubmissionId` char(36) NULL', 'DO 0');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

SET @exists := (SELECT COUNT(1) FROM INFORMATION_SCHEMA.STATISTICS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'spotlog' AND INDEX_NAME = 'UX_Spotlog_SubmissionId');
SET @sql := IF(@exists = 0, 'CREATE UNIQUE INDEX `UX_Spotlog_SubmissionId` ON `spotlog` (`SubmissionId`)', 'DO 0');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;
