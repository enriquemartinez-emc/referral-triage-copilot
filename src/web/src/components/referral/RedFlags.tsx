import type { Review } from '@/api/referrals';
import { outcomeLabel } from '@/lib/labels';

/** Emergencies found by plain rules. The evidence comes from the letter, so it is shown as plain text only. */
export function RedFlags({ redFlags, raisedFrom }: Review) {
  if (redFlags.length === 0) return null;

  return (
    <section
      aria-label="Red flags"
      className="space-y-2 rounded-md border border-red-300 bg-red-50 p-4 text-sm text-red-950"
    >
      <h3 className="font-medium">
        {raisedFrom
          ? `Raised to Emergency by a safety rule. The AI proposed: ${outcomeLabel(raisedFrom.outcome, raisedFrom.urgency)}.`
          : 'Safety rules found signs of an emergency'}
      </h3>
      <ul className="space-y-2">
        {redFlags.map((flag) => (
          <li key={flag.rule}>
            {flag.rule}
            {flag.evidence.map((passage) => (
              <blockquote key={passage} className="mt-1 border-l-2 border-red-300 pl-3 break-words">
                {passage}
              </blockquote>
            ))}
          </li>
        ))}
      </ul>
      <p>Rules match wording and can be wrong. Please check them against the letter.</p>
    </section>
  );
}
