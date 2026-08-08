-- Backs the public "manage your email preferences" page: an opaque token per email address,
-- so an unsubscribe link never has to carry the address itself in the URL (browser history,
-- Referer headers, server logs).
CREATE TABLE IF NOT EXISTS `emailpreferencetoken` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `Email` varchar(255) NOT NULL,
  `Token` varchar(64) NOT NULL,
  `CreatedTs` datetime(6) NOT NULL,
  PRIMARY KEY (`Id`),
  UNIQUE KEY `UX_EmailPreferenceToken_Email` (`Email`),
  UNIQUE KEY `UX_EmailPreferenceToken_Token` (`Token`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

-- Backfill so every address that already subscribed before this feature existed gets a working
-- unsubscribe link on their very next notification email, without waiting on a new subscription.
-- IGNORE (mirrors 0007_ringsubscriber.sql's own backfill against the same real, pre-existing
-- data): two ringsubscriber rows can hold emails that are distinct byte strings but collate-equal
-- under this table's utf8mb4_general_ci (e.g. differing only in case), which DISTINCT does not
-- always collapse the same way the UNIQUE KEY below enforces it — a plain INSERT then aborts the
-- whole statement on the first such collision. Whichever row wins the tie doesn't matter, only
-- that every address ends up with exactly one token.
INSERT IGNORE INTO `emailpreferencetoken` (`Email`, `Token`, `CreatedTs`)
SELECT DISTINCT `Email`, UUID(), UTC_TIMESTAMP(6)
FROM `ringsubscriber`
WHERE `Email` NOT IN (SELECT `Email` FROM `emailpreferencetoken`);
