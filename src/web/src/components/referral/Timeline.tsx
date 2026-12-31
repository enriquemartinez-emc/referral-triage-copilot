import type { ReactNode } from 'react';
import type { Review, Step } from '@/api/referrals';
import { formatDuration } from '@/lib/format';
import { LookupList } from './LookupList';

/** The steps the app took before asking the clinician, with what each one cost. */
export function Timeline({ review }: { review: Review }) {
  const { investigation, steps } = review;
  // Nothing was measured for older reviews and for letters without text.
  if (steps.length === 0) return <LookupList investigation={investigation} />;

  return (
    <div>
      <ol aria-label="Timeline" className="space-y-5 border-l pl-5">
        {steps.map((step) => (
          <li key={step.kind} className="relative">
            <span
              aria-hidden
              className="absolute top-1.5 -left-[1.5625rem] size-2.5 rounded-full bg-primary"
            />
            <StepDetails step={step} review={review} />
          </li>
        ))}
      </ol>
      {steps.some((step) => step.replayed) && (
        <p className="mt-3 text-xs text-muted-foreground">
          Uses recorded AI answers, so the times do not show how fast the model is.
        </p>
      )}
    </div>
  );
}

function StepDetails({ step, review }: { step: Step; review: Review }) {
  const cost = <Cost step={step} />;
  switch (step.kind) {
    case 'LookUp':
      return <LookupList investigation={review.investigation} cost={cost} />;
    case 'Propose':
      return (
        <Section title="Proposal and quote check" cost={cost}>
          {proposalResult(review, step)}
        </Section>
      );
    case 'Check':
      return (
        <Section title="Safety rules" cost={cost}>
          {rulesResult(review)}
        </Section>
      );
  }
}

function Section({ title, cost, children }: { title: string; cost: ReactNode; children: string }) {
  return (
    <section aria-label={title}>
      <h3 className="text-sm font-medium">{title}</h3>
      {cost}
      <p className="mt-1 text-sm">{children}</p>
    </section>
  );
}

function Cost({ step }: { step: Step }) {
  const parts = [formatDuration(step.durationMs)];
  if (step.modelCalls > 0) {
    parts.push(`${step.modelCalls} AI ${step.modelCalls === 1 ? 'call' : 'calls'}`);
    if (step.tokens) parts.push(`${step.tokens.toLocaleString('en-GB')} tokens`);
  } else {
    parts.push('no AI');
  }
  return <p className="text-xs text-muted-foreground">{parts.join(' · ')}</p>;
}

function proposalResult({ proposal }: Review, { modelCalls }: Step) {
  if (!proposal) return 'No answer passed the checks.';
  return modelCalls > 1
    ? 'The first answer failed the checks. The second one passed.'
    : 'The answer passed the checks, and every quote is in its source.';
}

function rulesResult({ redFlags, raisedFrom }: Review) {
  if (redFlags.length === 0) return 'No red flags found.';
  const found = `${redFlags.length} red ${redFlags.length === 1 ? 'flag' : 'flags'} found`;
  return raisedFrom
    ? `${found}. The urgency was raised.`
    : `${found}. The urgency did not need raising.`;
}
