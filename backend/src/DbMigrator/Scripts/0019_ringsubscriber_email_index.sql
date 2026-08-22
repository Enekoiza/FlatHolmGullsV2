-- GET /subscriptions/{token} (anonymous — MySubscriptionsQueryHandler) filters ringsubscriber by
-- Email alone. The only existing index is the composite unique (MetalRing, Email), which can't
-- serve a bare Email lookup since Email isn't its leading column — a full table scan on every
-- request to this page.
--
-- Guarded the same way as 0010/0012/0013/0020: MySQL has no CREATE INDEX IF NOT EXISTS, and
-- without this a connection drop between the DDL succeeding and DbUp journaling the script would
-- make every retry fail with "Duplicate key name", wedging the deploy.
SET @exists := (SELECT COUNT(1) FROM INFORMATION_SCHEMA.STATISTICS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'ringsubscriber' AND INDEX_NAME = 'IX_RingSubscriber_Email');
SET @sql := IF(@exists = 0, 'CREATE INDEX `IX_RingSubscriber_Email` ON `ringsubscriber` (`Email`)', 'DO 0');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;
