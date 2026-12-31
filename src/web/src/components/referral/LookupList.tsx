import type { Review } from '@/api/referrals';

/** Everything the AI looked up, including lookups that failed or turned out not to matter. */
export function LookupList({ investigation }: { investigation: Review['investigation'] }) {
  const { lookups, sources, limitReached } = investigation;
  const titles = (ids: string[]) =>
    sources.filter((source) => ids.includes(source.id)).map((source) => source.title);

  return (
    <section aria-label="What the AI looked up">
      <h3 className="text-sm font-medium">What the AI looked up</h3>
      {lookups.length === 0 ? (
        <p className="mt-1 text-sm text-muted-foreground">Nothing besides the letter.</p>
      ) : (
        <ol className="mt-1 list-decimal space-y-1 pl-5 text-sm">
          {lookups.map((lookup, index) => (
            <li key={index}>
              {lookup.title}
              {lookup.query !== null && (
                <>
                  : “{lookup.query}”
                  {lookup.succeeded && (
                    <span className="block text-muted-foreground">
                      {titles(lookup.sourceIds).join(', ') || 'Nothing found'}
                    </span>
                  )}
                </>
              )}
              {!lookup.succeeded && <span className="font-medium text-destructive"> (failed)</span>}
            </li>
          ))}
        </ol>
      )}
      {limitReached && (
        <p className="mt-2 text-sm">
          The AI reached its lookup limit, so it may have missed something.
        </p>
      )}
    </section>
  );
}
