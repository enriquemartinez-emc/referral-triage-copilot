import { useEffect, useRef } from 'react';
import type { Citation } from '@/api/referrals';

export function HighlightedText({ text, highlight }: { text: string; highlight?: Citation }) {
  const mark = useRef<HTMLElement>(null);
  useEffect(() => {
    mark.current?.scrollIntoView({ block: 'nearest' });
  }, [highlight]);

  const start = highlight?.start ?? 0;
  const end = start + (highlight?.length ?? 0);

  return (
    <p className="leading-relaxed whitespace-pre-line">
      {text.slice(0, start)}
      {highlight && (
        <mark ref={mark} className="rounded-sm bg-yellow-200">
          {text.slice(start, end)}
        </mark>
      )}
      {text.slice(end)}
    </p>
  );
}
