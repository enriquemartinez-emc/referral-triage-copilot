const dateTime = new Intl.DateTimeFormat('en-GB', { dateStyle: 'medium', timeStyle: 'short' });

export const formatDuration = (ms: number) =>
  ms < 100 ? 'under 0.1 s' : `${(ms / 1000).toFixed(1)} s`;

export const formatDateTime = (iso: string) => dateTime.format(new Date(iso));
