-- SpotlogAliveReconciler derives BirdBto.Alive from whichever spotlog is currently the most
-- recent for that ring, and re-runs on every spotlog add/edit/delete/import. Without a way to
-- mark a value as manually set, an admin correcting Alive by hand (e.g. a bird known dead with
-- no spotlog reflecting it yet) would have that correction silently overwritten by the very next
-- reconciliation. AliveManualOverride flags that a human, not the reconciler, is the source of
-- truth for this bird's Alive value; AliveOverrideSetTs records when, for the admin UI.
--
-- Guarded like the idempotent-index scripts: MySQL 8.0 supports ADD COLUMN IF NOT EXISTS, but
-- this project targets the same INFORMATION_SCHEMA-driven pattern used everywhere else here for
-- consistency, and to tolerate older 8.0.x patch levels that predate that syntax.
SET @exists := (SELECT COUNT(1) FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'birdbto' AND COLUMN_NAME = 'AliveManualOverride');
SET @sql := IF(@exists = 0, 'ALTER TABLE `birdbto` ADD COLUMN `AliveManualOverride` tinyint(1) NOT NULL DEFAULT 0', 'DO 0');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

SET @exists := (SELECT COUNT(1) FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'birdbto' AND COLUMN_NAME = 'AliveOverrideSetTs');
SET @sql := IF(@exists = 0, 'ALTER TABLE `birdbto` ADD COLUMN `AliveOverrideSetTs` datetime(6) NULL', 'DO 0');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;
