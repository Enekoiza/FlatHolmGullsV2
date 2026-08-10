-- The Statistics page's visitor-countries chart filters visitor on (IsDataSubmitted, Country)
-- and groups by Country — the only unindexed hot path against the table that grows with every
-- public visit (see StatisticsQueryHandler.GetVisitorCountriesAsync). Without this, every
-- request (mitigated separately by output caching, but still a full table scan on a cache miss)
-- scans the whole table.
CREATE INDEX `IX_Visitor_IsDataSubmitted_Country` ON `visitor` (`IsDataSubmitted`, `Country`);
