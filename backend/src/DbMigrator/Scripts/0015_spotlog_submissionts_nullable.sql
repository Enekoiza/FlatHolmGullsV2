-- spotlog is a pre-existing table this app never created (see README "Prerequisites") — the
-- NOT NULL declared for SubmissionTs in 0001_schema.sql's CREATE TABLE IF NOT EXISTS never
-- actually applied to the real database, since the table already existed when that script ran.
-- Production genuinely holds NULL SubmissionTs values on legacy rows, which the app's entity
-- (previously a non-nullable DateTime) could not represent, crashing any read that touched one.
-- This migration makes the schema match reality; it's a no-op against the real database (a
-- column already holding NULL cannot currently be enforcing NOT NULL) and brings the CI/test
-- database — which DbUp does create fresh from these scripts — in line with it.
ALTER TABLE `spotlog` MODIFY COLUMN `SubmissionTs` datetime NULL;
