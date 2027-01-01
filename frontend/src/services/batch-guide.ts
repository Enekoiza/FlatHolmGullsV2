import { createSeenMark } from './seen-mark';

export const { hasSeen: hasSeenBatchGuide, markSeen: markBatchGuideSeen } = createSeenMark('fh.batchGuideSeen');
