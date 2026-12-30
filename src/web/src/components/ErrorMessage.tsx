import { ApiError } from '@/api/referrals';

export function ErrorMessage({ error }: { error: Error | null }) {
  return (
    error && (
      <p role="alert" className="text-sm text-destructive">
        {error instanceof ApiError ? error.message : 'Something went wrong. Please try again.'}
      </p>
    )
  );
}
