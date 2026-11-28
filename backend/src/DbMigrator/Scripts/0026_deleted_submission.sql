-- Idempotency keys of sightings an administrator has deleted. Without this record a retry still
-- pending on a device would find no sighting for its key and create the deleted one again.
CREATE TABLE IF NOT EXISTS `deletedsubmission` (
  `SubmissionId` char(36) NOT NULL,
  `DeletedTs` datetime(6) NOT NULL,
  PRIMARY KEY (`SubmissionId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
