import { useQuery } from '@tanstack/react-query';
import { ChevronRight } from 'lucide-react';
import { Link } from 'react-router';
import { referralsQuery } from '@/api/referrals';
import { LoadError } from '@/components/LoadError';
import { Skeleton } from '@/components/ui/skeleton';
import { formatDateTime } from '@/lib/format';

export function InboxPage() {
  const { data, isPending, isError, refetch } = useQuery(referralsQuery);

  return (
    <section aria-labelledby="inbox-title">
      <h1 id="inbox-title" className="text-2xl font-semibold tracking-tight">
        Referral inbox
      </h1>
      <p className="mt-1 mb-6 text-muted-foreground">
        {data ? `${data.length} referrals, newest first` : 'Referrals, newest first'}
      </p>

      {isPending && <Skeleton className="h-96 w-full" aria-label="Loading referrals" />}
      {isError && <LoadError what="the inbox" onRetry={() => void refetch()} />}
      {data && (
        <ul className="divide-y overflow-hidden rounded-lg border bg-background">
          {data.map((referral) => (
            <li key={referral.id}>
              <Link
                to={`/referrals/${referral.id}`}
                className="flex items-center gap-4 px-5 py-4 outline-none hover:bg-muted/50 focus-visible:bg-muted"
              >
                <div className="min-w-0 flex-1">
                  <p className="font-medium">{referral.subject}</p>
                  <p className="text-sm text-muted-foreground">
                    {referral.patientName} · {referral.from}
                  </p>
                </div>
                <time
                  dateTime={referral.receivedAt}
                  className="hidden shrink-0 text-sm text-muted-foreground tabular-nums sm:block"
                >
                  {formatDateTime(referral.receivedAt)}
                </time>
                <ChevronRight className="size-4 shrink-0 text-muted-foreground" aria-hidden />
              </Link>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
