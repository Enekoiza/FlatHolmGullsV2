-- PairEmailWithNameAsync was a check-then-act with no unique constraint, so a double-click or
-- two concurrent submissions from the same address could create duplicate `email` rows. Several
-- admin queries already GroupBy(Address).First() to paper over the duplicates, which confirms
-- the bug rather than fixing it. Keep the oldest row per address (lowest Id) and drop the rest.
DELETE e1 FROM `email` e1
JOIN `email` e2 ON e1.`Email` = e2.`Email` AND e1.`Id` > e2.`Id`;

DROP INDEX `IX_Email_Email` ON `email`;
CREATE UNIQUE INDEX `UX_Email_Email` ON `email` (`Email`);
