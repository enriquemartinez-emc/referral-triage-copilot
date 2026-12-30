import { queryOptions } from '@tanstack/react-query';

export interface ReferralSummary {
  id: string;
  patientId: string;
  patientName: string;
  subject: string;
  from: string;
  receivedAt: string;
}

export interface ReferralDetail {
  summary: ReferralSummary;
  letterText: string;
}

async function getJson<T>(path: string, signal: AbortSignal): Promise<T> {
  const response = await fetch(path, { signal });
  if (!response.ok) {
    throw new Error(`Request failed with status ${response.status}`);
  }
  return response.json() as Promise<T>;
}

export const referralsQuery = queryOptions({
  queryKey: ['referrals'],
  queryFn: ({ signal }) => getJson<ReferralSummary[]>('/api/referrals', signal),
});

export const referralQuery = (id: string) =>
  queryOptions({
    queryKey: ['referrals', id],
    queryFn: ({ signal }) =>
      getJson<ReferralDetail>(`/api/referrals/${encodeURIComponent(id)}`, signal),
  });
