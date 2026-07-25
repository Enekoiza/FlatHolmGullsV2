-- Several free-text columns were sized too small for real-world values (Google's
-- formatted addresses, longer emails/names), causing "Data too long for column"
-- errors on otherwise valid public submissions. Widen them; MODIFY COLUMN is
-- idempotent to re-run and safe on the small row counts these tables hold.

ALTER TABLE `birdbto` MODIFY COLUMN `PlaceName` varchar(255) NULL;
ALTER TABLE `spotlog` MODIFY COLUMN `Email` varchar(255) NULL;
ALTER TABLE `email` MODIFY COLUMN `Email` varchar(255) NULL;
ALTER TABLE `email` MODIFY COLUMN `Name` varchar(255) NULL;
