-- The Statistics page's visitor-countries chart filters visitor on (IsDataSubmitted, Country)
-- and groups by Country — the only unindexed hot path against the table that grows with every
-- public visit (see StatisticsQueryHandler.GetVisitorCountriesAsync). Without this, every
-- request (mitigated separately by output caching, but still a full table scan on a cache miss)
-- scans the whole table.
--
-- Guarded the same way as 0010/0012/0013/0020: MySQL has no CREATE INDEX IF NOT EXISTS, and
-- without this a connection drop between the DDL succeeding and DbUp journaling the script would
-- make every retry fail with "Duplicate key name", wedging the deploy.
SET @exists := (SELECT COUNT(1) FROM INFORMATION_SCHEMA.STATISTICS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'visitor' AND INDEX_NAME = 'IX_Visitor_IsDataSubmitted_Country');
SET @sql := IF(@exists = 0, 'CREATE INDEX `IX_Visitor_IsDataSubmitted_Country` ON `visitor` (`IsDataSubmitted`, `Country`)', 'DO 0');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;
