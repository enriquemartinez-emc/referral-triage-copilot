import { useQuery } from '@tanstack/react-query';
import { ArrowLeft } from 'lucide-react';
import { lazy, Suspense, useState } from 'react';
import { Link, useParams } from 'react-router';
import { referralQuery, referralUrl } from '@/api/referrals';
import { LoadError } from '@/components/LoadError';
import { LetterText } from '@/components/referral/LetterText';
import { TriagePanel } from '@/components/referral/TriagePanel';
import { StatusBadge } from '@/components/StatusBadge';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { formatDateTime } from '@/lib/format';

// Loaded only when needed, because the PDF viewer is large.
const LetterPdf = lazy(() => import('@/components/referral/LetterPdf'));

export function ReferralPage() {
  const { id = '' } = useParams();
  const { data, isPending, isError, refetch } = useQuery(referralQuery(id));
  const [selectedIndex, setSelectedIndex] = useState(0);
  const selected = data?.citations[selectedIndex];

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
                {data.hasPdf ? (
                  <Suspense fallback={<Skeleton className="h-96 w-full" />}>
                    <LetterPdf url={`${referralUrl(id)}/pdf`} highlight={selected} />
                  </Suspense>
                ) : (
                  <LetterText text={data.letterText} highlight={selected} />
                )}
              </CardContent>
            </Card>
            <Card>
              <CardHeader>
                <CardTitle className="flex items-center justify-between gap-2">
                  Triage
                  <StatusBadge status={data.summary.status} />
                </CardTitle>
              </CardHeader>
              <CardContent>
                <TriagePanel referral={data} selected={selected} onSelect={setSelectedIndex} />
              </CardContent>
            </Card>
          </div>
        </>
      )}
    </>
  );
}
