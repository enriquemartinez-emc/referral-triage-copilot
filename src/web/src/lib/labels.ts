import type { Outcome, ReferralStatus, Urgency } from '@/api/referrals';

export const statusLabel: Record<ReferralStatus, string> = {
  New: 'New',
  Processing: 'AI is reading',
  AwaitingDecision: 'Needs your decision',
  Decided: 'Decided',
  Failed: 'AI unavailable',
};

export const outcomeLabel = (outcome: Outcome, urgency: Urgency | null) =>
  outcome === 'Triage' && urgency ? urgency : 'Needs information';
