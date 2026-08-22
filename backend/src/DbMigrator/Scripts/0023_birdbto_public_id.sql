-- Every bird gets an opaque, unguessable public identifier — used for its public record page
-- URL (in place of the metal ring, for a bird with no colour ring code, which previously had
-- nothing else public-safe to route on) and for the public document-download endpoint (which
-- previously required the metal ring itself as the URL parameter, for every bird regardless of
-- colour ring). Neither ever needs to reveal the metal ring to resolve.
SET @exists := (SELECT COUNT(1) FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'birdbto' AND COLUMN_NAME = 'PublicId');
SET @sql := IF(@exists = 0, 'ALTER TABLE `birdbto` ADD COLUMN `PublicId` varchar(16) NULL', 'DO 0');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

-- Backfill every pre-existing row. 16 hex characters (64 bits) from a UUID's hash — enough
-- entropy that a collision across any realistic number of birds is not a practical concern, and
-- short enough to stay comfortable in a URL.
UPDATE `birdbto` SET `PublicId` = SUBSTRING(SHA2(UUID(), 256), 1, 16) WHERE `PublicId` IS NULL;

-- MODIFY is naturally idempotent (re-running it just re-applies the same definition), unlike the
-- ADD COLUMN / CREATE INDEX statements around it — no INFORMATION_SCHEMA guard needed here.
-- DEFAULT '' (rather than no default) matters during a zero-downtime deploy: the old API can
-- still be inserting birds for a few seconds after this migration runs and before the new API
-- (which always sets a real PublicId) takes over — without a default, every one of those inserts
-- would fail outright instead of landing with a placeholder the next import/edit corrects.
ALTER TABLE `birdbto` MODIFY COLUMN `PublicId` varchar(16) NOT NULL DEFAULT '';

SET @exists := (SELECT COUNT(1) FROM INFORMATION_SCHEMA.STATISTICS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'birdbto' AND INDEX_NAME = 'UX_BirdBto_PublicId');
SET @sql := IF(@exists = 0, 'CREATE UNIQUE INDEX `UX_BirdBto_PublicId` ON `birdbto` (`PublicId`)', 'DO 0');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;
