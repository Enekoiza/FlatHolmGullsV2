-- Every public sighting submission and every colour-ring lookup filters birdbto on
-- (ColourRingCode, ColourRingColour), ordered by Ts — the only unindexed hot path left after
-- migration 0010. Without this, both the busiest anonymous endpoints do a full table scan.
-- Guarded the same way 0010 is — see its comment for why.
SET @exists := (SELECT COUNT(1) FROM INFORMATION_SCHEMA.STATISTICS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'birdbto' AND INDEX_NAME = 'IX_BirdBto_ColourRingCode_Colour_Ts');
SET @sql := IF(@exists = 0, 'CREATE INDEX `IX_BirdBto_ColourRingCode_Colour_Ts` ON `birdbto` (`ColourRingCode`, `ColourRingColour`, `Ts`)', 'DO 0');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

-- auditlogs grows on every request (see AuditBehaviour) and had no index at all; retention
-- queries and any future admin view of the audit trail would otherwise scan the whole table.
SET @exists := (SELECT COUNT(1) FROM INFORMATION_SCHEMA.STATISTICS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'auditlogs' AND INDEX_NAME = 'IX_AuditLogs_Ts');
SET @sql := IF(@exists = 0, 'CREATE INDEX `IX_AuditLogs_Ts` ON `auditlogs` (`Ts`)', 'DO 0');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;
