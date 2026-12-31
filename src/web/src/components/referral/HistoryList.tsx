import { useQuery } from '@tanstack/react-query';
import { historyQuery, type HistoryEntry } from '@/api/referrals';
import { LoadError } from '@/components/LoadError';
import { Skeleton } from '@/components/ui/skeleton';
import { formatDateTime } from '@/lib/format';
import { outcomeLabel } from '@/lib/labels';

/** Everything that happened to a referral. Entries are kept forever and cannot be edited. */
export function HistoryList({ id }: { id: string }) {
  const { data, isPending, isError, refetch } = useQuery(historyQuery(id));

  if (isPending) return <Skeleton className="h-16 w-full" aria-label="Loading the history" />;
  if (isError) return <LoadError what="the history" onRetry={() => void refetch()} />;
  if (data.length === 0) {
    return <p className="text-sm text-muted-foreground">Nothing has happened yet.</p>;
  }

  return (
    <ol className="space-y-3 text-sm">
      {data.map((entry, index) => (
        <li key={index} className="sm:flex sm:gap-4">
          <time
            dateTime={entry.at}
            className="block w-36 shrink-0 text-muted-foreground tabular-nums"
          >
            {formatDateTime(entry.at)}
          </time>
          <div>
            <p className="font-medium">{title(entry)}</p>
            {details(entry).map((detail) => (
              <p key={detail} className="text-muted-foreground">
                {detail}
              </p>
            ))}
          </div>
        </li>
      ))}
    </ol>
  );
}

function title({ status, proposed, decision }: HistoryEntry) {
  if (decision) {
    const verb = decision.action === 'Approve' ? 'approved' : 'decided';
    return `${decision.decidedBy} ${verb}: ${outcomeLabel(decision.outcome, decision.urgency)}`;
  }

  if (proposed) return `Proposal ready: ${outcomeLabel(proposed.outcome, proposed.urgency)}`;
  if (status === 'Processing') return 'Triage started';
  if (status === 'Failed') return 'The AI could not answer';
  return 'No valid AI proposal';
}

function details({ raisedFrom, redFlags, problems, decision, model, error }: HistoryEntry) {
  return [
    raisedFrom &&
      `Raised by a safety rule. The AI proposed: ${outcomeLabel(raisedFrom.outcome, raisedFrom.urgency)}`,
    ...redFlags.map((rule) => `Red flag: ${rule}`),
    ...problems,
    decision?.reason && `Reason: ${decision.reason}`,
    error && `Error: ${error}`,
    model && `Model: ${model}`,
  ].filter((detail) => typeof detail === 'string');
}
