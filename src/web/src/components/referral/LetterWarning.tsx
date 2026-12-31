import { TriangleAlert } from 'lucide-react';
import type { ReferralDetail } from '@/api/referrals';

/** Shown when a letter seems made to steer the AI. The passages are untrusted, so they are plain text only. */
export function LetterWarning({ hiddenText, instructions }: ReferralDetail) {
  if (!hiddenText && instructions.length === 0) return null;

  return (
    <section
      aria-label="Letter warning"
      className="mb-6 space-y-3 rounded-md border border-red-300 bg-red-50 p-4 text-sm text-red-950"
    >
      <h2 className="flex items-center gap-2 text-base font-medium">
        <TriangleAlert className="size-4" aria-hidden />
        Check this letter carefully
      </h2>
      {hiddenText && (
        <div>
          <p>It contains text that a reader cannot see. This text was not given to the AI:</p>
          <blockquote className="mt-1 max-h-40 overflow-y-auto border-l-2 border-red-300 pl-3 break-words">
            {hiddenText}
          </blockquote>
        </div>
      )}
      {instructions.length > 0 && (
        <div>
          <p>
            It seems to contain instructions for an AI. The AI is told not to follow them, but its
            proposal may still be affected:
          </p>
          {instructions.map((instruction, index) => (
            <blockquote key={index} className="mt-1 border-l-2 border-red-300 pl-3 break-words">
              {instruction}
            </blockquote>
          ))}
        </div>
      )}
    </section>
  );
}
