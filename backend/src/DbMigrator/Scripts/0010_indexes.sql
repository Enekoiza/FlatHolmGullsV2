-- Hot query paths were doing full table scans on spotlog/visitor/photo/email —
-- none of these tables had a secondary index. MySQL has no CREATE INDEX IF NOT
-- EXISTS, so each one is guarded against INFORMATION_SCHEMA below: DbUp only
-- journals a script once it runs to completion, so a deploy that died between
-- two of these eight statements would otherwise make every retry fail with
-- "Duplicate key name" on whichever index already landed — wedging every
-- subsequent deploy until someone fixes it by hand. Already-migrated
-- environments are unaffected, since DbUp never re-runs a journaled script.

-- Bird lookup (WHERE MetalRing IN (...) ORDER BY Ts) and the per-bird export.
SET @exists := (SELECT COUNT(1) FROM INFORMATION_SCHEMA.STATISTICS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'spotlog' AND INDEX_NAME = 'IX_Spotlog_MetalRing_Ts');
SET @sql := IF(@exists = 0, 'CREATE INDEX `IX_Spotlog_MetalRing_Ts` ON `spotlog` (`MetalRing`, `Ts`)', 'DO 0');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

-- Admin Sightings tab (ORDER BY Ts) and the "seen since" export filter.
SET @exists := (SELECT COUNT(1) FROM INFORMATION_SCHEMA.STATISTICS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'spotlog' AND INDEX_NAME = 'IX_Spotlog_Ts');
SET @sql := IF(@exists = 0, 'CREATE INDEX `IX_Spotlog_Ts` ON `spotlog` (`Ts`)', 'DO 0');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

-- Admin dashboard recent activity + the last-30-days sightings count.
SET @exists := (SELECT COUNT(1) FROM INFORMATION_SCHEMA.STATISTICS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'spotlog' AND INDEX_NAME = 'IX_Spotlog_SubmissionTs');
SET @sql := IF(@exists = 0, 'CREATE INDEX `IX_Spotlog_SubmissionTs` ON `spotlog` (`SubmissionTs`)', 'DO 0');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

-- Admin Observers tab (GROUP BY Email).
SET @exists := (SELECT COUNT(1) FROM INFORMATION_SCHEMA.STATISTICS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'spotlog' AND INDEX_NAME = 'IX_Spotlog_Email');
SET @sql := IF(@exists = 0, 'CREATE INDEX `IX_Spotlog_Email` ON `spotlog` (`Email`)', 'DO 0');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

-- Bird lookup's photo join (WHERE MetalRing IN (...)).
SET @exists := (SELECT COUNT(1) FROM INFORMATION_SCHEMA.STATISTICS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'photo' AND INDEX_NAME = 'IX_Photo_MetalRing');
SET @sql := IF(@exists = 0, 'CREATE INDEX `IX_Photo_MetalRing` ON `photo` (`MetalRing`)', 'DO 0');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

-- Visitors tab/export (ORDER BY Ts) and the weekly-visitors dashboard card.
SET @exists := (SELECT COUNT(1) FROM INFORMATION_SCHEMA.STATISTICS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'visitor' AND INDEX_NAME = 'IX_Visitor_Ts');
SET @sql := IF(@exists = 0, 'CREATE INDEX `IX_Visitor_Ts` ON `visitor` (`Ts`)', 'DO 0');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

-- Marking a visitor's submission flags (WHERE Ip = ... ORDER BY Ts).
SET @exists := (SELECT COUNT(1) FROM INFORMATION_SCHEMA.STATISTICS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'visitor' AND INDEX_NAME = 'IX_Visitor_Ip_Ts');
SET @sql := IF(@exists = 0, 'CREATE INDEX `IX_Visitor_Ip_Ts` ON `visitor` (`Ip`, `Ts`)', 'DO 0');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

-- Email/name pairing lookup on every sighting submission.
SET @exists := (SELECT COUNT(1) FROM INFORMATION_SCHEMA.STATISTICS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'email' AND INDEX_NAME = 'IX_Email_Email');
SET @sql := IF(@exists = 0, 'CREATE INDEX `IX_Email_Email` ON `email` (`Email`)', 'DO 0');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;
