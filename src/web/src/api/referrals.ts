import { keepPreviousData, queryOptions } from '@tanstack/react-query';

export type ReferralStatus = 'New' | 'Processing' | 'AwaitingDecision' | 'Decided' | 'Failed';
export type Outcome = 'Triage' | 'NeedsInformation';
export type Urgency = 'Routine' | 'Urgent' | 'Emergency';

export interface ReferralSummary {
  id: string;
  patientId: string;
  patientName: string;
  subject: string;
  from: string;
  receivedAt: string;
  status: ReferralStatus;
  /** The letter hides text or seems to address an AI. */
  suspicious: boolean;
  /** The clinician's decision, or the proposal while there is no decision. */
  outcome: Outcome | null;
  urgency: Urgency | null;
}

export interface ReferralPage {
  items: ReferralSummary[];
  /** The number of referrals on all pages. */
  total: number;
}

export interface Proposal {
  outcome: Outcome;
  urgency: Urgency | null;
  specialty: string;
  rationale: string;
  missingInformation: string[];
}

export interface Box {
  start: number;
  page: number;
  x: number;
  y: number;
  width: number;
  height: number;
}

/** The source ID of quotes from the letter itself. */
export const letterSource = 'letter';

export interface Citation {
  sourceId: string;
  quote: string;
  start: number;
  length: number;
  boxes: Box[];
}

/** Part of the patient record or a guideline, as given to the model. */
export interface Source {
  id: string;
  title: string;
  text: string;
}

export interface Lookup {
  title: string;
  query: string | null;
  succeeded: boolean;
  sourceIds: string[];
  /** Missing when the lookup was not run, or was saved before times were kept. */
  durationMs?: number | null;
}

/** What one step of the workflow cost. */
export interface Step {
  kind: 'LookUp' | 'Propose' | 'Check';
  durationMs: number;
  modelCalls: number;
  /** Null when the provider did not report them. */
  tokens: number | null;
  /** The answer came from a recording, so the time is not the model's. */
  replayed: boolean;
}

export interface Review {
  /** Null when the model's answer failed the checks. */
  proposal: Proposal | null;
  problems: string[];
  /** Emergencies found by plain rules, whatever the AI said. */
  redFlags: { guideline: string; rule: string; evidence: string[] }[];
  /** What the AI proposed, when a rule raised it. */
  raisedFrom: { outcome: Outcome; urgency: Urgency | null } | null;
  /** Empty for reviews saved before steps were measured. */
  steps: Step[];
  investigation: { lookups: Lookup[]; sources: Source[]; limitReached: boolean };
}

export interface Decision {
  action: 'Approve' | 'Override';
  outcome: Outcome;
  urgency: Urgency | null;
  reason: string | null;
  decidedBy: string;
  decidedAt: string;
}

export interface ReferralDetail {
  summary: ReferralSummary;
  letterText: string;
  hasPdf: boolean;
  /** Text a reader cannot see. It is never given to the model. */
  hiddenText: string | null;
  /** Sentences in the visible letter that look like instructions to an AI. */
  instructions: string[];
  review: Review | null;
  citations: Citation[];
  decision: Decision | null;
}

export interface HistoryEntry {
  status: ReferralStatus;
  at: string;
  proposed: { outcome: Outcome; urgency: Urgency | null } | null;
  raisedFrom: { outcome: Outcome; urgency: Urgency | null } | null;
  redFlags: string[];
  problems: string[];
  decision: Decision | null;
  /** The provider and model that were asked. */
  model: string | null;
  error: string | null;
}

export interface PatientOption {
  id: string;
  name: string;
}

export type DecisionRequest =
  | { action: 'Approve' }
  | { action: 'Override'; outcome: Outcome; urgency: Urgency | null; reason: string };

/** An error whose message was written for the user. */
export class ApiError extends Error {}

async function send(path: string, init: RequestInit): Promise<Response> {
  const response = await fetch(path, init);
  if (response.ok) {
    return response;
  }

  const problem = (await response.json().catch(() => null)) as {
    detail?: string;
    errors?: Record<string, string[]>;
  } | null;
  const message = problem?.errors
    ? Object.values(problem.errors).flat().join(' ')
    : problem?.detail;
  throw message
    ? new ApiError(message)
    : new Error(`Request failed with status ${response.status}`);
}

const getJson = async <T>(path: string, signal: AbortSignal) =>
  (await send(path, { signal })).json() as Promise<T>;

export const referralUrl = (id: string) => `/api/referrals/${encodeURIComponent(id)}`;

export const pageSize = 25;

export const referralsQuery = (page: number) =>
  queryOptions({
    queryKey: ['referrals', { page }],
    queryFn: ({ signal }) =>
      getJson<ReferralPage>(`/api/referrals?page=${page}&pageSize=${pageSize}`, signal),
    // Keeps the current page on screen while the next one loads.
    placeholderData: keepPreviousData,
  });

export const referralQuery = (id: string) =>
  queryOptions({
    queryKey: ['referrals', id],
    queryFn: ({ signal }) => getJson<ReferralDetail>(referralUrl(id), signal),
  });

export const historyQuery = (id: string) =>
  queryOptions({
    queryKey: ['referrals', id, 'history'],
    queryFn: ({ signal }) => getJson<HistoryEntry[]>(`${referralUrl(id)}/history`, signal),
  });

export const patientsQuery = queryOptions({
  queryKey: ['patients'],
  queryFn: ({ signal }) => getJson<PatientOption[]>('/api/patients', signal),
});

export const startTriage = (id: string) => send(`${referralUrl(id)}/triage`, { method: 'POST' });

export const decide = (id: string, request: DecisionRequest) =>
  send(`${referralUrl(id)}/decision`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(request),
  });

export const addReferral = async (form: FormData) =>
  (await send('/api/referrals', { method: 'POST', body: form })).json() as Promise<{ id: string }>;
