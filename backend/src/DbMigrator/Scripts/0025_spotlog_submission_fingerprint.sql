-- Versioned digest (`v1:` followed by the SHA-256 hex digest) of the normalised details the
-- client originally sent with an Idempotency-Key, used to tell a genuine retry from a reused key.
-- Written once, when the sighting is inserted, and never by admin edits. NULL for legacy rows, for
-- submissions made without the header, and for rows keyed before this script: those replay without
-- comparison.
SET @exists := (SELECT COUNT(1) FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'spotlog' AND COLUMN_NAME = 'SubmissionFingerprint');
SET @sql := IF(@exists = 0, 'ALTER TABLE `spotlog` ADD COLUMN `SubmissionFingerprint` varchar(72) NULL', 'DO 0');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;
