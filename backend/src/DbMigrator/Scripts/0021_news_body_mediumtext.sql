-- CreateNewsCommandValidator/UpdateNewsCommandValidator cap Body at NewsBodyLimits.MaxBodyLength
-- (100,000 characters), which at 4 bytes/char (utf8mb4 worst case) can exceed `text`'s 65,535-byte
-- capacity. Without this, a validator-accepted body could still fail to save under MySQL strict
-- mode (a 500 instead of the friendly validation error) or get silently truncated mid-tag under
-- non-strict mode.
ALTER TABLE `news` MODIFY `Body` mediumtext NOT NULL;
