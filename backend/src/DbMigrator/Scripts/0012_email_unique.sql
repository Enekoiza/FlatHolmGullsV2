-- PairEmailWithNameAsync was a check-then-act with no unique constraint, so a double-click or
-- two concurrent submissions from the same address could create duplicate `email` rows. Several
-- admin queries already GroupBy(Address).First() to paper over the duplicates, which confirms
-- the bug rather than fixing it. Keep the oldest row per address (lowest Id) and drop the rest.
-- The DELETE is naturally idempotent (a re-run finds nothing left to delete); the two index
-- statements below are guarded for the same reason 0010 is — a deploy that died between the DROP
-- and the CREATE UNIQUE would otherwise make every retry fail, since DbUp only journals a script
-- once it completes in full.
DELETE e1 FROM `email` e1
JOIN `email` e2 ON e1.`Email` = e2.`Email` AND e1.`Id` > e2.`Id`;

SET @exists := (SELECT COUNT(1) FROM INFORMATION_SCHEMA.STATISTICS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'email' AND INDEX_NAME = 'IX_Email_Email');
SET @sql := IF(@exists > 0, 'DROP INDEX `IX_Email_Email` ON `email`', 'DO 0');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

SET @exists := (SELECT COUNT(1) FROM INFORMATION_SCHEMA.STATISTICS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'email' AND INDEX_NAME = 'UX_Email_Email');
SET @sql := IF(@exists = 0, 'CREATE UNIQUE INDEX `UX_Email_Email` ON `email` (`Email`)', 'DO 0');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;
