import { letterSource, type Citation, type Review } from '@/api/referrals';
import { OutcomeBadge } from '@/components/StatusBadge';
import { cn } from '@/lib/utils';
import { HighlightedText } from './HighlightedText';

interface Props {
  review: Review;
  citations: Citation[];
  selected?: Citation;
  onSelect: (index: number) => void;
}

export function ProposalPanel({ review, citations, selected, onSelect }: Props) {
  const { proposal, problems, investigation } = review;
  const sourceOf = (citation: Citation) =>
    investigation.sources.find((source) => source.id === citation.sourceId);
  if (!proposal) {
    return (
      <div className="rounded-md bg-amber-50 p-4 text-amber-950">
        <p className="font-medium">There is no AI proposal for this letter.</p>
        <ul className="mt-1 list-disc pl-5 text-sm">
          {problems.map((problem) => (
            <li key={problem}>{problem}</li>
          ))}
        </ul>
        <p className="mt-2 text-sm">Please read the letter and decide yourself.</p>
      </div>
    );
  }

  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-center gap-2">
        <OutcomeBadge outcome={proposal.outcome} urgency={proposal.urgency} />
        <span className="font-medium">{proposal.specialty}</span>
      </div>
      <p className="leading-relaxed">{proposal.rationale}</p>

      {proposal.missingInformation.length > 0 && (
        <div>
          <h3 className="text-sm font-medium">Missing information</h3>
          <ul className="mt-1 list-disc pl-5 text-sm">
            {proposal.missingInformation.map((item) => (
              <li key={item}>{item}</li>
            ))}
          </ul>
        </div>
      )}

      <div>
        <h3 className="text-sm font-medium">Quotes that support this</h3>
        <ul className="mt-2 space-y-2">
          {citations.map((citation, index) => (
            <li key={`${citation.sourceId}-${citation.start}-${citation.length}`}>
              <button
                type="button"
                aria-pressed={citation === selected}
                onClick={() => onSelect(index)}
                className={cn(
                  'w-full rounded-md border px-3 py-2 text-left text-sm outline-none hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50',
                  citation === selected && 'border-yellow-500 bg-yellow-50',
                )}
              >
                <span className="block text-xs text-muted-foreground">
                  {citation.sourceId === letterSource ? 'Letter' : sourceOf(citation)?.title}
                </span>
                “{citation.quote}”
              </button>
              {/* The letter is already on screen. Other sources open here, so the quote can be checked in context. */}
              {citation === selected && citation.sourceId !== letterSource && (
                <div className="mt-1 max-h-64 overflow-y-auto rounded-md bg-muted p-3 text-sm">
                  <HighlightedText text={sourceOf(citation)?.text ?? ''} highlight={citation} />
                </div>
              )}
            </li>
          ))}
        </ul>
      </div>
    </div>
  );
}
