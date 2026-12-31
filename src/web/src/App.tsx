import { Link, Route, Routes } from 'react-router';
import { AddReferralPage } from '@/pages/AddReferralPage';
import { InboxPage } from '@/pages/InboxPage';
import { ReferralPage } from '@/pages/ReferralPage';

export function App() {
  return (
    <div className="min-h-svh bg-muted/40">
      <header className="border-b bg-background">
        <div className="mx-auto flex max-w-6xl flex-wrap items-center justify-between gap-2 px-6 py-4">
          <Link to="/" className="text-base font-semibold tracking-tight">
            Referral Triage Copilot
          </Link>
          <p className="text-sm text-muted-foreground">
            Demo with fictional patients. Not for clinical use.
          </p>
        </div>
      </header>
      <main className="mx-auto max-w-6xl px-6 py-8">
        <Routes>
          <Route path="/" element={<InboxPage />} />
          <Route path="/referrals/new" element={<AddReferralPage />} />
          <Route path="/referrals/:id" element={<ReferralPage />} />
          <Route path="*" element={<p>This page does not exist.</p>} />
        </Routes>
      </main>
    </div>
  );
}
