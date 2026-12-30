import type { Outcome, ReferralStatus, Urgency } from '@/api/referrals';
import { Badge } from '@/components/ui/badge';
import { cn } from '@/lib/utils';
import { outcomeLabel, statusLabel } from '@/lib/labels';

const urgencyStyle: Record<Urgency, string> = {
  Emergency: 'bg-red-100 text-red-900',
  Urgent: 'bg-amber-100 text-amber-900',
  Routine: 'bg-emerald-100 text-emerald-900',
};

export function OutcomeBadge({ outcome, urgency }: { outcome: Outcome; urgency: Urgency | null }) {
  return (
    <Badge className={cn('bg-sky-100 text-sky-900', urgency && urgencyStyle[urgency])}>
      {outcomeLabel(outcome, urgency)}
    </Badge>
  );
}

export function StatusBadge({ status }: { status: ReferralStatus }) {
  return <Badge variant="outline">{statusLabel[status]}</Badge>;
}
