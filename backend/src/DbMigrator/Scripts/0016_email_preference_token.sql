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
INSERT INTO `emailpreferencetoken` (`Email`, `Token`, `CreatedTs`)
SELECT DISTINCT `Email`, UUID(), UTC_TIMESTAMP(6)
FROM `ringsubscriber`
WHERE `Email` NOT IN (SELECT `Email` FROM `emailpreferencetoken`);
