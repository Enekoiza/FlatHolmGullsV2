-- decimal(22,20) left only 2 integer digits (max ~99.99), so any real-world longitude
-- outside roughly [-100, 100] (most of the Americas and Asia) failed at INSERT time with
-- "Out of range value for column" even though the app-level validator allows the full
-- -180..180 range. decimal(9,6) gives 3 integer digits (plenty for -180..180) and ~11cm
-- of precision, comfortably more than GPS accuracy.

ALTER TABLE `spotlog` MODIFY COLUMN `Longitude` decimal(9,6) NOT NULL;
ALTER TABLE `spotlog` MODIFY COLUMN `Latitude` decimal(9,6) NOT NULL;
ALTER TABLE `birdbto` MODIFY COLUMN `Longitude` decimal(9,6) NULL;
ALTER TABLE `birdbto` MODIFY COLUMN `Latitude` decimal(9,6) NULL;
