import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { decide, type DecisionRequest, type Proposal, type Urgency } from '@/api/referrals';
import { ErrorMessage } from '@/components/ErrorMessage';
import { Button } from '@/components/ui/button';
import { Label } from '@/components/ui/label';
import { NativeSelect, NativeSelectOption } from '@/components/ui/native-select';
import { Textarea } from '@/components/ui/textarea';
import { outcomeLabel } from '@/lib/labels';

const needsInformation = 'NeedsInformation';

export function DecisionForm({ id, proposal }: { id: string; proposal: Proposal | null }) {
  const [overriding, setOverriding] = useState(!proposal);
  const queryClient = useQueryClient();
  const mutation = useMutation({
    mutationFn: (request: DecisionRequest) => decide(id, request),
    // Also after an error: someone else may have decided in the meantime.
    onSettled: () => queryClient.invalidateQueries({ queryKey: ['referrals'] }),
  });

  if (!overriding && proposal) {
    return (
      <div className="space-y-3">
        <div className="flex flex-wrap gap-2">
          <Button
            disabled={mutation.isPending}
            onClick={() => mutation.mutate({ action: 'Approve' })}
          >
            Approve: {outcomeLabel(proposal.outcome, proposal.urgency)}
          </Button>
          <Button variant="outline" onClick={() => setOverriding(true)}>
            Decide differently
          </Button>
        </div>
        <ErrorMessage error={mutation.error} />
      </div>
    );
  }

  return (
    <form
      className="space-y-4"
      onSubmit={(event) => {
        event.preventDefault();
        const form = new FormData(event.currentTarget);
        const choice = form.get('choice') as Urgency | typeof needsInformation;
        mutation.mutate({
          action: 'Override',
          outcome: choice === needsInformation ? needsInformation : 'Triage',
          urgency: choice === needsInformation ? null : choice,
          reason: form.get('reason') as string,
        });
      }}
    >
      <div className="space-y-1.5">
        <Label htmlFor="choice">Your decision</Label>
        <NativeSelect id="choice" name="choice" required defaultValue="">
          <NativeSelectOption value="" disabled>
            Choose…
          </NativeSelectOption>
          <NativeSelectOption value="Emergency">Emergency: today</NativeSelectOption>
          <NativeSelectOption value="Urgent">Urgent: within two weeks</NativeSelectOption>
          <NativeSelectOption value="Routine">Routine: can safely wait longer</NativeSelectOption>
          <NativeSelectOption value={needsInformation}>Needs information</NativeSelectOption>
        </NativeSelect>
      </div>
      <div className="space-y-1.5">
        <Label htmlFor="reason">Reason</Label>
        <Textarea id="reason" name="reason" required maxLength={1000} />
      </div>
      <div className="flex gap-2">
        <Button type="submit" disabled={mutation.isPending}>
          Save decision
        </Button>
        {proposal && (
          <Button type="button" variant="ghost" onClick={() => setOverriding(false)}>
            Cancel
          </Button>
        )}
      </div>
      <ErrorMessage error={mutation.error} />
    </form>
  );
}
