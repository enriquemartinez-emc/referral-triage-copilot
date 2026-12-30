import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Link, useNavigate } from 'react-router';
import { addReferral, patientsQuery } from '@/api/referrals';
import { ErrorMessage } from '@/components/ErrorMessage';
import { LoadError } from '@/components/LoadError';
import { Button, buttonVariants } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { NativeSelect, NativeSelectOption } from '@/components/ui/native-select';
import { Textarea } from '@/components/ui/textarea';

export function AddReferralPage() {
  const patients = useQuery(patientsQuery);
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const add = useMutation({
    mutationFn: addReferral,
    onSuccess: async ({ id }) => {
      await queryClient.invalidateQueries({ queryKey: ['referrals'] });
      await navigate(`/referrals/${id}`);
    },
  });

  if (patients.isError) {
    return <LoadError what="the patients" onRetry={() => void patients.refetch()} />;
  }

  return (
    <form
      className="max-w-xl space-y-5"
      onSubmit={(event) => {
        event.preventDefault();
        const form = new FormData(event.currentTarget);
        // Browsers send an empty file when none was chosen.
        if ((form.get('file') as File).size === 0) form.delete('file');
        add.mutate(form);
      }}
    >
      <div>
        <h1 className="text-2xl font-semibold tracking-tight">Add a referral</h1>
        <p className="mt-1 text-muted-foreground">
          Use fictional letters only. Text may be sent to an outside AI service.
        </p>
      </div>
      <div className="space-y-1.5">
        <Label htmlFor="patientId">Patient</Label>
        <NativeSelect id="patientId" name="patientId" required defaultValue="">
          <NativeSelectOption value="" disabled>
            Choose…
          </NativeSelectOption>
          {patients.data?.map((patient) => (
            <NativeSelectOption key={patient.id} value={patient.id}>
              {patient.name}
            </NativeSelectOption>
          ))}
        </NativeSelect>
      </div>
      <div className="space-y-1.5">
        <Label htmlFor="subject">Subject</Label>
        <Input id="subject" name="subject" required maxLength={200} />
      </div>
      <div className="space-y-1.5">
        <Label htmlFor="from">Sent by</Label>
        <Input id="from" name="from" required maxLength={200} />
      </div>
      <div className="space-y-1.5">
        <Label htmlFor="file">Letter as PDF (up to 5 MB)</Label>
        <Input id="file" name="file" type="file" accept="application/pdf" />
      </div>
      <div className="space-y-1.5">
        <Label htmlFor="text">Or paste the letter</Label>
        <Textarea id="text" name="text" rows={8} maxLength={20000} />
      </div>
      <ErrorMessage error={add.error} />
      <div className="flex gap-2">
        <Button type="submit" disabled={add.isPending}>
          Add referral
        </Button>
        <Link to="/" className={buttonVariants({ variant: 'ghost' })}>
          Cancel
        </Link>
      </div>
    </form>
  );
}
