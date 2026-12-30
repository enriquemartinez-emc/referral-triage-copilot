import { useQuery } from '@tanstack/react-query';
import { ArrowLeft } from 'lucide-react';
import { Link, useParams } from 'react-router';
import { referralQuery } from '@/api/referrals';
import { LoadError } from '@/components/LoadError';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { formatDateTime } from '@/lib/format';

export function ReferralPage() {
  const { id = '' } = useParams();
  const { data, isPending, isError, refetch } = useQuery(referralQuery(id));

  return (
    <>
      <Link
        to="/"
        className="mb-4 inline-flex items-center gap-1.5 text-sm text-muted-foreground hover:text-foreground"
      >
        <ArrowLeft className="size-4" aria-hidden />
        Back to inbox
      </Link>

      {isPending && <Skeleton className="h-96 w-full" aria-label="Loading referral" />}
      {isError && <LoadError what="this referral" onRetry={() => void refetch()} />}
      {data && (
        <>
          <h1 className="text-2xl font-semibold tracking-tight">{data.summary.subject}</h1>
          <p className="mt-1 mb-6 text-muted-foreground">
            {data.summary.patientName} ({data.summary.patientId}) · received{' '}
            {formatDateTime(data.summary.receivedAt)}
          </p>
          <div className="grid items-start gap-6 lg:grid-cols-2">
            <Card>
              <CardHeader>
                <CardTitle>Letter from {data.summary.from}</CardTitle>
              </CardHeader>
              <CardContent>
                <p className="leading-relaxed whitespace-pre-line">{data.letterText}</p>
              </CardContent>
            </Card>
            <Card>
              <CardHeader>
                <CardTitle>Triage proposal</CardTitle>
              </CardHeader>
              <CardContent>
                <p className="text-muted-foreground">
                  No proposal yet. The triage workflow is not connected in this version.
                </p>
              </CardContent>
            </Card>
          </div>
        </>
      )}
    </>
  );
}
