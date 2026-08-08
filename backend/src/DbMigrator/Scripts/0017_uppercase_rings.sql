-- Every ring is now normalized to upper-case on write (Shared.Formatting.ColourRingCode.Normalize),
-- but rows created before this — mostly via the legacy import path — can still hold lower/mixed
-- case values. Backfills them so MetalRing and ColourRingCode are upper-case everywhere.
--
-- Safe against birdbto's PRIMARY KEY (MetalRing): the column's collation is utf8mb4_general_ci,
-- which is already case-insensitive for uniqueness, so two rows differing only by case cannot
-- coexist today — UPPER() here can never collide with an existing key. The `COLLATE ... utf8mb4_bin`
-- comparisons below just limit each UPDATE to rows that actually differ, instead of touching every row.

UPDATE `birdbto`
SET `MetalRing` = UPPER(`MetalRing`)
WHERE `MetalRing` COLLATE utf8mb4_bin <> UPPER(`MetalRing`);

UPDATE `birdbto`
SET `ColourRingCode` = UPPER(`ColourRingCode`)
WHERE `ColourRingCode` IS NOT NULL
  AND `ColourRingCode` COLLATE utf8mb4_bin <> UPPER(`ColourRingCode`);

UPDATE `spotlog`
SET `MetalRing` = UPPER(`MetalRing`)
WHERE `MetalRing` IS NOT NULL
  AND `MetalRing` COLLATE utf8mb4_bin <> UPPER(`MetalRing`);

UPDATE `photo`
SET `MetalRing` = UPPER(`MetalRing`)
WHERE `MetalRing` IS NOT NULL
  AND `MetalRing` COLLATE utf8mb4_bin <> UPPER(`MetalRing`);

UPDATE `ringsubscriber`
SET `MetalRing` = UPPER(`MetalRing`)
WHERE `MetalRing` COLLATE utf8mb4_bin <> UPPER(`MetalRing`);

UPDATE `notification`
SET `MetalRing` = UPPER(`MetalRing`)
WHERE `MetalRing` IS NOT NULL
  AND `MetalRing` COLLATE utf8mb4_bin <> UPPER(`MetalRing`);
