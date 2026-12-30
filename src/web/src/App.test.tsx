import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { cleanup, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router';
import { afterEach, expect, test, vi } from 'vitest';
import { App } from './App';

const summary = {
  id: 'R-001',
  patientId: 'DEMO-001',
  patientName: 'Astrid Fjellheim',
  subject: 'Chest pain on exertion',
  from: 'Dr Priya Holt',
  receivedAt: '2026-12-28T08:42:00Z',
};

function renderAt(path: string, response: Response) {
  vi.stubGlobal('fetch', vi.fn().mockResolvedValue(response));
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={[path]}>
        <App />
      </MemoryRouter>
    </QueryClientProvider>,
  );
}

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

test('the inbox links to each referral', async () => {
  renderAt('/', Response.json([summary]));
  const link = await screen.findByRole('link', { name: /chest pain on exertion/i });
  expect(link).toHaveAttribute('href', '/referrals/R-001');
});

test('letter text is shown as plain text, never as HTML', async () => {
  const letterText = 'Pain <img src=x onerror=alert(1)> at rest';
  renderAt('/referrals/R-001', Response.json({ summary, letterText }));
  expect(await screen.findByText(letterText)).toBeInTheDocument();
  expect(document.querySelector('img')).toBeNull();
});

test('a failed request offers a retry', async () => {
  renderAt('/', new Response(null, { status: 500 }));
  expect(await screen.findByRole('alert')).toHaveTextContent(/could not load the inbox/i);
  expect(screen.getByRole('button', { name: /try again/i })).toBeInTheDocument();
});
