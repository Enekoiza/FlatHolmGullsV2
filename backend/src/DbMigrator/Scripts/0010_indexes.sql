-- Hot query paths were doing full table scans on spotlog/visitor/photo/email —
-- none of these tables had a secondary index. MySQL has no CREATE INDEX IF NOT
-- EXISTS, but DbUp only ever runs a script once, and none of these exist yet.

-- Bird lookup (WHERE MetalRing IN (...) ORDER BY Ts) and the per-bird export.
CREATE INDEX `IX_Spotlog_MetalRing_Ts` ON `spotlog` (`MetalRing`, `Ts`);

-- Admin Sightings tab (ORDER BY Ts) and the "seen since" export filter.
CREATE INDEX `IX_Spotlog_Ts` ON `spotlog` (`Ts`);

-- Admin dashboard recent activity + the last-30-days sightings count.
CREATE INDEX `IX_Spotlog_SubmissionTs` ON `spotlog` (`SubmissionTs`);

-- Admin Observers tab (GROUP BY Email).
CREATE INDEX `IX_Spotlog_Email` ON `spotlog` (`Email`);

-- Bird lookup's photo join (WHERE MetalRing IN (...)).
CREATE INDEX `IX_Photo_MetalRing` ON `photo` (`MetalRing`);

-- Visitors tab/export (ORDER BY Ts) and the weekly-visitors dashboard card.
CREATE INDEX `IX_Visitor_Ts` ON `visitor` (`Ts`);

-- Marking a visitor's submission flags (WHERE Ip = ... ORDER BY Ts).
CREATE INDEX `IX_Visitor_Ip_Ts` ON `visitor` (`Ip`, `Ts`);

-- Email/name pairing lookup on every sighting submission.
CREATE INDEX `IX_Email_Email` ON `email` (`Email`);
