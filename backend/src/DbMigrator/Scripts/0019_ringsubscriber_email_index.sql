-- GET /subscriptions/{token} (anonymous — MySubscriptionsQueryHandler) filters ringsubscriber by
-- Email alone. The only existing index is the composite unique (MetalRing, Email), which can't
-- serve a bare Email lookup since Email isn't its leading column — a full table scan on every
-- request to this page.
CREATE INDEX `IX_RingSubscriber_Email` ON `ringsubscriber` (`Email`);
