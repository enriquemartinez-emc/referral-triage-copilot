# Recorded model responses

Real responses from the hosted model, saved by `RecordingChatClient` and returned by `ReplayChatClient`. They let the app
and CI run without a key.

- Never write or edit one by hand. A missing recording must fail, not be faked.
- The file name is a hash of the request, so any prompt change needs a new recording.
- Only fictional data may be recorded.

There are no recordings yet.
