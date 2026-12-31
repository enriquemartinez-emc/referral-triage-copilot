import { useQuery } from '@tanstack/react-query';
import { ChevronRight } from 'lucide-react';
import { Link, useSearchParams } from 'react-router';
import { pageSize, referralsQuery } from '@/api/referrals';
import { LoadError } from '@/components/LoadError';
import { OutcomeBadge, StatusBadge } from '@/components/StatusBadge';
import { Badge } from '@/components/ui/badge';
import { Button, buttonVariants } from '@/components/ui/button';
import { Skeleton } from '@/components/ui/skeleton';
import { formatDateTime } from '@/lib/format';

export function InboxPage() {
  // Kept in the address, so going back from a referral returns to the same page.
  const [params, setParams] = useSearchParams();
  const page = Math.max(1, Math.trunc(Number(params.get('page'))) || 1);
  const { data, isPending, isError, refetch } = useQuery(referralsQuery(page));
  const pages = data ? Math.ceil(data.total / pageSize) : 1;
  const goTo = (target: number) => setParams({ page: String(target) });

  return (
    <section aria-labelledby="inbox-title">
      <div className="mb-6 flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 id="inbox-title" className="text-2xl font-semibold tracking-tight">
            Referral inbox
          </h1>
          <p className="mt-1 text-muted-foreground">
            {data ? `${data.total} referrals, newest first` : 'Referrals, newest first'}
          </p>
        </div>
        <Link to="/referrals/new" className={buttonVariants()}>
          Add referral
        </Link>
      </div>

      {isPending && <Skeleton className="h-96 w-full" aria-label="Loading referrals" />}
      {isError && <LoadError what="the inbox" onRetry={() => void refetch()} />}
      {data && (
        <ul className="divide-y overflow-hidden rounded-lg border bg-background">
          {data.items.map((referral) => (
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
                <div className="flex shrink-0 flex-col items-end gap-1 sm:flex-row">
                  {referral.suspicious && <Badge variant="destructive">Check letter</Badge>}
                  {referral.outcome && (
                    <OutcomeBadge outcome={referral.outcome} urgency={referral.urgency} />
                  )}
                  <StatusBadge status={referral.status} />
                </div>
                <time
                  dateTime={referral.receivedAt}
                  className="hidden w-36 shrink-0 text-right text-sm text-muted-foreground tabular-nums md:block"
                >
                  {formatDateTime(referral.receivedAt)}
                </time>
                <ChevronRight className="size-4 shrink-0 text-muted-foreground" aria-hidden />
              </Link>
            </li>
          ))}
        </ul>
      )}
      {(pages > 1 || page > 1) && (
        <nav aria-label="Pages" className="mt-4 flex items-center justify-end gap-3 text-sm">
          <Button variant="outline" disabled={page <= 1} onClick={() => goTo(page - 1)}>
            Previous
          </Button>
          <span>
            Page {page} of {pages}
          </span>
          <Button variant="outline" disabled={page >= pages} onClick={() => goTo(page + 1)}>
            Next
          </Button>
        </nav>
      )}
    </section>
  );
}
