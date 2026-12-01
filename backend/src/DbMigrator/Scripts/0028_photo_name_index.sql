-- GET /photos/{name} and /photos/thumb/{name} (anonymous) look the photo up by PhotoName on every
-- request (IsHiddenAsync) to honour moderation, and photo has no index on that column — a full
-- table scan per image served.
--
-- Guarded the same way as 0019: MySQL has no CREATE INDEX IF NOT EXISTS, and a retry after a
-- connection drop between the DDL and DbUp journaling the script would otherwise fail with
-- "Duplicate key name".
SET @exists := (SELECT COUNT(1) FROM INFORMATION_SCHEMA.STATISTICS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'photo' AND INDEX_NAME = 'IX_Photo_PhotoName');
SET @sql := IF(@exists = 0, 'CREATE INDEX `IX_Photo_PhotoName` ON `photo` (`PhotoName`)', 'DO 0');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;
