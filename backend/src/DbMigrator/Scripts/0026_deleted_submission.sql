-- Idempotency keys of sightings an administrator has deleted. Without this record a retry still
-- pending on a device would find no sighting for its key and create the deleted one again.
CREATE TABLE IF NOT EXISTS `deleted_submission` (
    `SubmissionId` char(36) NOT NULL,
    `DeletedTs` datetime(6) NOT NULL,
    PRIMARY KEY (`SubmissionId`)
);
