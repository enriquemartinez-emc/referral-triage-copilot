import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useEffect } from 'react';
import { referralUrl, startTriage, type Citation, type ReferralDetail } from '@/api/referrals';
import { ErrorMessage } from '@/components/ErrorMessage';
import { OutcomeBadge } from '@/components/StatusBadge';
import { Button } from '@/components/ui/button';
import { formatDateTime } from '@/lib/format';
import { DecisionForm } from './DecisionForm';
import { LookupList } from './LookupList';
import { ProposalPanel } from './ProposalPanel';
import { RedFlags } from './RedFlags';

interface Props {
  referral: ReferralDetail;
  selected?: Citation;
  onSelect: (index: number) => void;
}

export function TriagePanel({ referral, selected, onSelect }: Props) {
  const { summary, review, citations, decision } = referral;
  const { id, status } = summary;
  const queryClient = useQueryClient();
  const start = useMutation({
    mutationFn: () => startTriage(id),
    onSettled: () => queryClient.invalidateQueries({ queryKey: ['referrals'] }),
  });

  useEffect(() => {
    if (status !== 'Processing') return;
    // Each event means "something changed". The browser reconnects by itself if the connection drops.
    const events = new EventSource(`${referralUrl(id)}/events`);
    events.addEventListener(
      'status',
      () => void queryClient.invalidateQueries({ queryKey: ['referrals'] }),
    );
    return () => events.close();
  }, [id, status, queryClient]);

  if (status === 'Processing') {
    return (
      <div className="space-y-3">
        {review && <RedFlags {...review} />}
        <p role="status">The AI is reading the letter and looking things up…</p>
      </div>
    );
  }

  if (status === 'New' || status === 'Failed') {
    return (
      <div className="space-y-3">
        {review && <RedFlags {...review} />}
        <p className="text-muted-foreground">
          {status === 'New'
            ? 'The AI reads the letter, looks up the record and guidelines, and proposes an urgency. You make the decision.'
            : 'The AI could not answer. In replay mode it can only answer letters that were recorded before.'}
        </p>
        <Button disabled={start.isPending} onClick={() => start.mutate()}>
          {status === 'New' ? 'Get AI proposal' : 'Try again'}
        </Button>
        <ErrorMessage error={start.error} />
        {status === 'Failed' && (
          <div className="border-t pt-5">
            <p className="mb-3 text-sm font-medium">Or decide without the AI</p>
            <DecisionForm id={id} proposal={null} />
          </div>
        )}
      </div>
    );
  }

  return (
    <div className="space-y-6">
      {review && <RedFlags {...review} />}
      {review && (
        <ProposalPanel
          review={review}
          citations={citations}
          selected={selected}
          onSelect={onSelect}
        />
      )}
      {review && <LookupList investigation={review.investigation} />}
      <div className="border-t pt-5">
        {decision ? (
          <div role="status" className="space-y-2">
            <h3 className="text-sm font-medium">Final decision</h3>
            <OutcomeBadge outcome={decision.outcome} urgency={decision.urgency} />
            <p className="text-sm text-muted-foreground">
              {decision.action === 'Approve' ? 'Approved' : 'Decided differently'} by{' '}
              {decision.decidedBy}, {formatDateTime(decision.decidedAt)}
            </p>
            {decision.reason && <p className="text-sm">Reason: {decision.reason}</p>}
          </div>
        ) : (
          <DecisionForm id={id} proposal={review?.proposal ?? null} />
        )}
      </div>
    </div>
  );
}
