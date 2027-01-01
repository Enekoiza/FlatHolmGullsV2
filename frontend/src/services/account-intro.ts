import { createSeenMark } from './seen-mark';

export const { hasSeen: hasSeenAccountIntro, markSeen: markAccountIntroSeen } = createSeenMark('fh.accountIntroSeen');
