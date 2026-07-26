-- Every public sighting submission and every colour-ring lookup filters birdbto on
-- (ColourRingCode, ColourRingColour), ordered by Ts — the only unindexed hot path left after
-- migration 0010. Without this, both the busiest anonymous endpoints do a full table scan.
CREATE INDEX `IX_BirdBto_ColourRingCode_Colour_Ts` ON `birdbto` (`ColourRingCode`, `ColourRingColour`, `Ts`);

-- auditlogs grows on every request (see AuditBehaviour) and had no index at all; retention
-- queries and any future admin view of the audit trail would otherwise scan the whole table.
CREATE INDEX `IX_AuditLogs_Ts` ON `auditlogs` (`Ts`);
